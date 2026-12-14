using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using static SashimiBoy.EditorTools.TwoFilletWorkstation;
using Object = UnityEngine.Object;

namespace SashimiBoy.EditorTools
{
    public static class Stage05PlayableAuthoring
    {
        public const string Root = "Assets/_SashimiBoy/Art/Generated/Stage05Mackerel";
        public const string SourceRoot = "Assets/_SashimiBoy/Art/Source/DayWorld/Fish/Stage05";
        public const string ScenePath = "Assets/_SashimiBoy/Scenes/Stage05_Mackerel.unity";
        public const string AssemblyPath = Root + "/Prefabs/PF_Stage05_MackerelAssembly.prefab";
        public const string SlicePath = Root + "/Prefabs/PF_Stage05_MackerelSlice.prefab";
        public const string CachePath = Root + "/MackerelFilletCache.asset";
        private enum Role { Whole, Head, Headless, Tail, WithoutTail, Guts, Fillet, Bone, Slice }
        private static readonly string[] MeshHashes = {
            "7e80109d160d34d3263cc2b971d264353189b81e8c3e29ebd5bc1c6fef5e164f",
            "083b50cf897035d803090a810a8f15e611ab73167b8c345f7fc080bb78a2de28",
            "78ae51cbdb75e5e30710dc627da6bae4fbbdae5cbd6094a9970c77606f59c83f",
            "ec89f08d359977fb498d6285922fc90220bd64095147b7fb7b44ab6fb4007d58",
            "38b1feedcdf48c6b3f3ba0fcc07162a834b029775681c62b90ea847d4cf3b17c",
            "0494083dbd2ddc9a726a58f6352bacd0d28cd9d41d57c7883e2405af4976c90d",
            "55324a7579649e31f449cf3767a1f550e8edb08caf530b4377f6e52fcd32cf10",
            "a137b325269e517b596dcb330b12ad118776df64192cd9482adc5e7b9e04e18d",
            "491bf25a9475b5be703f35c05a1af827dca8922339ff4c2e5b3a757009013935" };
        private static readonly string[] TextureNames = {
            "mackerel_fish_3d_model_basecolor.jpg",
            "mackerel_fish_head_3d_model_basecolor.jpg",
            "mackerel_fish_3d_model_basecolor.jpg",
            "fish_tail_3d_model_basecolor.jpg",
            "mackerel_fish_3d_model_basecolor.jpg",
            "animal_organ_3d_model_basecolor.jpg",
            "raw_fish_fillet_3d_model_basecolor.jpg",
            "ea2555da-f9ac-4ba7-86e7-12e29d36ddfe_normal.jpg",
            "raw_fish_fillet_3d_model_basecolor.jpg" };
        private static readonly string[] TextureHashes = {
            "4960f32de63f72b49923a64962174f506cadd05ee0af28b3c17d85c4ffdcdbce",
            "ad768fd0c8dfb43ced89805873e73ae2ea9a3c4a458d7ffea4ef4ada96a9ef23",
            "facf94f05567db7cc7e75ffac5749dabd307199124d3c78775ce71e25262dff4",
            "1a3df4f8fafd46f5f6bf158758b191ac48ea2663d9900b15497fd2d3531997fe",
            "d9b3f5c96cb9730f30ff3bbf5ea7f0eb702d76f1a1638434e1d5ea2df6c80295",
            "a1710d8baa8d792a14198c8481438614be87ba808629f406e9fe22740ddd35aa",
            "47f75af83fa15362916282cab30a7efb6ddbfe35c96164e9d76db0d7144b715c",
            "ae560a273e0a7c293a29fb353a083c6015bcc1999a15da7a0f67fed9ccc8ddd0",
            "b42a84bc4144b28479f4aab6e71f7c59762c4d32b87a07b690711cd4f407e6ca" };
        private static string MeshPath(string name) => Root + "/Meshes/MS_Mackerel_" + name + ".asset";

