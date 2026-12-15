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
    // Shared import and workstation bindings. Each species supplies its own immutable outputs.
    internal static class TwoFilletWorkstation
    {
        internal static Stage03FilletCutCache BuildCache(Mesh source, Material exterior, Material cap, string cachePath, string species, Func<string,string> meshPath)
        {
            var cache = AssetDatabase.LoadAssetAtPath<Stage03FilletCutCache>(cachePath);
            if (cache == null) { cache = ScriptableObject.CreateInstance<Stage03FilletCutCache>(); AssetDatabase.CreateAsset(cache, cachePath); }
            cache.name = species + "FilletCache"; cache.modelRole = species + "WholeFillet";
            cache.surfaceMaterial = exterior; cache.capMaterial = cap;
            int cuts = cache.CutCount;
            cache.remainingMeshes = new Mesh[cuts+1]; cache.remainingMeshes[0] = source; cache.cutPositions = new float[cuts];
            for (int i = 1; i <= cuts; i++)
            {
                float z = Mathf.Lerp(source.bounds.min.z, source.bounds.max.z, i / (float)cuts); cache.cutPositions[i - 1] = z;
                if (i < cuts) cache.remainingMeshes[i] = SaveMesh(Stage03FilletCutAuthoring.BuildClippedMesh(source, z),
                    meshPath("Fillet_Remaining_" + i.ToString("00")));
            }
            Require(cache.IsValid, "Fillet cache is incomplete.");
            EditorUtility.SetDirty(cache); AssetDatabase.SaveAssetIfDirty(cache); return cache;
        }

        internal static TChart Bind<TChart>(string scenePath, string chartPath, string assemblyPath, string cachePath,
            string stageName, string englishName, string fish, string intro) where TChart : Stage03Chart
        {
            if (!File.Exists(scenePath)) Require(AssetDatabase.CopyAsset(Stage03PlayableAuthoring.ScenePath, scenePath), "Could not clone the existing workstation.");
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            // Opening a single scene may unload unreferenced imported assets. Resolve
            // the complete saved dependency graphs after that ownership boundary.
            var chart = AssetDatabase.LoadAssetAtPath<TChart>(chartPath);
            var cache = AssetDatabase.LoadAssetAtPath<Stage03FilletCutCache>(cachePath);
            Require(chart != null, "Saved two-fillet chart could not be reloaded after opening the workstation.");
            chart.Validate();
            Require(cache != null && cache.IsValid, "Saved two-fillet cache could not be reloaded after opening the workstation.");
            var controller = All<Stage03GameController>(scene).Single();
            Object.DestroyImmediate(controller.assembly.gameObject);
            var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(assemblyPath), controller.transform);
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
                var trims = assembly.GetComponent<Stage05MackerelParts>();
                var discard = trims != null ? (i == 0 ? trims.tail : trims.guts).storageAnchor : assembly.skinStorageAnchors[i];
                discard.SetPositionAndRotation(new Vector3(-.65f, top + .008f, .22f + i * .12f), Quaternion.identity);
            }
            assembly.filletWorkAnchor.SetPositionAndRotation(new Vector3(0, top + .008f, -.12f), Quaternion.Euler(0, -90, 0));
            var plate = All<Transform>(scene).Single(t => t.name == "CompletedFishPlate"); var pb = BoundsOf(plate.gameObject);
            var sb = BoundsOf(assembly.sashimiSlicePrefab);
            float sx = Mathf.Max(.15f, pb.size.x * .70f), sz = Mathf.Max(.12f, pb.size.z * .65f);
            controller.sliceUniformScale = Mathf.Min(sx / 6f / sb.size.x, sz / 4f / sb.size.z) * .90f;
            controller.autoStart = true;
            var shared = controller.hudView.shared;
            shared.stageTitle = stageName; shared.fishLabel = englishName + " / " + fish;
            Require(shared.stageTitleText != null && shared.fishTypeText != null && controller.hudView.startText != null, "The cloned workstation header/start text references are incomplete.");
            shared.stageTitleText.text = shared.stageTitle; shared.fishTypeText.text = shared.fishLabel;
            controller.hudView.startText.text = intro;
            foreach (var text in All<UnityEngine.UI.Text>(scene))
                if (text.text.Contains("가자미") || text.text.Contains("FLOUNDER") || text.text.Contains("STAGE 03"))
                { text.text = text.text.Replace("가자미", fish).Replace("FLOUNDER", englishName).Replace("STAGE 03", stageName); EditorUtility.SetDirty(text); }
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            EditorUtility.SetDirty(controller); EditorUtility.SetDirty(controller.hudView.shared);
            Stage03PlayableAuthoring.Scan(scene);
            EditorSceneManager.MarkSceneDirty(scene); Require(EditorSceneManager.SaveScene(scene), "Could not save two-fillet scene.");
            return chart;
        }

        internal static void PositionStorage(Transform anchor, FlounderAssemblyPart part, Vector3 position, float scale)
        {
            Bounds b = part.GetComponentInChildren<MeshFilter>(true).sharedMesh.bounds;
            anchor.SetPositionAndRotation(position - new Vector3(b.center.x, b.min.y, b.center.z) * scale, Quaternion.identity);
        }

        internal static Mesh ReadObj(string path, Quaternion rotation)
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
                    Require(a.Length == 4, "Verified two-fillet OBJ must remain triangulated.");
                    for (int i = 1; i <= 3; i++)
                    {
                        if (!corners.TryGetValue(a[i], out int index))
                        {
                            var tuple = a[i].Split('/'); Require(tuple.Length == 3, "two-fillet OBJ corner must retain UV and normal.");
                            index = output.Count; corners.Add(a[i], index);
                            output.Add(positions[int.Parse(tuple[0], CultureInfo.InvariantCulture) - 1]);
                            tex.Add(uvs[int.Parse(tuple[1], CultureInfo.InvariantCulture) - 1]);
                            ns.Add(normals[int.Parse(tuple[2], CultureInfo.InvariantCulture) - 1].normalized);
                        }
                        indices.Add(index);
                    }
                }
            }
            Require(output.Count > 0 && indices.Count > 0, "Empty two-fillet geometry.");
            return MakeMesh(output, ns, tex, new[] { indices.ToArray() });
        }

        internal static Color SampleFlesh(Mesh mesh, Texture2D texture)
        {
            Require(texture != null, "two-fillet fillet diffuse did not import as a Texture2D.");
            Require(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null, "two-fillet flesh sampling requires graphics-enabled Editor mode.");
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

        internal static Mesh MakeMesh(List<Vector3> vertices, List<Vector3> normals, List<Vector2> uv, int[][] triangles)
        {
            Require(vertices.All(v => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z)), "Non-finite two-fillet mesh vertex.");
            var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(0, uv); mesh.subMeshCount = triangles.Length;
            for (int i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i, false);
            mesh.RecalculateBounds(); mesh.RecalculateTangents(); return mesh;
        }
        internal static Mesh SaveMesh(Mesh mesh, string path)
        {
            mesh.name = Path.GetFileNameWithoutExtension(path); var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (saved == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            EditorUtility.CopySerialized(mesh, saved); Object.DestroyImmediate(mesh); EditorUtility.SetDirty(saved); AssetDatabase.SaveAssetIfDirty(saved); return saved;
        }
        internal static GameObject Visual(Transform parent, string name, Mesh mesh, Material[] materials)
        { var node = Child(parent, name); node.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh; node.gameObject.AddComponent<MeshRenderer>().sharedMaterials = materials; return node.gameObject; }
        internal static Transform Child(Transform parent, string name)
        { var go = new GameObject(name); go.transform.SetParent(parent, false); return go.transform; }
        internal static Bounds BoundsOf(GameObject root)
        { var renderers = root.GetComponentsInChildren<Renderer>(true); Require(renderers.Length > 0, "Missing two-fillet display geometry."); var b = renderers[0].bounds; foreach (var r in renderers.Skip(1)) b.Encapsulate(r.bounds); return b; }
        internal static IEnumerable<T> All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true));
        internal static float F(string value) => float.Parse(value, CultureInfo.InvariantCulture);
        internal static string Hash(string path) { using var h = SHA256.Create(); using var stream = File.OpenRead(path); return BitConverter.ToString(h.ComputeHash(stream)).Replace("-", "").ToLowerInvariant(); }
        internal static void Ensure(string path) { if (AssetDatabase.IsValidFolder(path)) return; Ensure(path.Substring(0, path.LastIndexOf('/'))); AssetDatabase.CreateFolder(path.Substring(0, path.LastIndexOf('/')), path.Substring(path.LastIndexOf('/') + 1)); }
        internal static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
        internal static void WriteIfDifferent(string path, string text) { if (!File.Exists(path) || File.ReadAllText(path) != text) { AssetDatabase.ReleaseCachedFileHandles(); File.WriteAllText(path, text, new System.Text.UTF8Encoding(false)); } }
    }
}
