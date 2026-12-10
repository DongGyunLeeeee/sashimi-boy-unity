using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace SashimiBoy.EditorTools
{
    // Owns only the new Mullet outputs. The three existing workstations are read-only.
    public static class Stage04PlayableAuthoring
    {
        public const string Root = "Assets/_SashimiBoy/Art/Generated/Stage04Mullet";
        public const string SourceRoot = "Assets/_SashimiBoy/Art/Source/DayWorld/Fish/Stage04";
        public const string ScenePath = "Assets/_SashimiBoy/Scenes/Stage04_Mullet.unity";
        public const string AssemblyPath = Root + "/Prefabs/PF_Stage04_MulletAssembly.prefab";
        public const string SlicePath = Root + "/Prefabs/PF_Stage04_MulletSlice.prefab";
        public const string CachePath = Root + "/MulletFilletCache.asset";
        public const string ReportPath = Root + "/Stage04MulletGeometry.json";
        private static readonly string[] Roles = { "Whole", "Head", "Fillet", "Slice" };
        private static readonly string[] ObjHashes = {
            "7ec550d455ca686e58d5879f49156f89c02ed2aadce2dca42869123a1638dab9",
            "5b020b55f78f5b38a573214ac48406d4def88b46c117a83d0d25090b3d35ab98",
            "013c6982ef40b5813b9faef3cb3f21514c6a5dc23344aab4f87fa928facd8fe7",
            "844ed1fe9f0bdfecaf852a6e90de2cc884ebef8e920521996833f8600a85cb18" };
        private static readonly string[] TextureNames = {
            "silver_fish_3d_model_basecolor.jpg", "fish_head_3d_model_basecolor.jpg",
            "raw_fish_fillet_3d_model_basecolor.jpg", "raw_fish_fillet_3d_model_basecolor.jpg" };
        private static readonly string[] TextureHashes = {
            "3694774aab91eecd4b54127f3dd1bbba9d05d2b717a03e2f59d106425d4c233b",
            "de0349e381e80715ac4a5178e442fbec28a4c90e022eb1df743f3cb0d0d6670b",
            "c25e2e2dd403ceeae19476ded6e116b0f7f5e7ca58785300a06ac729b663e337",
            "8e1afe297a14a0e815a934eab0d931a6dd7b2a16c1dfe889999da782c1cb75f7" };

        [Serializable] private sealed class GeometryReceipt
        {
            public string algorithm = "Stage04Mullet-1";
            public string coordinateContract = "Source-backed compact OBJ inputs; proper 180-degree Y rotation for Whole/Head/Fillet gives head +Z, working face +Y; positive uniform scene scale. Original OBJ/FBX/texture bytes are unchanged.";
            public string capContract = "Existing closed-plane fillet clipping; original exterior UV interpolation; opaque untextured cap color measured from the actual fillet diffuse UV samples. Runtime swaps immutable meshes only.";
            public string skinContract = "Original Whole exterior triangles clipped to the working side; inward 1.5mm shell and boundary walls, separate discarded skins. Attached and separated fillets use the same actual Fillet mesh/material and pose.";
            public string compatibilityContract = "Four dormant legacy-library parts satisfy the unchanged assembly schema; only the two whole-side fillets are playable or emitted.";
            public string[] inputSha256, textureSha256;
            public int[] vertices, triangles, cacheVertices;
            public float neckZ, coreBottomY, coreTopY;
            public Color fleshColor;
        }

        [MenuItem("Sashimi Boy/Stage 04/Apply Playable Mullet Stage")]
        public static void ApplyBatch()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Exit Play mode before Stage4 authoring.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                Require(!SceneManager.GetSceneAt(i).isDirty, "Save unsaved scenes before Stage4 authoring.");
            var protectedPaths = new[] { Stage01PlayableAuthoring.ScenePath, Stage02RockfishAuthoring.ScenePath,
                Stage03PlayableAuthoring.ScenePath, Stage03PlayableAuthoring.ChartPath,
                "Assets/_SashimiBoy/Data/Generated/Stage_03_Sole.asset" };
            var protectedHashes = protectedPaths.ToDictionary(p => p, Hash);
            Ensure(Root + "/Meshes"); Ensure(Root + "/Materials"); Ensure(Root + "/Prefabs");
            var meshes = new Mesh[4]; var materials = new Material[4];
            var receipt = new GeometryReceipt { inputSha256 = ObjHashes, textureSha256 = TextureHashes,
                vertices = new int[4], triangles = new int[4] };
            for (int i = 0; i < Roles.Length; i++)
            {
                string input = Root + "/Inputs/" + Roles[i] + ".obj";
                string texture = TexturePath(i);
                Require(Hash(input) == ObjHashes[i] && Hash(texture) == TextureHashes[i], "Stage4 source identity differs: " + Roles[i]);
                ConfigureTexture(texture);
                var mesh = ReadObj(input, i == 3 ? Quaternion.identity : Quaternion.Euler(0, 180, 0));
                Require(mesh.vertexCount < 200000, "Compact Stage4 role exceeds the geometry budget: " + Roles[i]);
                receipt.vertices[i] = mesh.vertexCount; receipt.triangles[i] = mesh.triangles.Length / 3;
                meshes[i] = SaveMesh(mesh, MeshPath(Roles[i]));
                materials[i] = SaveMaterial("MAT_Mullet_" + Roles[i], AssetDatabase.LoadAssetAtPath<Texture2D>(texture), Color.white);
            }
            Color flesh = SampleFlesh(meshes[2], AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath(2)));
            var cap = SaveMaterial("MAT_Mullet_FleshCap", null, flesh); receipt.fleshColor = flesh;
            Mesh whole = meshes[0], head = meshes[1], fillet = meshes[2];
            // Actual source dimensions align the head tip and both edible side thicknesses.
            float neck = whole.bounds.max.z - head.bounds.size.z;
            float coreHalf = (whole.bounds.size.y - 2 * fillet.bounds.size.y) * .5f;
            Require(coreHalf > .001f && coreHalf < whole.bounds.extents.y, "The supplied side thickness does not fit the whole fish.");
            float bottom = whole.bounds.center.y - coreHalf, top = whole.bounds.center.y + coreHalf;
            receipt.neckZ = neck; receipt.coreBottomY = bottom; receipt.coreTopY = top;
            var headless = Clip(whole, Vector3.back, -neck);
            headless = SaveMesh(RebucketCaps(headless, neck, null, null), MeshPath("Headless"));
            var back = Clip(headless, Vector3.down, -top);
            back = SaveMesh(RebucketCaps(back, neck, null, top), MeshPath("BackAndCore"));
            var core = Clip(back, Vector3.up, bottom);
            core = SaveMesh(RebucketCaps(core, neck, bottom, top), MeshPath("Core"));
            Mesh frontSkin = SaveMesh(Skin(whole, neck, top, true), MeshPath("FrontSkin"));
            Mesh backSkin = SaveMesh(Skin(whole, neck, bottom, false), MeshPath("BackSkin"));
            var cache = BuildCache(fillet, materials[2], cap);
            receipt.cacheVertices = cache.remainingMeshes.Take(12).Select(m => m.vertexCount).ToArray();
            BuildSlice(meshes[3], materials[3]);
            BuildAssembly(meshes, materials, cap, headless, back, core, frontSkin, backSkin, neck, bottom, top);
            Stage04ChartAuthoring.BuildChart();
            BindScene();
            foreach (var pair in protectedHashes) Require(Hash(pair.Key) == pair.Value, "Stage4 authoring changed existing content: " + pair.Key);
            WriteIfDifferent(ReportPath, JsonUtility.ToJson(receipt, true) + "\n");
            AssetDatabase.ImportAsset(ReportPath, ImportAssetOptions.ForceSynchronousImport);
            NormalizeOwnedText();
            Debug.Log("[Stage04Mullet] Generated source-backed eight-section, two-side, 24-slice stage; Stage1–3 protected content preserved.");
        }

        private static Stage03FilletCutCache BuildCache(Mesh source, Material exterior, Material cap)
        {
            var cache = AssetDatabase.LoadAssetAtPath<Stage03FilletCutCache>(CachePath);
            if (cache == null) { cache = ScriptableObject.CreateInstance<Stage03FilletCutCache>(); AssetDatabase.CreateAsset(cache, CachePath); }
            cache.name = "MulletFilletCache"; cache.modelRole = "MulletWholeFillet";
            cache.surfaceMaterial = exterior; cache.capMaterial = cap;
            cache.remainingMeshes = new Mesh[13]; cache.remainingMeshes[0] = source; cache.cutPositions = new float[12];
            for (int i = 1; i <= 12; i++)
            {
                float z = Mathf.Lerp(source.bounds.min.z, source.bounds.max.z, i / 12f); cache.cutPositions[i - 1] = z;
                if (i < 12) cache.remainingMeshes[i] = SaveMesh(Stage03FilletCutAuthoring.BuildClippedMesh(source, z),
                    MeshPath("Fillet_Remaining_" + i.ToString("00")));
            }
            Require(cache.IsValid, "Stage4 fillet cache is incomplete.");
            EditorUtility.SetDirty(cache); AssetDatabase.SaveAssetIfDirty(cache); return cache;
        }

        private static void BuildSlice(Mesh mesh, Material material)
        {
            var root = new GameObject("PF_Stage04_MulletSlice");
            try { Visual(root.transform, "MulletSlice", mesh, new[] { material }); PrefabUtility.SaveAsPrefabAsset(root, SlicePath); }
            finally { Object.DestroyImmediate(root); }
        }

        private static void BuildAssembly(Mesh[] source, Material[] material, Material cap, Mesh headless, Mesh back,
            Mesh core, Mesh frontSkin, Mesh backSkin, float neck, float bottom, float top)
        {
            var root = new GameObject("PF_Stage04_MulletAssembly");
            try
            {
                var view = root.AddComponent<FlounderAssemblyView>();
                view.bodyPivot = Child(root.transform, "BodyPivot"); view.detachedPartsRoot = Child(root.transform, "DetachedParts");
                var storage = Child(root.transform, "Storage");
                view.headStorageAnchor = Child(storage, "HeadStorage");
                view.filletWorkAnchor = Child(root.transform, "FilletWork");
                view.knifeAttachmentAnchor = Child(root.transform, "KnifeAttachment"); view.handAttachmentAnchor = Child(root.transform, "HandAttachment");
                view.sashimiOutputAnchor = Child(root.transform, "SashimiOutput"); view.plateOutputAnchor = Child(root.transform, "PlateOutput");
                var bodyMat = new[] { material[0], cap };
                float z = (source[0].bounds.min.z + neck) * .5f - source[2].bounds.center.z;
                var frontPose = new Vector3(-source[2].bounds.center.x, top - source[2].bounds.min.y, z);
                var backPose = new Vector3(source[2].bounds.center.x, bottom + source[2].bounds.min.y, z);
                view.bodyStates = new[] {
                    Visual(view.bodyPivot, "WholeFish", source[0], new[] { material[0] }),
                    Visual(view.bodyPivot, "HeadRemovedFish", headless, bodyMat),
                    Attached(view.bodyPivot, "FrontSkinnedCompatibility", back, bodyMat, source[2], material[2], frontPose, false),
                    Visual(view.bodyPivot, "FrontFilletRemoved", back, bodyMat),
                    Attached(view.bodyPivot, "BackSkinnedCompatibility", core, bodyMat, source[2], material[2], backPose, true),
                    Visual(view.bodyPivot, "BothFilletsRemoved", core, bodyMat) };
                view.skinnedBodyStates = new[] {
                    Attached(view.bodyPivot, "FrontSkinnedBody", back, bodyMat, source[2], material[2], frontPose, false),
                    Attached(view.bodyPivot, "BackSkinnedBody", core, bodyMat, source[2], material[2], backPose, true) };
                view.head = Part(view.bodyPivot, "Head", source[1], material[1], view.headStorageAnchor);
                view.head.transform.localPosition = new Vector3(source[0].bounds.center.x - source[1].bounds.center.x,
                    source[0].bounds.center.y - source[1].bounds.center.y, source[0].bounds.max.z - source[1].bounds.max.z);
                view.fillets = new FlounderAssemblyPart[4]; view.filletStorageAnchors = new Transform[4];
                for (int i = 0; i < 4; i++)
                {
                    view.filletStorageAnchors[i] = Child(storage, "LegacyLibraryStorage" + i);
                    view.fillets[i] = Part(view.bodyPivot, "DormantLibraryFillet" + i, source[2], material[2], view.filletStorageAnchors[i]);
                }
                view.skins = new FlounderAssemblyPart[2]; view.skinStorageAnchors = new Transform[2];
                view.wholeFillets = new FlounderAssemblyPart[2]; view.wholeFilletStorageAnchors = new Transform[2];
                for (int i = 0; i < 2; i++)
                {
                    string side = i == 0 ? "Front" : "Back";
                    view.skinStorageAnchors[i] = Child(storage, side + "SkinDiscard");
                    view.wholeFilletStorageAnchors[i] = Child(storage, side + "WholeFilletStorage");
                    view.skins[i] = Part(view.bodyPivot, side + "Skin", i == 0 ? frontSkin : backSkin, material[0], view.skinStorageAnchors[i]);
                    view.skins[i].separationDuration = .65f; view.skins[i].separationLift = .08f;
                    view.wholeFillets[i] = Part(view.bodyPivot, side + "WholeFillet", source[2], material[2], view.wholeFilletStorageAnchors[i]);
                    view.wholeFillets[i].transform.localPosition = i == 0 ? frontPose : backPose;
                    view.wholeFillets[i].transform.localRotation = i == 0 ? Quaternion.identity : Quaternion.Euler(0, 0, 180);
                }
                view.sashimiSlicePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SlicePath);
                foreach (var body in view.bodyStates) body.SetActive(false);
                foreach (var body in view.skinnedBodyStates) body.SetActive(false);
                view.bodyStates[0].SetActive(true);
                Require(PrefabUtility.SaveAsPrefabAsset(root, AssemblyPath) != null, "Could not save the Stage4 assembly.");
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static GameObject Attached(Transform parent, string name, Mesh body, Material[] bodyMaterials,
            Mesh fillet, Material material, Vector3 pose, bool back)
        {
            var root = Child(parent, name);
            Visual(root, "RetainedBody", body, bodyMaterials);
            var part = Visual(root, "AttachedMulletFillet", fillet, new[] { material });
            part.transform.localPosition = pose; part.transform.localRotation = back ? Quaternion.Euler(0, 0, 180) : Quaternion.identity;
            return root.gameObject;
        }

        private static void BindScene()
        {
            if (!File.Exists(ScenePath)) Require(AssetDatabase.CopyAsset(Stage03PlayableAuthoring.ScenePath, ScenePath), "Could not clone the existing workstation.");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            // Opening a single scene may unload unreferenced imported assets. Resolve
            // the complete saved dependency graphs after that ownership boundary.
            var chart = AssetDatabase.LoadAssetAtPath<Stage04Chart>(Stage04ChartAuthoring.ChartPath);
            var cache = AssetDatabase.LoadAssetAtPath<Stage03FilletCutCache>(CachePath);
            Require(chart != null, "Saved Stage4 chart could not be reloaded after opening the workstation.");
            chart.Validate();
            Require(cache != null && cache.IsValid, "Saved Stage4 cache could not be reloaded after opening the workstation.");
            var controller = All<Stage03GameController>(scene).Single();
            Object.DestroyImmediate(controller.assembly.gameObject);
            var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(AssemblyPath), controller.transform);
            var assembly = root.GetComponent<FlounderAssemblyView>(); controller.assembly = assembly;
            controller.chart = chart; controller.clock.audioSource.clip = chart.music; controller.clock.playOnStart = false;
            controller.fillets = new Stage03FilletSurface[2];
            for (int i = 0; i < 2; i++)
            {
                var surface = assembly.wholeFillets[i].gameObject.AddComponent<Stage03FilletSurface>();
                surface.meshFilter = surface.GetComponentInChildren<MeshFilter>(true); surface.meshRenderer = surface.meshFilter.GetComponent<MeshRenderer>();
                surface.Bind(cache); controller.fillets[i] = surface;
            }
            var board = All<Transform>(scene).Single(t => t.name == "Stage01_BoardRoot");
            float top = board.GetComponentsInChildren<Renderer>(true).Max(r => r.bounds.max.y); controller.boardTop = top;
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0, 90, 0)); root.transform.localScale = Vector3.one;
            var b = BoundsOf(assembly.bodyStates[0]); root.transform.localScale = Vector3.one * (.67f / Mathf.Max(b.size.x, b.size.z));
            b = BoundsOf(assembly.bodyStates[0]); root.transform.position = new Vector3(-b.center.x, top + .01f - b.min.y, -.12f - b.center.z);
            float scale = root.transform.lossyScale.x;
            PositionStorage(assembly.headStorageAnchor, assembly.head, new Vector3(.47f, top + .008f, .20f), scale);
            for (int i = 0; i < 2; i++)
            {
                PositionStorage(assembly.wholeFilletStorageAnchors[i], assembly.wholeFillets[i], new Vector3(-.30f + i * .60f, top + .008f, .28f), scale);
                assembly.skinStorageAnchors[i].SetPositionAndRotation(new Vector3(-.65f, top + .008f, .22f + i * .12f), Quaternion.identity);
            }
            assembly.filletWorkAnchor.SetPositionAndRotation(new Vector3(0, top + .008f, -.12f), Quaternion.Euler(0, -90, 0));
            var plate = All<Transform>(scene).Single(t => t.name == "CompletedFishPlate"); var pb = BoundsOf(plate.gameObject);
            var sb = BoundsOf(assembly.sashimiSlicePrefab);
            float sx = Mathf.Max(.15f, pb.size.x * .70f), sz = Mathf.Max(.12f, pb.size.z * .65f);
            controller.sliceUniformScale = Mathf.Min(sx / 6f / sb.size.x, sz / 4f / sb.size.z) * .90f;
            controller.autoStart = true;
            var shared = controller.hudView.shared;
            shared.stageTitle = "STAGE 04"; shared.fishLabel = "MULLET / 숭어";
            Require(shared.stageTitleText != null && shared.fishTypeText != null && controller.hudView.startText != null, "The cloned workstation header/start text references are incomplete.");
            shared.stageTitleText.text = shared.stageTitle; shared.fishTypeText.text = shared.fishLabel;
            controller.hudView.startText.text = "숭어 손질\n\nSpace · 박자에 맞춰 손질\n앞/뒤 껍질 · 필렛 · 뒤집기 모두 Space\n각 구간 70% · 필렛 2개 · 회 24점";
            foreach (var text in All<UnityEngine.UI.Text>(scene))
                if (text.text.Contains("가자미") || text.text.Contains("FLOUNDER") || text.text.Contains("STAGE 03"))
                { text.text = text.text.Replace("가자미", "숭어").Replace("FLOUNDER", "MULLET").Replace("STAGE 03", "STAGE 04"); EditorUtility.SetDirty(text); }
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            EditorUtility.SetDirty(controller); EditorUtility.SetDirty(controller.hudView.shared);
            Stage03PlayableAuthoring.Scan(scene);
            EditorSceneManager.MarkSceneDirty(scene); Require(EditorSceneManager.SaveScene(scene), "Could not save Stage4 scene.");
            var definition = AssetDatabase.LoadAssetAtPath<StageDefinition>("Assets/_SashimiBoy/Data/Generated/Stage_04_Mullet.asset");
            Require(definition != null && definition.stageId == SashimiBoyConstants.StageIds.Mullet, "Stable Stage4 definition missing.");
            definition.sceneName = "Stage04_Mullet"; definition.displayName = "숭어"; definition.bpm = chart.bpm; definition.implementedInPrototype = true;
            EditorUtility.SetDirty(definition); AssetDatabase.SaveAssetIfDirty(definition);
            var scenes = EditorBuildSettings.scenes.ToList(); int index = scenes.FindIndex(s => s.path == ScenePath);
            if (index < 0) scenes.Add(new EditorBuildSettingsScene(ScenePath, true)); else scenes[index].enabled = true;
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void PositionStorage(Transform anchor, FlounderAssemblyPart part, Vector3 position, float scale)
        {
            Bounds b = part.GetComponentInChildren<MeshFilter>(true).sharedMesh.bounds;
            anchor.SetPositionAndRotation(position - new Vector3(b.center.x, b.min.y, b.center.z) * scale, Quaternion.identity);
        }

        private static Mesh ReadObj(string path, Quaternion rotation)
        {
            var positions = new List<Vector3>(); var normals = new List<Vector3>(); var uvs = new List<Vector2>();
            var output = new List<Vector3>(); var ns = new List<Vector3>(); var tex = new List<Vector2>(); var indices = new List<int>();
            var corners = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (string line in File.ReadLines(path))
            {
                var a = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries); if (a.Length == 0) continue;
                if (a[0] == "v") positions.Add(rotation * new Vector3(F(a[1]), F(a[2]), F(a[3])));
                else if (a[0] == "vn") normals.Add(rotation * new Vector3(F(a[1]), F(a[2]), F(a[3])));
                else if (a[0] == "vt") uvs.Add(new Vector2(F(a[1]), F(a[2])));
                else if (a[0] == "f")
                {
                    Require(a.Length == 4, "Verified Stage4 OBJ must remain triangulated.");
                    for (int i = 1; i <= 3; i++)
                    {
                        if (!corners.TryGetValue(a[i], out int index))
                        {
                            var tuple = a[i].Split('/'); Require(tuple.Length == 3, "Stage4 OBJ corner must retain UV and normal.");
                            index = output.Count; corners.Add(a[i], index);
                            output.Add(positions[int.Parse(tuple[0], CultureInfo.InvariantCulture) - 1]);
                            tex.Add(uvs[int.Parse(tuple[1], CultureInfo.InvariantCulture) - 1]);
                            ns.Add(normals[int.Parse(tuple[2], CultureInfo.InvariantCulture) - 1].normalized);
                        }
                        indices.Add(index);
                    }
                }
            }
            Require(output.Count > 0 && indices.Count > 0, "Empty Stage4 geometry.");
            return MakeMesh(output, ns, tex, new[] { indices.ToArray() });
        }

        private static Mesh Clip(Mesh source, Vector3 normal, float distance)
        {
            Quaternion r = Quaternion.FromToRotation(normal, Vector3.forward);
            Mesh rotated = TransformMesh(source, r), clipped = null;
            try { clipped = Stage03FilletCutAuthoring.BuildClippedMesh(rotated, distance); return TransformMesh(clipped, Quaternion.Inverse(r)); }
            finally { Object.DestroyImmediate(rotated); if (clipped != null) Object.DestroyImmediate(clipped); }
        }

        private static Mesh TransformMesh(Mesh source, Quaternion rotation) => MakeMesh(source.vertices.Select(v => rotation * v).ToList(),
            source.normals.Select(v => rotation * v).ToList(), source.uv.ToList(), Enumerable.Range(0, source.subMeshCount).Select(source.GetTriangles).ToArray());

        private static Mesh RebucketCaps(Mesh mesh, float neck, float? bottom, float? top)
        {
            var vertices = mesh.vertices; var skin = new List<int>(); var flesh = new List<int>(); int[] triangles = mesh.triangles;
            float epsilon = mesh.bounds.size.magnitude * .00002f;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                bool At(int axis, float plane) => Enumerable.Range(0, 3).All(k => Mathf.Abs(vertices[triangles[i + k]][axis] - plane) < epsilon);
                bool cap = At(2, neck) || bottom.HasValue && At(1, bottom.Value) || top.HasValue && At(1, top.Value);
                var target = cap ? flesh : skin; target.Add(triangles[i]); target.Add(triangles[i + 1]); target.Add(triangles[i + 2]);
            }
            mesh.subMeshCount = 2; mesh.SetTriangles(skin, 0); mesh.SetTriangles(flesh, 1); return mesh;
        }

        private sealed class ShellEdge { public int a, b, count; }
        private static Mesh Skin(Mesh whole, float neck, float y, bool front)
        {
            Bounds crop = whole.bounds; Vector3 min = crop.min, max = crop.max; max.z = neck;
            if (front) min.y = y; else max.y = y; crop.SetMinMax(min, max);
            Mesh outer = GeneratedMeshCrop.Crop(whole, Matrix4x4.identity, crop, "MulletSkinOuter");
            try
            {
                var vs = outer.vertices.ToList(); var ns = outer.normals.ToList(); var uv = outer.uv.ToList();
                int count = vs.Count; var tris = outer.triangles.ToList(); int exteriorIndices = tris.Count;
                var edges = new Dictionary<string, ShellEdge>(StringComparer.Ordinal);
                string Point(int i) => Vector3Int.RoundToInt(vs[i] * 1000000f).ToString();
                for (int i = 0; i < exteriorIndices; i += 3)
                    for (int k = 0; k < 3; k++)
                    {
                        int a = tris[i + k], b = tris[i + (k + 1) % 3]; string p = Point(a), q = Point(b);
                        string key = string.CompareOrdinal(p, q) < 0 ? p + ":" + q : q + ":" + p;
                        if (edges.TryGetValue(key, out var edge)) edge.count++; else edges.Add(key, new ShellEdge { a = a, b = b, count = 1 });
                    }
                for (int i = 0; i < count; i++) { vs.Add(vs[i] - ns[i] * .0015f); ns.Add(-ns[i]); uv.Add(uv[i]); }
                for (int i = 0; i < exteriorIndices; i += 3) tris.AddRange(new[] { tris[i] + count, tris[i + 2] + count, tris[i + 1] + count });
                foreach (var edge in edges.Values.Where(e => e.count == 1)) tris.AddRange(new[] { edge.a, edge.a + count, edge.b, edge.b, edge.a + count, edge.b + count });
                Require(exteriorIndices > 0, "Missing actual Stage4 discarded skin geometry.");
                return MakeMesh(vs, ns, uv, new[] { tris.ToArray() });
            }
            finally { Object.DestroyImmediate(outer); }
        }

        private static Color SampleFlesh(Mesh mesh, Texture2D texture)
        {
            Require(texture != null, "Stage4 fillet diffuse did not import as a Texture2D.");
            Require(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null, "Stage4 flesh sampling requires graphics-enabled Editor mode.");
            var previous = RenderTexture.active; bool previousSrgb = GL.sRGBWrite;
            var target = RenderTexture.GetTemporary(256, 256, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var readback = new Texture2D(256, 256, TextureFormat.RGBA32, false, false);
            try
            {
                GL.sRGBWrite = QualitySettings.activeColorSpace == ColorSpace.Linear;
                Graphics.Blit(texture, target); RenderTexture.active = target; readback.ReadPixels(new Rect(0, 0, 256, 256), 0, 0); readback.Apply();
                var r = new List<float>(); var g = new List<float>(); var b = new List<float>();
                var uv = mesh.uv; var normals = mesh.normals; int[] triangles = mesh.triangles;
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    int a = triangles[i], c = triangles[i + 1], d = triangles[i + 2];
                    if (normals[a].y + normals[c].y + normals[d].y < .3f) continue;
                    Vector2 t = (uv[a] + uv[c] + uv[d]) / 3f; Color pixel = readback.GetPixelBilinear(t.x, t.y);
                    if (pixel.grayscale < .35f || pixel.grayscale > .95f) continue;
                    r.Add(pixel.r); g.Add(pixel.g); b.Add(pixel.b);
                }
                Require(r.Count >= 64, "The actual fillet has insufficient sampled flesh pixels; no fallback color was invented.");
                r.Sort(); g.Sort(); b.Sort(); return new Color(r[r.Count / 2], g[g.Count / 2], b[b.Count / 2], 1);
            }
            finally { RenderTexture.active = previous; GL.sRGBWrite = previousSrgb; RenderTexture.ReleaseTemporary(target); Object.DestroyImmediate(readback); }
        }

        private static void ConfigureTexture(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter; Require(importer != null, "Stage4 diffuse importer missing.");
            var defaults = importer.GetDefaultPlatformTextureSettings();
            var standalone = importer.GetPlatformTextureSettings("Standalone");
            if (importer.textureType == TextureImporterType.Default && importer.textureShape == TextureImporterShape.Texture2D &&
                importer.maxTextureSize == 2048 && !importer.isReadable && importer.mipmapEnabled && importer.sRGBTexture &&
                importer.alphaSource == TextureImporterAlphaSource.None && importer.textureCompression == TextureImporterCompression.Compressed &&
                defaults.maxTextureSize == 2048 && defaults.textureCompression == TextureImporterCompression.Compressed &&
                defaults.format == TextureImporterFormat.Automatic && !standalone.overridden) return;
            importer.textureType = TextureImporterType.Default; importer.textureShape = TextureImporterShape.Texture2D;
            importer.maxTextureSize = 2048; importer.isReadable = false; importer.mipmapEnabled = true; importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.None; importer.textureCompression = TextureImporterCompression.Compressed;
            defaults.maxTextureSize = 2048; defaults.textureCompression = TextureImporterCompression.Compressed; defaults.format = TextureImporterFormat.Automatic;
            importer.SetPlatformTextureSettings(defaults);
            standalone.overridden = false; standalone.maxTextureSize = 2048;
            standalone.textureCompression = TextureImporterCompression.Compressed; standalone.format = TextureImporterFormat.Automatic;
            importer.SetPlatformTextureSettings(standalone); importer.SaveAndReimport();
        }

        private static Material SaveMaterial(string name, Texture2D texture, Color color)
        {
            Require(texture != null || name == "MAT_Mullet_FleshCap", "Missing Stage4 Texture2D diffuse for material: " + name);
            string path = Root + "/Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(material, path); }
            material.name = name; material.mainTexture = texture; material.color = color; material.enableInstancing = true;
            material.SetFloat("_Metallic", 0); material.SetFloat("_Glossiness", .26f);
            material.SetFloat("_Mode", 0); material.SetInt("_SrcBlend", (int)BlendMode.One); material.SetInt("_DstBlend", (int)BlendMode.Zero); material.SetInt("_ZWrite", 1);
            material.DisableKeyword("_ALPHATEST_ON"); material.DisableKeyword("_ALPHABLEND_ON"); material.DisableKeyword("_ALPHAPREMULTIPLY_ON"); material.renderQueue = -1;
            EditorUtility.SetDirty(material); AssetDatabase.SaveAssetIfDirty(material); return material;
        }

        private static Mesh MakeMesh(List<Vector3> vertices, List<Vector3> normals, List<Vector2> uv, int[][] triangles)
        {
            Require(vertices.All(v => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z)), "Non-finite Stage4 mesh vertex.");
            var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(0, uv); mesh.subMeshCount = triangles.Length;
            for (int i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i, false);
            mesh.RecalculateBounds(); mesh.RecalculateTangents(); return mesh;
        }
        private static Mesh SaveMesh(Mesh mesh, string path)
        {
            mesh.name = Path.GetFileNameWithoutExtension(path); var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (saved == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            EditorUtility.CopySerialized(mesh, saved); Object.DestroyImmediate(mesh); EditorUtility.SetDirty(saved); AssetDatabase.SaveAssetIfDirty(saved); return saved;
        }
        private static FlounderAssemblyPart Part(Transform parent, string name, Mesh mesh, Material material, Transform storage)
        { var go = Visual(parent, name, mesh, new[] { material }); var part = go.AddComponent<FlounderAssemblyPart>(); part.stableId = "Mullet_" + name; part.storageAnchor = storage; go.SetActive(false); return part; }
        private static GameObject Visual(Transform parent, string name, Mesh mesh, Material[] materials)
        { var node = Child(parent, name); node.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh; node.gameObject.AddComponent<MeshRenderer>().sharedMaterials = materials; return node.gameObject; }
        private static Transform Child(Transform parent, string name)
        { var go = new GameObject(name); go.transform.SetParent(parent, false); return go.transform; }
        private static Bounds BoundsOf(GameObject root)
        { var renderers = root.GetComponentsInChildren<Renderer>(true); Require(renderers.Length > 0, "Missing Stage4 display geometry."); var b = renderers[0].bounds; foreach (var r in renderers.Skip(1)) b.Encapsulate(r.bounds); return b; }
        private static IEnumerable<T> All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true));
        private static string MeshPath(string role) => Root + "/Meshes/MS_Mullet_" + role + ".asset";
        private static string TexturePath(int i) => SourceRoot + "/" + Roles[i] + "/" + TextureNames[i];
        private static float F(string value) => float.Parse(value, CultureInfo.InvariantCulture);
        private static string Hash(string path) { using var h = SHA256.Create(); using var stream = File.OpenRead(path); return BitConverter.ToString(h.ComputeHash(stream)).Replace("-", "").ToLowerInvariant(); }
        private static void Ensure(string path) { if (AssetDatabase.IsValidFolder(path)) return; Ensure(path.Substring(0, path.LastIndexOf('/'))); AssetDatabase.CreateFolder(path.Substring(0, path.LastIndexOf('/')), path.Substring(path.LastIndexOf('/') + 1)); }
        private static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
        private static void WriteIfDifferent(string path, string text) { if (!File.Exists(path) || File.ReadAllText(path) != text) { AssetDatabase.ReleaseCachedFileHandles(); File.WriteAllText(path, text, new System.Text.UTF8Encoding(false)); } }
        private static void NormalizeOwnedText()
        {
            var paths = Directory.GetFiles(Root, "*", SearchOption.AllDirectories).Concat(new[] { ScenePath, ScenePath + ".meta", "Assets/_SashimiBoy/Data/Generated/Stage_04_Mullet.asset" });
            foreach (string path in paths)
            {
                if (!new[] { ".asset", ".mat", ".meta", ".prefab", ".unity", ".json" }.Contains(Path.GetExtension(path))) continue;
                if (Path.GetExtension(path) == ".asset") { using var stream = File.OpenRead(path); if (stream.ReadByte() != '%') continue; }
                WriteIfDifferent(path, string.Join("\n", File.ReadAllLines(path).Select(line => line.TrimEnd(' ', '\t'))) + "\n");
            }
        }
    }
}
