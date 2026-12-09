#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SashimiBoy.EditorTools
{
    /// <summary>Builds isolated opt-in QA Players without regenerating any scene or asset.</summary>
    public static class PrototypeDebugValidationBuilder
    {
        private const string SmokeDefine = "SASHIMI_DEBUG_ACCESS_SMOKE";
        private const string ValidationCompany = "SashimiBoyIssue4Validation";
        private const string ProbeType = "SashimiBoy.PrototypeDebugAccessSmoke";
        [Serializable] private sealed class PlayerBuild
        {
            public string kind, executable, productName, buildResult, reportPath;
            public int errors, warnings;
            public string[] arguments;
        }
        [Serializable] private sealed class BuildEvidence
        {
            public string outcome = "Running", startedUtc, finishedUtc, error, validationRoot;
            public string projectSettingsSha256Before, projectSettingsSha256After;
            public bool originalIdentityRestored, projectSettingsBytesUnchanged, normalEditorAssemblyExcludesProbe;
            public string normalProductCoverage = "Probe source is entirely guarded by the opt-in symbol, absent from the ordinary Editor runtime assembly, and added only via extraScriptingDefines. These two QA binaries do not independently prove type absence from a third ordinary Player binary.";
            public List<PlayerBuild> players = new List<PlayerBuild>();
        }

        public static void BuildBatch()
        {
            string root = Environment.GetEnvironmentVariable("SASHIMI_DEBUG_VALIDATION_ROOT");
            if (string.IsNullOrWhiteSpace(root) || !Path.IsPathRooted(root)) throw new InvalidOperationException("SASHIMI_DEBUG_VALIDATION_ROOT must name an absolute empty external directory.");
            root = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, "..")).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (root.Equals(project, StringComparison.OrdinalIgnoreCase) || root.StartsWith(project + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Validation output must be outside the Unity project.");
            if (Directory.Exists(root) && Directory.EnumerateFileSystemEntries(root).Any()) throw new InvalidOperationException("Validation output directory must be empty.");
            Directory.CreateDirectory(root);
            if ((File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0) throw new InvalidOperationException("Validation output must not be a reparse directory.");
            string settingsPath = Path.Combine(project, "ProjectSettings", "ProjectSettings.asset");
            byte[] settingsBefore = File.ReadAllBytes(settingsPath);
            string originalCompany = PlayerSettings.companyName, originalProduct = PlayerSettings.productName;
            var evidence = new BuildEvidence { startedUtc = DateTime.UtcNow.ToString("o"), validationRoot = root, projectSettingsSha256Before = Hash(settingsBefore) };
            Exception failure = null;
            try
            {
                evidence.normalEditorAssemblyExcludesProbe = AppDomain.CurrentDomain.GetAssemblies().All(assembly => assembly.GetType(ProbeType, false) == null);
                if (!evidence.normalEditorAssemblyExcludesProbe) throw new InvalidOperationException("The ordinary Editor assembly already includes the opt-in smoke probe. Remove the global smoke define.");
                if (PlayerSettings.GetScriptingDefineSymbols(UnityEditor.Build.NamedBuildTarget.Standalone).Split(';').Contains(SmokeDefine)) throw new InvalidOperationException("The smoke define must not be a persistent PlayerSettings define.");
                string[] scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
                if (scenes.Length == 0) throw new InvalidOperationException("No enabled build scenes exist.");
                string token = Guid.NewGuid().ToString("N");
                BuildOne(root, scenes, token, true, evidence);
                BuildOne(root, scenes, token, false, evidence);
            }
            catch (Exception error) { failure = error; evidence.error = error.ToString(); }
            finally
            {
                // Restore only the two intentionally changed properties. Never copy old settings bytes over unrelated drift.
                PlayerSettings.companyName = originalCompany;
                PlayerSettings.productName = originalProduct;
                AssetDatabase.SaveAssets();
                evidence.originalIdentityRestored = PlayerSettings.companyName == originalCompany && PlayerSettings.productName == originalProduct;
                byte[] settingsAfter = File.ReadAllBytes(settingsPath);
                evidence.projectSettingsSha256After = Hash(settingsAfter);
                evidence.projectSettingsBytesUnchanged = settingsBefore.SequenceEqual(settingsAfter);
                if (!evidence.originalIdentityRestored || !evidence.projectSettingsBytesUnchanged)
                {
                    var drift = new InvalidOperationException("ProjectSettings bytes changed after restoring only companyName/productName. Drift was preserved for inspection; no source file was overwritten.");
                    failure = failure == null ? drift : new AggregateException(failure, drift);
                    evidence.error = failure.ToString();
                }
                evidence.outcome = failure == null ? "Built" : "Failed";
                evidence.finishedUtc = DateTime.UtcNow.ToString("o");
                File.WriteAllText(Path.Combine(root, "BuildEvidence.json"), JsonUtility.ToJson(evidence, true));
            }
            if (failure != null) throw failure;
            Debug.Log("[Issue4DebugValidation] Built Development and non-Development QA Players. Run each using the recorded arguments; build success is not smoke success.");
        }

        private static void BuildOne(string root, string[] scenes, string token, bool development, BuildEvidence evidence)
        {
            string kind = development ? "Development" : "Release";
            string directory = Path.Combine(root, kind);
            Directory.CreateDirectory(directory);
            string product = "SashimiBoyIssue4Validation_" + token + "_" + kind;
            PlayerSettings.companyName = ValidationCompany;
            PlayerSettings.productName = product;
            AssetDatabase.SaveAssets();
            string executable = Path.Combine(directory, "SashimiBoyIssue4Validation.exe");
            string reportPath = Path.Combine(directory, "SmokeReport.json");
            var item = new PlayerBuild
            {
                kind = kind, executable = executable, productName = product, reportPath = reportPath,
                arguments = new[] { "-batchmode", "-nographics", "-debugAccessSmoke", "-debugAccessSmokeReport", reportPath,
                    "-debugAccessSmokeProduct", product, "-debugAccessSmokeExpectedDevelopment", development ? "true" : "false",
                    "-logFile", Path.Combine(directory, "Player.log") }
            };
            evidence.players.Add(item);
            var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes, locationPathName = executable, target = BuildTarget.StandaloneWindows64,
                options = development ? BuildOptions.Development : BuildOptions.None,
                extraScriptingDefines = new[] { SmokeDefine }
            });
            item.buildResult = result.summary.result.ToString();
            item.errors = (int)result.summary.totalErrors; item.warnings = (int)result.summary.totalWarnings;
            if (result.summary.result != BuildResult.Succeeded || result.summary.totalErrors != 0 || !File.Exists(executable)) throw new InvalidOperationException(kind + " Player build failed: " + item.buildResult + "; errors=" + item.errors);
        }

        private static string Hash(byte[] bytes)
        {
            using (var hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }
    }
}
#endif