        [MenuItem("Sashimi Boy/Stage 05/Apply Playable Mackerel Stage")]
        public static void ApplyBatch()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Exit Play mode before authoring.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                Require(!SceneManager.GetSceneAt(i).isDirty, "Save unsaved scenes before authoring.");
            var protectedHashes = new[] { Stage01PlayableAuthoring.ScenePath, Stage02RockfishAuthoring.ScenePath,
                Stage03PlayableAuthoring.ScenePath, Stage04PlayableAuthoring.ScenePath,
                Stage03PlayableAuthoring.ChartPath, Stage04ChartAuthoring.ChartPath }.ToDictionary(p => p, Hash);
            Ensure(Root + "/Meshes"); Ensure(Root + "/Materials"); Ensure(Root + "/Prefabs");
            var meshes = new Mesh[MeshHashes.Length];
            var materials = new Material[MeshHashes.Length];
            foreach (Role role in Enum.GetValues(typeof(Role)))
            {
                int i = (int)role;
                string input = Root + "/Inputs/" + role + ".obj";
                string path = SourceRoot + "/" + role + "/" + TextureNames[i];
                Require(Hash(input) == MeshHashes[i] && Hash(path) == TextureHashes[i], "Mackerel input changed: " + role);
                var mesh = ReadObj(input, Quaternion.identity);
                Require(mesh.vertexCount < 200000, "Mackerel geometry budget exceeded: " + role);
                meshes[i] = SaveMesh(mesh, MeshPath(role.ToString()));
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                Require(texture != null, "Missing texture for " + role);
                bool bone = role == Role.Bone;
                if (bone) Require(((TextureImporter)AssetImporter.GetAtPath(path)).textureType == TextureImporterType.NormalMap,
                    "Use the mackerel bone normal map in the normal channel only.");
                // The bone FBX has a diffuse coefficient of 0.8 and only a normal map in its source folder.
                materials[i] = MaterialFor(role.ToString(), bone ? null : texture,
                    bone ? new Color(.8f, .8f, .8f, 1f) : Color.white, bone ? texture : null);
            }
            int fillet = (int)Role.Fillet;
            var cap = MaterialFor("FleshCap", null, SampleFlesh(meshes[fillet], (Texture2D)materials[fillet].mainTexture), null);
            var cache = BuildCache(meshes[fillet], materials[fillet], cap, CachePath, "Mackerel", MeshPath);
            // At the last beat the remaining end piece is removed entirely. Strike its midpoint
            // instead of placing the blade beyond the tapered tip.
            cache.surfaceContacts = cache.cutPositions.Select((z, index) => SurfaceAt(meshes[fillet],
                index == 11 ? (cache.cutPositions[10] + z) * .5f : z)).ToArray();
            EditorUtility.SetDirty(cache);
            AssetDatabase.SaveAssetIfDirty(cache);
            BuildPrefabs(meshes, materials);
            Stage05WorldAuthoring.BuildAssets();
            Stage05ChartAuthoring.BuildChart();
            Bind<Stage05Chart>(ScenePath, Stage05ChartAuthoring.ChartPath, AssemblyPath, CachePath,
                "STAGE 05", "MACKEREL", "고등어",
                "고등어 손질\n\nSpace · 박자에 맞춰 손질\n머리 · 꼬리 · 내장 · 앞 필렛 · 뒤집기 · 뒤 필렛\n각 구간 70% · 필렛 2개 · 회 24점");
            Stage05ChartAuthoring.RegisterScene(ScenePath);
            foreach (var pair in protectedHashes) Require(Hash(pair.Key) == pair.Value, "Existing stage changed: " + pair.Key);
            NormalizeOwnedText();
            Debug.Log("[Stage05Mackerel] Built 9 source meshes, two bespoke trim steps, two fillets and 24 plate slots.");
        }

