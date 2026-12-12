using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SashimiBoy.Tests
{
    public sealed class Stage04MulletSceneEditModeTests
    {
        private const string ScenePath = "Assets/_SashimiBoy/Scenes/Stage04_Mullet.unity";
        private const string AudioPath = "Assets/_SashimiBoy/Audio/Music/Stage_04_Mullet/mullet.wav";

        [Test]
        public void EnabledMulletScene_PreservesCookingScreenAndReferencesItsOwnFishAndAudio()
        {
            Assert.That(EditorBuildSettings.scenes.Count(entry => entry.enabled && entry.path == ScenePath), Is.EqualTo(1));
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            RuntimeReflection.InvokeStatic("SashimiBoy.EditorTools.Stage01PlayableAuthoring", "ScanScene", scene);
            var controller = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true))
                .Single(script => script != null && script.GetType().FullName == "SashimiBoy.Stage03GameController");

            Assert.That(Get(controller, "chart").GetType().FullName, Is.EqualTo("SashimiBoy.Stage04Chart"));
            var cooking = Get(controller, "cooking");
            Assert.That(Get(cooking, "gameCamera"), Is.Not.Null);
            Assert.That(Get(cooking, "knifeRoot"), Is.Not.Null);
            var hud = Get(controller, "hudView");
            Assert.That(hud, Is.Not.Null);
            var shared = Get(hud, "shared");
            Assert.That(Get(shared, "stageTitle"), Is.EqualTo("STAGE 04"));
            Assert.That(Get(shared, "fishLabel"), Is.EqualTo("MULLET / 숭어"));
            Assert.That(((UnityEngine.UI.Text)Get(shared, "stageTitleText")).text, Is.EqualTo("STAGE 04"));
            Assert.That(((UnityEngine.UI.Text)Get(shared, "fishTypeText")).text, Is.EqualTo("MULLET / 숭어"));
            Assert.That(((UnityEngine.UI.Text)Get(hud, "startText")).text, Does.StartWith("숭어 손질"));
            Assert.That(Get(controller, "resultPanel"), Is.Not.Null);
            Assert.That(((Transform[])Get(controller, "plateSlots")).Distinct().Count(), Is.EqualTo(24));

            var source = (AudioSource)Get(Get(controller, "clock"), "audioSource");
            Assert.That(AssetDatabase.GetAssetPath(source.clip), Is.EqualTo(AudioPath));
            Assert.That(source.clip.length, Is.EqualTo(193.640f).Within(.01f));

            var assembly = (Component)Get(controller, "assembly");
            var states = (GameObject[])Get(assembly, "bodyStates");
            Assert.That(states.Length, Is.EqualTo(6));
            var twoSkinnedStates = (GameObject[])Get(assembly, "skinnedBodyStates");
            Assert.That(twoSkinnedStates.Length, Is.EqualTo(2));
            foreach (var state in states.Concat(twoSkinnedStates)) CheckMulletMeshes(state);
            CheckMulletMeshes(((Component)Get(assembly, "head")).gameObject);
            CheckMulletMeshes((GameObject)Get(assembly, "sashimiSlicePrefab"));
            foreach (var part in ((Component[])Get(assembly, "wholeFillets")).Concat((Component[])Get(assembly, "skins")))
                CheckMulletMeshes(part.gameObject);

            foreach (var surface in (Component[])Get(controller, "fillets"))
            {
                var cache = Get(surface, "cutCache");
                Assert.That(RuntimeReflection.Invoke(cache, "get_IsValid"), Is.EqualTo(true));
                var meshes = (Mesh[])Get(cache, "remainingMeshes");
                Assert.That(meshes.Length, Is.EqualTo(13));
                Assert.That(meshes.Take(12).All(mesh => mesh != null && mesh.vertexCount > 0), Is.True);
            }
        }

        private static void CheckMulletMeshes(GameObject model)
        {
            Assert.That(model, Is.Not.Null);
            var meshFilters = model.GetComponentsInChildren<MeshFilter>(true);
            Assert.That(meshFilters, Is.Not.Empty, model.name);
            foreach (var filter in meshFilters)
            {
                Assert.That(filter.sharedMesh, Is.Not.Null, filter.name);
                Assert.That(filter.sharedMesh.vertexCount, Is.GreaterThan(0), filter.name);
                Assert.That(AssetDatabase.GetAssetPath(filter.sharedMesh).ToLowerInvariant(), Does.Contain("mullet"), filter.name);
                var renderer = filter.GetComponent<MeshRenderer>();
                Assert.That(renderer, Is.Not.Null, filter.name);
                Assert.That(renderer.sharedMaterials.Any(material =>
                {
                    var texture = material != null ? material.mainTexture as Texture2D : null;
                    return texture != null && AssetDatabase.GetAssetPath(texture).Contains("/Fish/Stage04/");
                }), Is.True, "The source diffuse texture must be bound to " + filter.name);
                var scale = filter.transform.lossyScale;
                Assert.That(Mathf.Min(scale.x, scale.y, scale.z), Is.GreaterThan(0), filter.name);
            }
        }

        private static object Get(object target, string name) => RuntimeReflection.GetField(target, name);
    }
}
