using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SashimiBoy.Tests
{
    public sealed class Stage05MackerelSceneEditModeTests
    {
        private const string ScenePath = "Assets/_SashimiBoy/Scenes/Stage05_Mackerel.unity";
        private const string AudioPath = "Assets/_SashimiBoy/Audio/Music/Stage_05_Mackerel/Mackerel.wav";

        [Test]
        public void EnabledMackerelScene_PreservesCookingScreenAndReferencesItsOwnFishAndAudio()
        {
            Assert.That(EditorBuildSettings.scenes.Count(entry => entry.enabled && entry.path == ScenePath), Is.EqualTo(1));
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            RuntimeReflection.InvokeStatic("SashimiBoy.EditorTools.Stage01PlayableAuthoring", "ScanScene", scene);
            var controller = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true))
                .Single(script => script != null && script.GetType().FullName == "SashimiBoy.Stage03GameController");

            Assert.That(Get(controller, "chart").GetType().FullName, Is.EqualTo("SashimiBoy.Stage05Chart"));
            var cooking = Get(controller, "cooking");
            Assert.That(Get(cooking, "gameCamera"), Is.Not.Null);
            Assert.That(Get(cooking, "knifeRoot"), Is.Not.Null);
            var hud = Get(controller, "hudView");
            Assert.That(hud, Is.Not.Null);
            var shared = Get(hud, "shared");
            Assert.That(Get(shared, "stageTitle"), Is.EqualTo("STAGE 05"));
            Assert.That(Get(shared, "fishLabel"), Is.EqualTo("MACKEREL / 고등어"));
            Assert.That(((UnityEngine.UI.Text)Get(shared, "stageTitleText")).text, Is.EqualTo("STAGE 05"));
            Assert.That(((UnityEngine.UI.Text)Get(shared, "fishTypeText")).text, Is.EqualTo("MACKEREL / 고등어"));
            Assert.That(((UnityEngine.UI.Text)Get(hud, "startText")).text, Does.StartWith("고등어 손질"));
            Assert.That(Get(controller, "resultPanel"), Is.Not.Null);
            Assert.That(((Transform[])Get(controller, "plateSlots")).Distinct().Count(), Is.EqualTo(24));

            var source = (AudioSource)Get(Get(controller, "clock"), "audioSource");
            Assert.That(AssetDatabase.GetAssetPath(source.clip), Is.EqualTo(AudioPath));
            Assert.That(source.clip.length, Is.EqualTo(196.8f).Within(.01f));

            var assembly = (Component)Get(controller, "assembly");
            var states = (GameObject[])Get(assembly, "bodyStates");
            Assert.That(states.Length, Is.EqualTo(6));
            var parts = assembly.GetComponent(RuntimeReflection.RuntimeType("SashimiBoy.Stage05MackerelParts"));
            var tail = (Component)Get(parts, "tail");
            var head = (Component)Get(assembly, "head");
            var guts = (Component)Get(parts, "guts");
            foreach (var state in states) CheckMackerelMeshes(state);
            foreach (var part in new[] { head, tail, guts }) CheckMackerelMeshes(part.gameObject);
            CheckMackerelMeshes((GameObject)Get(assembly, "sashimiSlicePrefab"));
            foreach (var part in (Component[])Get(assembly, "wholeFillets")) CheckMackerelMeshes(part.gameObject);

            Assert.That(states.Select(state => state.name), Is.EqualTo(new[]
                { "Whole", "Headless", "WithoutTail", "Opened", "BackAndBone", "Bone" }));
            Assert.That(states[3].GetComponentsInChildren<MeshFilter>(true).Length, Is.EqualTo(3));
            Assert.That(states[4].GetComponentsInChildren<MeshFilter>(true).Length, Is.EqualTo(2));
            var neck = (Vector3)Get(parts, "neckContact");
            var tailCut = (Vector3)Get(parts, "tailContact");
            Assert.That(neck.z, Is.EqualTo(head.transform.localPosition.z + head.GetComponent<MeshFilter>().sharedMesh.bounds.min.z).Within(.0001f));
            Assert.That(tailCut.z, Is.EqualTo(tail.transform.localPosition.z + tail.GetComponent<MeshFilter>().sharedMesh.bounds.max.z).Within(.0001f));
            Assert.That(neck.z, Is.EqualTo(states[1].transform.localPosition.z + states[1].GetComponent<MeshFilter>().sharedMesh.bounds.max.z).Within(.0001f));
            Assert.That(tailCut.z, Is.EqualTo(states[2].transform.localPosition.z + states[2].GetComponent<MeshFilter>().sharedMesh.bounds.min.z).Within(.0001f));
            Assert.That(neck.y, Is.GreaterThan(0));
            Assert.That(tailCut.y, Is.GreaterThan(0));
            Assert.That(neck.z, Is.GreaterThan(tailCut.z));

            foreach (var surface in (Component[])Get(controller, "fillets"))
            {
                var cache = Get(surface, "cutCache");
                Assert.That(RuntimeReflection.Invoke(cache, "get_IsValid"), Is.EqualTo(true));
                var meshes = (Mesh[])Get(cache, "remainingMeshes");
                Assert.That(meshes.Length, Is.EqualTo(13));
                Assert.That(cache.GetType().GetField("surfaceContacts"), Is.Null,
                    "The common serialized cache format must stay compatible with Stage3.");
                var contacts = (Vector3[])Get(parts, "surfaceContacts");
                Assert.That(contacts.Length, Is.EqualTo(12));
                var cuts = (float[])Get(cache, "cutPositions");
                for (int i = 0; i < 12; i++)
                {
                    Assert.That(contacts[i].z, Is.EqualTo(i == 11 ? (cuts[10] + cuts[11]) / 2 : cuts[i]).Within(.00001f));
                    var bounds = meshes[i].bounds;
                    bounds.Expand(.0005f);
                    Assert.That(bounds.Contains(contacts[i]), Is.True, "Contact outside remaining portion " + i);
                }
                Assert.That(meshes.Take(12).All(mesh => mesh != null && mesh.vertexCount > 0), Is.True);
            }
        }

        private static void CheckMackerelMeshes(GameObject model)
        {
            Assert.That(model, Is.Not.Null);
            var meshFilters = model.GetComponentsInChildren<MeshFilter>(true);
            Assert.That(meshFilters, Is.Not.Empty, model.name);
            foreach (var filter in meshFilters)
            {
                Assert.That(filter.sharedMesh, Is.Not.Null, filter.name);
                Assert.That(filter.sharedMesh.vertexCount, Is.GreaterThan(0), filter.name);
                Assert.That(AssetDatabase.GetAssetPath(filter.sharedMesh).ToLowerInvariant(), Does.Contain("mackerel"), filter.name);
                var renderer = filter.GetComponent<MeshRenderer>();
                Assert.That(renderer, Is.Not.Null, filter.name);
                Assert.That(renderer.sharedMaterials.Any(material =>
                {
                    if (!material) return false;
                    bool bone = filter.sharedMesh.name == "MS_Mackerel_Bone";
                    if (bone && material.mainTexture != null) return false;
                    var texture = bone ? material.GetTexture("_BumpMap") : material.mainTexture;
                    return texture != null && AssetDatabase.GetAssetPath(texture).Contains("/Fish/Stage05/");
                }), Is.True, "The matching source texture must be bound to " + filter.name);
                var scale = filter.transform.lossyScale;
                Assert.That(Mathf.Min(scale.x, scale.y, scale.z), Is.GreaterThan(0), filter.name);
            }
        }

        private static object Get(object target, string name) => RuntimeReflection.GetField(target, name);
    }
}
