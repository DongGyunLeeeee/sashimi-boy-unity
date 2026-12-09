using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace SashimiBoy.Tests
{
    public sealed class PrototypeDebugAccessEditModeTests
    {
        [TestCase(false, false, false)]
        [TestCase(false, true, true)]
        [TestCase(true, false, true)]
        [TestCase(true, true, true)]
        public void AccessPolicy_RequiresEditorOrDevelopmentBuild(bool editor, bool development, bool expected)
        {
            Assert.That(RuntimeReflection.InvokeStatic("SashimiBoy.PrototypeDebugAccess", "Allows", editor, development), Is.EqualTo(expected));
        }

        [TestCase("PrototypeDebugHotkeys", "d4d0d5a62206a4fcdbd46041b2d81227")]
        [TestCase("PrototypeDebugPanel", "3d7202c435e14d329aeac95c306ffc56")]
        public void ExistingDebugScriptIdentity_RemainsResolvableForSerializedComponents(string name, string guid)
        {
            string path = "Assets/_SashimiBoy/Scripts/Debug/" + name + ".cs";
            Assert.That(AssetDatabase.GUIDToAssetPath(guid), Is.EqualTo(path));
            var script = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
            Assert.That(script, Is.Not.Null);
            Assert.That(script.GetClass(), Is.EqualTo(RuntimeReflection.RuntimeType("SashimiBoy." + name)));
        }

        [TestCase("Stage01_Salmon")]
        [TestCase("Stage02_Rockfish")]
        [TestCase("Stage03_Flounder")]
        public void ShippedStage_DebugReferencesAndBindingsSurviveWithoutReserializingScene(string name)
        {
            string path = "Assets/_SashimiBoy/Scenes/" + name + ".unity";
            byte[] sceneBytes = File.ReadAllBytes(path), metaBytes = File.ReadAllBytes(path + ".meta");
            var setup = EditorSceneManager.GetSceneManagerSetup();
            Scene preview = default;
            try
            {
                preview = EditorSceneManager.OpenPreviewScene(path);
                Type type = RuntimeReflection.RuntimeType("SashimiBoy.PrototypeDebugHotkeys");
                var components = preview.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren(type, true)).ToArray();
                Assert.That(components.Length, Is.GreaterThan(0), name + " must retain its existing serialized debug component.");
                foreach (Component component in components)
                {
                    var serialized = new SerializedObject(component);
                    var script = serialized.FindProperty("m_Script").objectReferenceValue as MonoScript;
                    Assert.That(script, Is.Not.Null, name + " has a broken debug script reference.");
                    Assert.That(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(script)), Is.EqualTo("d4d0d5a62206a4fcdbd46041b2d81227"));
                    Assert.That(RuntimeReflection.GetField(component, "clearNextStageKey"), Is.EqualTo(KeyCode.F2));
                    Assert.That(RuntimeReflection.GetField(component, "grantAllEquipmentKey"), Is.EqualTo(KeyCode.F8));
                    Assert.That(RuntimeReflection.GetField(component, "resetSaveKey"), Is.EqualTo(KeyCode.F12));
                }
            }
            finally
            {
                if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview);
                Assert.That(File.ReadAllBytes(path), Is.EqualTo(sceneBytes), "Inspection must not reserialize the stage.");
                Assert.That(File.ReadAllBytes(path + ".meta"), Is.EqualTo(metaBytes), "Stage GUID bytes must remain exact.");
                var after = EditorSceneManager.GetSceneManagerSetup();
                Assert.That(after.Select(s => s.path), Is.EqualTo(setup.Select(s => s.path)));
                Assert.That(after.Select(s => s.isLoaded), Is.EqualTo(setup.Select(s => s.isLoaded)));
                Assert.That(after.Select(s => s.isActive), Is.EqualTo(setup.Select(s => s.isActive)));
            }
        }
    }
}
