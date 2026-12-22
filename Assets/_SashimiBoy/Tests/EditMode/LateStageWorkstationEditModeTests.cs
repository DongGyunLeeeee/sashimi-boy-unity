using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace SashimiBoy.Tests
{
    public sealed class LateStageWorkstationEditModeTests
    {
        const string Game = "Assets/_SashimiBoy/";
        const float Tolerance = .0001f;
        static object Get(object target, string field) => RuntimeReflection.GetField(target, field);
        static string Species(int stage) => stage == 6 ? "Yellowtail" : stage == 7 ? "RoughscaleSole" : "ConvictGrouper";
        static string Root(int stage) => $"{Game}Art/Generated/Stage0{stage}{Species(stage)}/";

        // Each row starts with the actual workpiece, followed by the newly detached pieces.
        static readonly string[] Yellowtail =
        {
            "Whole", "Whole Guts1 Guts2", "Whole Head Headless", "Head Jawless Jaw",
            "Jawless BareHead Cheek Cheek2", "Headless Tailless Tail", "Jaw JawMeat",
            "Tailless Spine Ribs", "Tailless Skin Fillet", "Fillet Belly Upper Lower Center",
            "Belly", "Upper", "Lower", "Center"
        };
        static readonly string[] Roughscale =
        {
            "Whole Guts1", "Whole Head Headless", "Headless Tailless Tail",
            "Tailless Skinless BellySkin BackSkin", "Skinless Finless RightFin LeftFin",
            "Finless", "Finless", "Finless Spine HeadFillet TailFillet", "HeadFillet Ribs",
            "HeadFillet", "TailFillet", "Spine", "RightFin", "LeftFin"
        };

        static readonly string[] Grouper =
        {
            "Whole Scaled", "Scaled Head Headless", "Headless Spine Fillet FilletB",
            "Fillet Skin SkinlessFillet", "FilletB SkinB SkinlessFilletB",
            "SkinlessFillet HalfFillet HalfFilletB", "SkinlessFilletB HalfFilletC HalfFilletD",
            "HalfFillet", "HalfFilletB", "HalfFilletC", "HalfFilletD"
        };

        [TestCase(6)]
        [TestCase(7)]
        [TestCase(8)]
        public void Workstation_BindsSavedSceneControllerPartsAndContacts(int stage)
        {
            string label = $"Stage0{stage}_{Species(stage)}";
            string path = $"{Game}Scenes/{label}.unity";
            var buildEntry = EditorBuildSettings.scenes.Single(entry => entry.path == path);
            Assert.That(buildEntry.enabled, Is.True);
            Assert.That(buildEntry.guid.ToString(), Is.EqualTo(AssetDatabase.AssetPathToGUID(path)));
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            // Includes inactive objects, broken serialized references, missing scripts,
            // materials and single active AudioListener/EventSystem checks.
            RuntimeReflection.InvokeStatic("SashimiBoy.EditorTools.Stage01PlayableAuthoring", "ScanScene", scene);
            var scripts = scene.GetRootGameObjects().SelectMany(root =>
                root.GetComponentsInChildren<MonoBehaviour>(true)).ToArray();
            var controller = scripts.Single(s => s.GetType().FullName == "SashimiBoy.Stage03GameController");
            var rig = scripts.Single(s => s.GetType().FullName == "SashimiBoy.LateStageAssembly");
            Assert.That(rig.transform.IsChildOf(controller.transform), Is.True);
            Assert.That(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(rig.gameObject),
                Is.EqualTo($"{Root(stage)}Prefabs/PF_{label}.prefab"));
            Assert.That(Get(rig, "stageNumber"), Is.EqualTo(stage));
            Assert.That(scripts.Any(s => s.GetType().FullName == "SashimiBoy.FlounderAssemblyView"), Is.False);
            foreach (var part in rig.GetComponentsInChildren<Transform>(true)) PositiveScale(part);
            CheckController(controller, stage);

            var portions = (Component[])Get(rig, "portions");
            CollectionAssert.AreEqual(portions, (Component[])Get(controller, "fillets"));
            Assert.That(portions.Length, Is.EqualTo(stage == 7 ? 2 : 4));
            var steps = (object[])Get(rig, "steps");
            Assert.That(steps.Length, Is.EqualTo(stage == 8 ? 11 : 14));
            var rows = stage == 6 ? Yellowtail : stage == 7 ? Roughscale : Grouper;
            int firstSlice = stage == 6 ? 10 : stage == 7 ? 9 : 7;
            var retained = stage == 8 ? Array.Empty<int>() : stage == 6 ? new[] { 0, 1, 7 } : new[] { 0, 5, 6, 8 };
            for (int i = 0; i < steps.Length; i++)
            {
                string[] roles = rows[i].Split(' ');
                var step = steps[i];
                var target = (Transform)Get(step, "target");
                Assert.That(target.name, Is.EqualTo(roles[0]), $"Stage {stage}, section {i}");
                Assert.That(target, Is.EqualTo(rig.transform.Find(roles[0])));
                Assert.That((bool)Get(step, "keepTarget"), Is.EqualTo(retained.Contains(i)), roles[0]);
                var outputs = (Transform[])Get(step, "outputs");
                CollectionAssert.AreEqual(roles.Skip(1).Select(name => rig.transform.Find(name)), outputs, rows[i]);
                var origins = (Vector3[])Get(step, "origins");
                Assert.That(origins.Length, Is.EqualTo(outputs.Length));
                Assert.That(origins.All(p => float.IsFinite(p.sqrMagnitude)), Is.True);
                foreach (var output in outputs) CheckModel(output, stage, output.name);
                Mesh mesh = CheckModel(target, stage, roles[0]);
                var points = (Vector3[])Get(step, "contacts");
                Assert.That(points.Length, Is.GreaterThan(0));
                if (outputs.Length == 2 && (outputs[0].name == "Head" || outputs[1].name == "Tail"))
                {
                    var front = outputs[0].GetComponent<MeshFilter>().sharedMesh.bounds;
                    var rear = outputs[1].GetComponent<MeshFilter>().sharedMesh.bounds;
                    Assert.That(origins[0].z + front.min.z, Is.EqualTo(points[0].z).Within(Tolerance));
                    Assert.That(origins[1].z + rear.max.z, Is.EqualTo(points[0].z).Within(Tolerance));
                }
                if (stage == 8 && (i == 5 || i == 6))
                {
                    // The nearer piece starts on the inside of its storage lane.
                    float outward = i == 5 ? 1f : -1f;
                    float halfWidth = outputs[0].GetComponent<MeshFilter>().sharedMesh.bounds.size.x;
                    Assert.That(outward * (origins[1].x - origins[0].x), Is.GreaterThan(halfWidth));
                }
                int portion = i - firstSlice;
                if (portion >= 0 && portion < portions.Length)
                    CheckCache(stage, rig, portions[portion], target, points);
                else
                {
                    CheckSurface(mesh, points, stage == 7 && i == 7);
                    for (int k = 0; k < points.Length; k++)
                    {
                        float progress = k / (float)Math.Max(1, points.Length - 1);
                        var actual = (Vector3)RuntimeReflection.Invoke(rig, "Contact", i, progress);
                        Assert.That(Vector3.Distance(actual, target.TransformPoint(points[k])), Is.LessThan(Tolerance));
                    }
                }
                var chips = (Transform[])Get(step, "fragments");
                if (stage == 7 && i >= 11) CheckFragments(target, mesh, chips, points);
                else Assert.That(chips, Is.Empty);
            }

            var servings = (GameObject[])Get(rig, "servings");
            Assert.That(servings.Length, Is.EqualTo(stage == 6 ? 5 : stage == 7 ? 2 : 1));
            for (int i = 0; i < servings.Length; i++)
            {
                string role = stage == 8 ? "Slice" : "Slice" + (i + 1);
                Assert.That(AssetDatabase.GetAssetPath(servings[i]), Is.EqualTo($"{Root(stage)}Prefabs/PF_{Species(stage)}_{role}.prefab"));
                Assert.That(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(servings[i]), Is.Zero);
                PositiveScale(servings[i].transform);
                CheckModel(servings[i].transform, stage, role);
            }
            CheckTools(stage, rig, steps);
        }

        static void CheckController(Component controller, int stage)
        {
            var chart = (ScriptableObject)Get(controller, "chart");
            Assert.That(AssetDatabase.GetAssetPath(chart), Is.EqualTo($"{Game}Data/Generated/Stage0{stage}PlayableChart.asset"));
            Assert.That(Get(chart, "stageNumber"), Is.EqualTo(stage));
            var clock = Get(controller, "clock");
            Assert.That(Get(clock, "playOnStart"), Is.False);
            Assert.That(Get(controller, "autoStart"), Is.True);
            var clip = ((AudioSource)Get(clock, "audioSource")).clip;
            Assert.That(clip, Is.EqualTo(Get(chart, "music")));
            string file = stage == 6 ? "yellowtail.wav" : stage == 7 ? "RoughscaleSole.wav" : "ConvictGrouper.wav";
            Assert.That(AssetDatabase.GetAssetPath(clip), Is.EqualTo($"{Game}Audio/Music/Stage_0{stage}_{Species(stage)}/{file}"));
            var cooking = Get(controller, "cooking");
            foreach (string field in new[] { "gameCamera", "body", "knifeRoot", "grip", "contact" })
                Assert.That((UnityEngine.Object)Get(cooking, field) != null, Is.True, field);
            foreach (string field in new[] { "startPanel", "pausePanel", "failurePanel", "resultPanel", "resultText", "sliceRoot" })
                Assert.That((UnityEngine.Object)Get(controller, field) != null, Is.True, field);
            var hud = Get(controller, "hudView");
            var shared = Get(hud, "shared");
            Assert.That(((Text)Get(shared, "stageTitleText")).text, Is.EqualTo($"STAGE 0{stage}"));
            Assert.That(((Text)Get(shared, "fishTypeText")).text, Is.EqualTo(stage == 6 ? "YELLOWTAIL / 방어" : stage == 7 ? "ROUGHSCALE SOLE / 줄가자미" : "CONVICT GROUPER / 능성어"));
            Assert.That(((Text)Get(hud, "startText")).text, Does.StartWith(stage == 6 ? "방어 손질" : stage == 7 ? "줄가자미 손질" : "능성어 손질"));
            var slots = (Transform[])Get(controller, "plateSlots");
            Assert.That(slots.Length, Is.EqualTo(24));
            Assert.That(slots.Select(slot => slot.position).Distinct().Count(), Is.EqualTo(24));
            Assert.That((float)Get(controller, "sliceUniformScale"), Is.GreaterThan(0f));
        }

        static void PositiveScale(Transform part)
        {
            var scale = part.localScale;
            Assert.That(Mathf.Min(scale.x, scale.y, scale.z), Is.GreaterThan(0f), part.name);
        }

        static Mesh CheckModel(Transform part, int stage, string role)
        {
            if (stage == 8 && (role == "FilletB" || role == "SkinlessFilletB" || role == "SkinB"))
                role = role.Substring(0, role.Length - 1);
            if (stage == 8 && role.StartsWith("HalfFillet", StringComparison.Ordinal)) role = "HalfFillet";
            if (role == "Cheek2") role = "Cheek";
            if (role == "Guts1") stage = 6;
            string textureRole = stage == 7 && role == "Tail" ? "Headless" : role;
            var mesh = part.GetComponent<MeshFilter>().sharedMesh;
            Assert.That(AssetDatabase.GetAssetPath(mesh), Is.EqualTo($"{Root(stage)}Meshes/MS_{Species(stage)}_{role}.asset"));
            Assert.That(mesh.vertexCount, Is.GreaterThan(0));
            var material = part.GetComponent<MeshRenderer>().sharedMaterial;
            Assert.That(AssetDatabase.GetAssetPath(material), Is.EqualTo($"{Root(stage)}Materials/MAT_{Species(stage)}_{role}.mat"));
            Assert.That(AssetDatabase.GetAssetPath(material.mainTexture),
                Does.StartWith($"{Game}Art/Source/DayWorld/Fish/Stage0{stage}/{textureRole}/"));
            return mesh;
        }

        static void CheckCache(int stage, Component rig, Component surface, Transform target, Vector3[] points)
        {
            Assert.That(surface.transform, Is.EqualTo(target));
            var cache = (ScriptableObject)Get(surface, "cutCache");
            string role = stage == 8 ? "HalfFillet" : target.name;
            Assert.That(AssetDatabase.GetAssetPath(cache), Is.EqualTo($"{Root(stage)}{role}Cuts.asset"));
            Assert.That(RuntimeReflection.Invoke(cache, "get_IsValid"), Is.True);
            var cuts = (float[])Get(cache, "cutPositions");
            var remaining = (Mesh[])Get(cache, "remainingMeshes");
            Assert.That(remaining[0], Is.EqualTo(target.GetComponent<MeshFilter>().sharedMesh));
            Assert.That(Get(cache, "surfaceMaterial"), Is.EqualTo(target.GetComponent<MeshRenderer>().sharedMaterial));
            Assert.That(cuts.Length, Is.EqualTo(stage == 7 ? 12 : 6));
            Assert.That(points.Length, Is.EqualTo(cuts.Length));
            Assert.That(remaining.Length, Is.EqualTo(cuts.Length + 1));
            Assert.That(remaining[cuts.Length] == null, Is.True);
            for (int k = 0; k < cuts.Length; k++)
            {
                Mesh mesh = remaining[k];
                if (k > 0)
                {
                    Assert.That(mesh.bounds.min.z, Is.EqualTo(cuts[k - 1]).Within(Tolerance), mesh.name);
                    Assert.That(mesh.bounds.size.z, Is.LessThan(remaining[k - 1].bounds.size.z));
                    Assert.That(mesh.subMeshCount, Is.EqualTo(2));
                    Assert.That(mesh.GetIndexCount(1), Is.GreaterThan(0u));
                }
                float z = k == cuts.Length - 1 ? (cuts[k - 1] + cuts[k]) * .5f : cuts[k];
                Assert.That(points[k].z, Is.EqualTo(z).Within(Tolerance));
                CheckSurface(mesh, new[] { points[k] }, false);
                var worldPoint = (Vector3)RuntimeReflection.Invoke(rig, "SurfacePoint", surface, k);
                Assert.That(Vector3.Distance(worldPoint, target.TransformPoint(points[k])), Is.LessThan(Tolerance));
            }
        }

        // For a fixed longitudinal plane the extreme of a triangle lies on an
        // edge. Check both the visible height and lateral position independently.
        static void CheckSurface(Mesh mesh, Vector3[] points, bool underside)
        {
            var vertices = mesh.vertices;
            var indices = mesh.triangles;
            foreach (var point in points)
            {
                double highest = double.NegativeInfinity, error = double.PositiveInfinity;
                double sign = underside ? -1 : 1;
                for (int j = 0; j < indices.Length; j++)
                {
                    var a = vertices[indices[j]];
                    var b = vertices[indices[j % 3 == 2 ? j - 2 : j + 1]];
                    if (a.z == b.z || point.z < Math.Min(a.z, b.z) || point.z > Math.Max(a.z, b.z)) continue;
                    double t = (point.z - (double)a.z) / (b.z - (double)a.z);
                    double y = a.y + t * (b.y - (double)a.y);
                    double x = a.x + t * (b.x - (double)a.x);
                    highest = Math.Max(highest, sign * y);
                    error = Math.Min(error, Math.Abs(point.x - x) + Math.Abs(point.y - y));
                }
                Assert.That(highest, Is.EqualTo(sign * point.y).Within(Tolerance), mesh.name + " at " + point);
                Assert.That(error, Is.LessThan(Tolerance), mesh.name + " at " + point);
            }
        }

        static void CheckFragments(Transform target, Mesh source, Transform[] pieces, Vector3[] points)
        {
            int count = target.name == "LeftFin" ? 12 : 7;
            Assert.That(pieces.Length, Is.EqualTo(count));
            Assert.That(points.Length, Is.EqualTo(count));
            long indices = 0;
            for (int k = 0; k < pieces.Length; k++)
            {
                var piece = pieces[k];
                float middle = Mathf.Lerp(source.bounds.min.z, source.bounds.max.z, (k + .5f) / count);
                Assert.That(points[k].z, Is.EqualTo(middle).Within(Tolerance), piece.name);
                Assert.That(piece.parent, Is.EqualTo(target));
                Assert.That(piece.name, Is.EqualTo($"{target.name}_Chip_{k}"));
                var mesh = piece.GetComponent<MeshFilter>().sharedMesh;
                Assert.That(mesh.GetIndexCount(0), Is.GreaterThan(0u));
                Assert.That(piece.GetComponent<MeshRenderer>().sharedMaterial, Is.EqualTo(target.GetComponent<MeshRenderer>().sharedMaterial));
                indices += mesh.GetIndexCount(0);
            }
            Assert.That(indices, Is.EqualTo((long)source.GetIndexCount(0)), target.name);
        }

        static void CheckTools(int stage, Component rig, object[] steps)
        {
            var wire = (LineRenderer)Get(rig, "wire");
            var marks = (LineRenderer[])Get(rig, "incisions");
            if (stage == 6)
            {
                Assert.That(wire.useWorldSpace, Is.True);
                Assert.That(wire.positionCount, Is.GreaterThan(1));
                Assert.That(marks, Is.Empty);
                return;
            }
            Assert.That(wire == null, Is.True);
            if (stage == 8)
            {
                Assert.That(marks, Is.Empty);
                var scaler = (Transform)Get(rig, "scaler");
                var mesh = CheckModel(scaler, stage, "Scaler");
                Assert.That(mesh.bounds.Contains((Vector3)Get(rig, "scalerGrip")));
                var tooth = (Vector3)Get(rig, "scalerContact");
                var vertices = mesh.vertices;
                Assert.That(mesh.triangles.Any(i => Vector3.Distance(vertices[i], tooth) < .00001f),
                    Is.True, "The contact must be a tooth on a rendered triangle.");
                var actor = Resources.Load<GameObject>("Day8_seojin");
                Assert.That(actor, Is.Not.Null);
                var body = CheckModel(actor.transform, stage, "Seojin");
                Assert.That(body.bounds.min.y, Is.EqualTo(0).Within(Tolerance));
                Assert.That(body.bounds.size.y, Is.EqualTo(1.7f).Within(.01f));
                Assert.That(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(actor), Is.Zero);
                return;
            }
            Assert.That(marks.Length, Is.EqualTo(4));
            for (int i = 0; i < marks.Length; i++)
            {
                var step = steps[i < 2 ? 5 : 7];
                var contacts = (Vector3[])Get(step, "contacts");
                Assert.That(contacts.Length, Is.EqualTo(2));
                Assert.That(marks[i].transform.parent, Is.EqualTo((Transform)Get(step, "target")));
                Assert.That(marks[i].useWorldSpace, Is.False);
                Assert.That(marks[i].positionCount, Is.EqualTo(3));
                var offset = marks[i].GetPosition(1) - contacts[i % 2];
                Assert.That(Vector3.Distance(offset, Vector3.up * (i < 2 ? .002f : -.002f)), Is.LessThan(Tolerance));
            }
        }
    }
}