        private static Material MaterialFor(string role, Texture2D diffuse, Color color, Texture2D normal)
        {
            string name = "MAT_Mackerel_" + role;
            string path = Root + "/Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material) { material = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(material, path); }
            material.name = name; material.mainTexture = diffuse; material.color = color;
            material.SetTexture("_BumpMap", normal);
            if (normal) material.EnableKeyword("_NORMALMAP"); else material.DisableKeyword("_NORMALMAP");
            material.SetFloat("_Metallic", 0); material.SetFloat("_Glossiness", .26f);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material); AssetDatabase.SaveAssetIfDirty(material); return material;
        }

        private static void BuildPrefabs(Mesh[] models, Material[] materials)
        {
            var root = new GameObject("PF_Stage05_MackerelAssembly");
            var slice = new GameObject("PF_Stage05_MackerelSlice");
            try
            {
                var view = root.AddComponent<FlounderAssemblyView>();
                var parts = root.AddComponent<Stage05MackerelParts>();
                var pivot = view.bodyPivot = Child(root.transform, "BodyPivot");
                var storage = Child(root.transform, "Storage");
                view.detachedPartsRoot = Child(root.transform, "DetachedParts");
                view.filletWorkAnchor = Child(root.transform, "FilletWork");
                view.knifeAttachmentAnchor = Child(root.transform, "KnifeAttachment");
                view.handAttachmentAnchor = Child(root.transform, "HandAttachment");
                view.sashimiOutputAnchor = Child(root.transform, "SashimiOutput");
                view.plateOutputAnchor = Child(root.transform, "PlateOutput");

                Bounds Bounds(Role role) => models[(int)role].bounds;
                GameObject Model(Transform parent, Role role, Vector3 position, bool reverse = false)
                {
                    var visual = Visual(parent, role.ToString(), models[(int)role], new[] { materials[(int)role] });
                    visual.transform.localPosition = position;
                    if (reverse) visual.transform.localRotation = Quaternion.Euler(0, 0, 180);
                    return visual;
                }
                FlounderAssemblyPart Part(Role role, string name, Vector3 pose, bool reverse = false)
                {
                    var visual = Model(pivot, role, pose, reverse);
                    visual.name = name;
                    var part = visual.AddComponent<FlounderAssemblyPart>();
                    part.stableId = "Mackerel_" + name;
                    part.storageAnchor = Child(storage, name + "Storage");
                    visual.SetActive(false);
                    return part;
                }

                Model(slice.transform, Role.Slice, Vector3.zero);
                view.sashimiSlicePrefab = PrefabUtility.SaveAsPrefabAsset(slice, SlicePath);
                var whole = Bounds(Role.Whole);
                float neck = whole.max.z - Bounds(Role.Head).size.z;
                float tail = whole.min.z + Bounds(Role.Tail).size.z;
                float centre = (neck + tail) * .5f;
                var headless = Vector3.forward * (neck - Bounds(Role.Headless).max.z);
                var trimmed = Vector3.forward * (neck - Bounds(Role.WithoutTail).max.z);
                Require(Mathf.Abs(headless.z + Bounds(Role.Headless).min.z - whole.min.z) < .001f &&
                        Mathf.Abs(trimmed.z + Bounds(Role.WithoutTail).min.z - tail) < .001f,
                    "Detached pieces do not meet the supplied body cut planes.");
                parts.neckContact = SurfaceAt(models[(int)Role.Whole], neck);
                parts.tailContact = headless + SurfaceAt(models[(int)Role.Headless], tail - headless.z);
                parts.bellyContact = trimmed + SurfaceAt(models[(int)Role.WithoutTail], .04f);
                view.head = Part(Role.Head, "Head", Vector3.forward * (neck - Bounds(Role.Head).min.z));
                view.headStorageAnchor = view.head.storageAnchor;
                parts.tail = Part(Role.Tail, "Tail", Vector3.forward * (tail - Bounds(Role.Tail).max.z));
                parts.guts = Part(Role.Guts, "Guts", Vector3.forward * parts.bellyContact.z);
                float thickness = Bounds(Role.Bone).extents.y - Bounds(Role.Fillet).min.y;
                var front = new Vector3(0, thickness, centre);
                var rear = new Vector3(0, -thickness, centre);
                view.wholeFillets = new[] { Part(Role.Fillet, "FrontWholeFillet", front),
                    Part(Role.Fillet, "BackWholeFillet", rear, true) };
                view.wholeFilletStorageAnchors = view.wholeFillets.Select(p => p.storageAnchor).ToArray();
                GameObject OpenBody(bool both)
                {
                    var body = Child(pivot, both ? "Opened" : "BackAndBone");
                    Model(body, Role.Bone, Vector3.forward * centre);
                    if (both) Model(body, Role.Fillet, front);
                    Model(body, Role.Fillet, rear, true);
                    return body.gameObject;
                }
                view.bodyStates = new[] { Model(pivot, Role.Whole, Vector3.zero), Model(pivot, Role.Headless, headless),
                    Model(pivot, Role.WithoutTail, trimmed), OpenBody(true), OpenBody(false),
                    Model(pivot, Role.Bone, Vector3.forward * centre) };
                foreach (var state in view.bodyStates.Skip(1)) state.SetActive(false);
                Require(view.sashimiSlicePrefab && PrefabUtility.SaveAsPrefabAsset(root, AssemblyPath),
                    "Could not save the mackerel prefabs.");
            }
            finally { Object.DestroyImmediate(slice); Object.DestroyImmediate(root); }
        }

        // Intersect the cut plane with the actual surface, not the fish's bounding box.
        private static Vector3 SurfaceAt(Mesh mesh, float z)
        {
            var vertices = mesh.vertices; var triangles = mesh.triangles;
            Vector3 highest = new Vector3(0, float.NegativeInfinity, z);
            for (int i = 0; i < triangles.Length; i += 3)
                for (int edge = 0; edge < 3; edge++)
                {
                    Vector3 a = vertices[triangles[i + edge]], b = vertices[triangles[i + (edge + 1) % 3]];
                    if ((a.z > z) == (b.z > z)) continue;
                    Vector3 p = Vector3.Lerp(a, b, (z - a.z) / (b.z - a.z));
                    if (p.y > highest.y) highest = p;
                }
            Require(float.IsFinite(highest.y), "Cut plane does not intersect fish.");
            return highest;
        }

        private static void NormalizeOwnedText()
        {
            var paths = Directory.GetFiles(Root, "*", SearchOption.AllDirectories).Concat(new[] {
                ScenePath, ScenePath + ".meta", Stage05ChartAuthoring.ChartPath, Stage05ChartAuthoring.ChartPath + ".meta",
                "Assets/_SashimiBoy/Data/Generated/Stage_05_Mackerel.asset",
                "Assets/_SashimiBoy/Art/Resources/Day5_jaehoon.prefab",
                "Assets/_SashimiBoy/Art/Resources/Day5_junseok.prefab",
                "Assets/_SashimiBoy/Art/Resources/Day5_jaehoon.prefab.meta",
                "Assets/_SashimiBoy/Art/Resources/Day5_junseok.prefab.meta" });
            foreach (string path in paths)
            {
                if (!new[] { ".asset", ".mat", ".meta", ".prefab", ".unity" }.Contains(Path.GetExtension(path))) continue;
                if (Path.GetExtension(path) == ".asset") { using var stream = File.OpenRead(path); if (stream.ReadByte() != '%') continue; }
                WriteIfDifferent(path, string.Join("\n", File.ReadAllLines(path).Select(line => line.TrimEnd(' ', '\t'))) + "\n");
            }
        }
    }
}
