using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static SashimiBoy.EditorTools.TwoFilletWorkstation;
using Object = UnityEngine.Object;

namespace SashimiBoy.EditorTools
{
    // Only the two new stage assets are written. Existing stations supply the
    // player, input, HUD, clock, cameras, serving plate and all 24 slot poses.
    public static class LateStageAuthoring
    {
        private const string Game = "Assets/_SashimiBoy/";
        private const string ManifestPath = "Docs/Development/STAGE06_07_FISH_ASSETS.json";
        [Serializable] private sealed class Manifest { public Model[] models; }
        [Serializable] private sealed class Model
        {
            public int stage;
            public string role, obj, sha256, textureRole, texture, textureSha256;
        }

        [MenuItem("Sashimi Boy/Stages 06 and 07/Build playable workstations")]
        public static void ApplyBatch()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Exit Play Mode first.");
            for (int i=0;i<SceneManager.sceneCount;i++)
                Require(!SceneManager.GetSceneAt(i).isDirty, "Save open scenes before authoring.");
            var protectedPaths = new[] {Stage01PlayableAuthoring.ScenePath, Stage02RockfishAuthoring.ScenePath,
                Stage03PlayableAuthoring.ScenePath, Stage04PlayableAuthoring.ScenePath, Stage05PlayableAuthoring.ScenePath,
                Stage03PlayableAuthoring.ChartPath, Stage04ChartAuthoring.ChartPath, Stage05ChartAuthoring.ChartPath};
            var before = protectedPaths.ToDictionary(p => p, Hash);
            var models = JsonUtility.FromJson<Manifest>(File.ReadAllText(ManifestPath)).models;
            Require(models.Length == 42, "Expected 41 authored pieces and the derived tail.");
            var scenes = EditorBuildSettings.scenes.ToList();
            foreach (int stage in new[] {6,7})
            {
                var station = new Builder(stage);
                station.Build(models.Where(m => m.stage == stage));
                var existing = scenes.SingleOrDefault(s => s.path == station.ScenePath);
                if (existing == null) scenes.Add(new EditorBuildSettingsScene(station.ScenePath, true));
                else existing.enabled = true;
            }
            EditorBuildSettings.scenes = scenes.ToArray();
            foreach (var pair in before) Require(Hash(pair.Key) == pair.Value, "Previous stage changed: " + pair.Key);
            Debug.Log("[Stage06/07] Generated two workstations, six cutting surfaces and 24 slots per plate.");
        }

        private sealed class Builder
        {
            private readonly int stage;
            private readonly string species, root, sceneLabel;
            private readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
            private readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
            private readonly Dictionary<string, Transform> models = new Dictionary<string, Transform>();
            private readonly List<LateStageAssembly.Step> steps = new List<LateStageAssembly.Step>();
            private readonly List<Stage03FilletSurface> portions = new List<Stage03FilletSurface>();
            private LateStageAssembly rig;
            private LateStageChart stageChart;
            public string ScenePath => Game + "Scenes/" + sceneLabel + ".unity";
            private string AssemblyPath => root + "/Prefabs/PF_" + sceneLabel + ".prefab";
            private string MeshPath(string role) => root + "/Meshes/MS_" + species + "_" + role + ".asset";

            public Builder(int stage)
            {
                this.stage = stage;
                species = stage == 6 ? "Yellowtail" : "RoughscaleSole";
                root = Game + "Art/Generated/Stage0" + stage + species;
                sceneLabel = "Stage0" + stage + "_" + species;
            }

            public void Build(IEnumerable<Model> inputs)
            {
                Ensure(root + "/Meshes"); Ensure(root + "/Materials"); Ensure(root + "/Prefabs");
                foreach (var entry in inputs)
                {
                    string input = root + "/Inputs/" + entry.obj;
                    string image = Game + "Art/Source/DayWorld/Fish/Stage0" + stage + "/" + entry.textureRole + "/" + entry.texture;
                    Require(Hash(input) == entry.sha256 && Hash(image) == entry.textureSha256,
                        "Source hash mismatch: " + input + " / " + image);
                    var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(image);
                    Require(texture != null, "Cannot load " + image);
                    meshes.Add(entry.role, SaveMesh(ReadObj(input, Quaternion.identity), MeshPath(entry.role)));
                    materials.Add(entry.role, MakeMaterial(entry.role, Color.white, texture));
                }
                if (stage == 7)
                {
                    string prior = Game + "Art/Generated/Stage06Yellowtail/";
                    meshes.Add("Guts1", AssetDatabase.LoadAssetAtPath<Mesh>(prior+"Meshes/MS_Yellowtail_Guts1.asset"));
                    materials.Add("Guts1", AssetDatabase.LoadAssetAtPath<Material>(prior+"Materials/MAT_Yellowtail_Guts1.mat"));
                }
                stageChart = LateStageChartAuthoring.Build(stage);
                MakePrefab();
                BindScene();
                Normalize();
            }

            private Material MakeMaterial(string role, Color colour, Texture2D image = null)
            {
                string path = root+"/Materials/MAT_"+species+"_"+role+".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!material) { material = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(material, path); }
                material.name = Path.GetFileNameWithoutExtension(path);
                material.mainTexture=image;
                material.color=colour;
                material.SetFloat("_Metallic", role=="Wire" ? .65f : 0);
                material.SetFloat("_Glossiness", role=="Wire" ? .8f : .26f);
                material.enableInstancing=true;
                EditorUtility.SetDirty(material); AssetDatabase.SaveAssetIfDirty(material);
                return material;
            }

            private void MakePrefab()
            {
                var parent = new GameObject("PF_"+sceneLabel);
                try
                {
                    rig=parent.AddComponent<LateStageAssembly>();
                    rig.stageNumber=stage;
                    rig.servings = new GameObject[stage==6 ? 5 : 2];
                    foreach (string role in meshes.Keys)
                    {
                        var item=Visual(parent.transform,role,meshes[role],new[]{materials[role]});
                        if (role.StartsWith("Slice",StringComparison.Ordinal))
                        {
                            string path=root+"/Prefabs/PF_"+species+"_"+role+".prefab";
                            item.transform.SetParent(null,false);
                            try { rig.servings[int.Parse(role.Substring(5))-1]=PrefabUtility.SaveAsPrefabAsset(item,path); }
                            finally { Object.DestroyImmediate(item); }
                        }
                        else
                        {
                            models.Add(role,item.transform);
                            item.SetActive(false);
                        }
                    }
                    if (stage==6) Yellowtail(); else RoughscaleSole();
                    rig.portions=portions.ToArray();
                    rig.steps=steps.ToArray();
                    var whole=models["Whole"];
                    whole.localPosition=Vector3.up * -meshes["Whole"].bounds.min.y;
                    whole.gameObject.SetActive(true);
                    Require(rig.servings.All(item=>item) && rig.steps.Length==LateStageChart.SectionCount &&
                        PrefabUtility.SaveAsPrefabAsset(parent,AssemblyPath)!=null,"Cannot save "+AssemblyPath);
                }
                finally { Object.DestroyImmediate(parent); }
            }

            // Start detached geometry at the actual cut, then move it to its
            // resting place or bring the next retained part back into reach.
            private LateStageAssembly.Step Add(string target, int motion, Vector3[] contacts,
                bool keep, params (string role,float x,float z)[] outputs)
            {
                var step = new LateStageAssembly.Step
                {
                    target=models[target], stroke=motion, keepTarget=keep, contacts=contacts,
                    outputs=outputs.Select(output=>models[output.role]).ToArray(),
                    origins=outputs.Select(output=>new Vector3(output.x,0,output.z)).ToArray(),
                    fragments=Array.Empty<Transform>()
                };
                steps.Add(step);
                return step;
            }

            private Vector3[] At(string role, params float[] planes) =>
                SurfaceAt(meshes[role],planes);

            private Vector3[] Along(string role, float from, float to, int count=15) =>
                At(role,Enumerable.Range(0,count).Select(i=>Mathf.Lerp(from,to,i/(count-1f))).ToArray());

            private void Yellowtail()
            {
                rig.wire = Line(rig.transform, "Wire", MakeMaterial("Wire",new Color(.5f,.85f,.93f)), .004f, 14, true);
                rig.incisions=Array.Empty<LineRenderer>();
                models.Add("Cheek2",Visual(rig.transform,"Cheek2",meshes["Cheek"],new[]{materials["Cheek"]}).transform);
                models["Cheek2"].gameObject.SetActive(false);
                Add("Whole",3,At("Whole",.24f),true);
                Add("Whole",1,Along("Whole",.13f,-.09f),true,("Guts1",0,.08f),("Guts2",0,.01f));
                Add("Whole",0,At("Whole",.18f),false,("Head",0,.265f),("Headless",0,-.085f));
                Add("Head",0,At("Head",-.018f),false,("Jawless",0,0),("Jaw",-.03f,.01f));
                Add("Jawless",2,Along("Jawless",-.045f,.045f),false,("BareHead",0,0),("Cheek",.035f,0),("Cheek2",-.035f,0));
                Add("Headless",0,At("Headless",-.145f),false,("Tailless",0,.06f),("Tail",0,-.205f));
                Add("Jaw",1,Along("Jaw",-.04f,.04f),false,("JawMeat",0,0));
                Add("Tailless",1,Along("Tailless",-.145f,.145f),true,("Spine",0,0),("Ribs",0,.06f));
                Add("Tailless",1,Along("Tailless",.165f,-.165f),false,("Skin",0,0),("Fillet",0,0));
                Add("Fillet",1,Along("Fillet",-.165f,.165f),false,
                    ("Belly",-.045f,0),("Upper",.05f,0),("Lower",-.02f,0),("Center",.01f,0));
                foreach(string role in new[]{"Belly","Upper","Lower","Center"}) Portion(role,6);
            }

            private void RoughscaleSole()
            {
                Add("Whole",1,Along("Whole",.11f,-.02f),true,("Guts1",0,.06f));
                Add("Whole",0,At("Whole",.19f),false,("Head",0,.27f),("Headless",0,-.08f));
                Add("Headless",0,At("Headless",-.16f),false,("Tailless",0,.055f),("Tail",.0199302f,-.215f));
                Add("Tailless",1,Along("Tailless",-.16f,.16f),false,("Skinless",0,0),("BellySkin",.03f,0),("BackSkin",-.03f,0));
                Add("Skinless",1,Along("Skinless",.16f,-.16f),false,("Finless",0,0),("RightFin",.14f,0),("LeftFin",-.14f,0));
                var face = meshes["Finless"];
                float[] z = {-.066f,.066f};
                var front = At("Finless",z);
                var back = SurfaceAt(face,z,true);
                Add("Finless",0,front,true);
                Add("Finless",3,At("Finless",0),true);
                Add("Finless",0,back,false,("Spine",0,0),("HeadFillet",0,.035f),("TailFillet",0,-.035f));
                var incision = MakeMaterial("Incision",new Color(.32f,.09f,.065f));
                rig.incisions=front.Concat(back).Select((p,i)=>
                {
                    var line=Line(models["Finless"],"Incision_"+i,incision,.0035f,3,false);
                    p.y+=i<2 ? .002f : -.002f;
                    line.SetPositions(new[]{p-Vector3.right*.035f,p,p+Vector3.right*.035f});
                    return line;
                }).ToArray();
                Add("HeadFillet",1,Along("HeadFillet",.13f,-.09f),true,("Ribs",0,.04f));
                Portion("HeadFillet",12); Portion("TailFillet",12);
                foreach(string role in new[]{"Spine","RightFin","LeftFin"})
                {
                    int quota = stageChart.phases[steps.Count].requiredHits;
                    var span = meshes[role].bounds;
                    var planes = Enumerable.Range(0,quota).Select(i =>
                        Mathf.Lerp(span.min.z,span.max.z,(i+.5f)/quota)).ToArray();
                    var step = Add(role,0,At(role,planes),false);
                    step.fragments = ChopSegments(role,quota);
                }
            }

            private static LineRenderer Line(Transform parent,string name,Material mat,float width,int count,bool world)
            {
                var line=Child(parent,name).gameObject.AddComponent<LineRenderer>();
                line.sharedMaterial=mat; line.useWorldSpace=world; line.positionCount=count;
                line.widthMultiplier=width; line.numCapVertices=3;
                line.enabled=false;
                return line;
            }


            private static Vector3[] SurfaceAt(Mesh mesh, float[] planes, bool back = false)
            {
                var vertices = mesh.vertices;
                var indices = mesh.triangles;
                var contacts = new Vector3[planes.Length];
                for (int k = 0; k < planes.Length; k++)
                {
                    float z = planes[k];
                    Vector3 extreme = new Vector3(0, back ? float.PositiveInfinity : float.NegativeInfinity, z);
                    for (int i = 0; i < indices.Length; i += 3)
                    for (int e = 0; e < 3; e++)
                    {
                        var a = vertices[indices[i + e]];
                        var b = vertices[indices[i + (e + 1) % 3]];
                        if ((a.z > z) == (b.z > z)) continue;
                        var p = Vector3.Lerp(a, b, (z - a.z) / (b.z - a.z));
                        if (back ? p.y < extreme.y : p.y > extreme.y) extreme = p;
                    }
                    Require(float.IsFinite(extreme.y), $"Plane {z} outside {mesh.name}.");
                    contacts[k] = extreme;
                }
                return contacts;
            }

            private void Portion(string role, int count)
            {
                var source = meshes[role];
                var exterior = materials[role];
                var cap = MakeMaterial(role+"Flesh", SampleFlesh(source, (Texture2D)exterior.mainTexture));
                var cache = BuildCache(source, exterior, cap, root+"/"+role+"Cuts.asset",
                    species+"_"+role, suffix => MeshPath(role+"_"+suffix));
                Require(cache.CutCount == count, role+" portion size differs from the chart.");
                var surface = models[role].gameObject.AddComponent<Stage03FilletSurface>();
                surface.meshFilter = surface.GetComponent<MeshFilter>();
                surface.meshRenderer = surface.GetComponent<MeshRenderer>();
                surface.Bind(cache);
                portions.Add(surface);
                var planes = (float[])cache.cutPositions.Clone();
                // The final piece is lifted from within the last remaining span.
                planes[count-1] = (planes[count-1] + planes[count-2]) * .5f;
                Add(role, 6, At(role, planes), false);
            }

            private Transform[] ChopSegments(string role, int count)
            {
                var source = meshes[role];
                var v = source.vertices;
                var n = source.normals;
                var uv = source.uv;
                var indices = source.triangles;
                var bounds = source.bounds;
                var groups = Enumerable.Range(0, count).Select(_ => new List<int>()).ToArray();
                for (int i = 0; i < indices.Length; i += 3)
                {
                    float z = (v[indices[i]].z + v[indices[i+1]].z + v[indices[i+2]].z) / 3;
                    int bin = Mathf.Min(count-1, (int)(Mathf.InverseLerp(bounds.min.z, bounds.max.z, z) * count));
                    for (int k=0; k<3; k++) groups[bin].Add(indices[i+k]);
                }
                var parts = new Transform[count];
                for (int i=0; i<count; i++)
                {
                    var corners = groups[i].Distinct().ToArray();
                    Require(corners.Length > 0, "Empty mince segment of "+role);
                    var map = new Dictionary<int,int>();
                    for (int j=0; j<corners.Length; j++) map.Add(corners[j],j);
                    var chip = MakeMesh(corners.Select(k=>v[k]).ToList(), corners.Select(k=>n[k]).ToList(),
                        corners.Select(k=>uv[k]).ToList(), new[] { groups[i].Select(k=>map[k]).ToArray() });
                    string label = role+"_Chip_"+i;
                    var part = Visual(models[role], label, SaveMesh(chip,MeshPath(label)), new[] {materials[role]});
                    part.SetActive(false);
                    parts[i] = part.transform;
                }
                return parts;
            }

            private void BindScene()
            {
                if (!File.Exists(ScenePath))
                    Require(AssetDatabase.CopyAsset(Stage03PlayableAuthoring.ScenePath,ScenePath),"Cannot copy workstation.");
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var controller = All<Stage03GameController>(scene).Single();
                var existing = controller.GetComponentInChildren<LateStageAssembly>(true);
                if (existing) Object.DestroyImmediate(existing.gameObject);
                if (controller.assembly) Object.DestroyImmediate(controller.assembly.gameObject);
                controller.assembly = null;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssemblyPath);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab,controller.transform);
                var assembly = instance.GetComponent<LateStageAssembly>();
                var chart = AssetDatabase.LoadAssetAtPath<LateStageChart>(LateStageChartAuthoring.ChartPath(stage));
                chart.Validate();
                controller.chart = chart;
                controller.clock.audioSource.clip = chart.music;
                controller.clock.playOnStart = false;
                controller.autoStart = true;
                controller.fillets = assembly.portions;

                var board = All<Transform>(scene).Single(t => t.name == "Stage01_BoardRoot");
                float top = board.GetComponentsInChildren<Renderer>(true).Max(r => r.bounds.max.y);
                controller.boardTop = top;
                var whole = assembly.steps[0].target.GetComponent<MeshFilter>().sharedMesh.bounds;
                instance.transform.SetPositionAndRotation(new Vector3(0,top+.008f,-.12f),Quaternion.Euler(0,90,0));
                instance.transform.localScale = Vector3.one * Mathf.Min(.67f / whole.size.z, .42f / whole.size.x);
                PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);

                var plate = All<Transform>(scene).Single(t => t.name == "CompletedFishPlate");
                var pb = BoundsOf(plate.gameObject);
                var sizes = assembly.servings.Select(slice=>BoundsOf(slice).size).ToArray();
                float sx = Mathf.Max(.15f, pb.size.x * .70f), sz = Mathf.Max(.12f, pb.size.z * .65f);
                controller.sliceUniformScale = Mathf.Min(sx / 6f / sizes.Max(s=>s.x), sz / 4f / sizes.Max(s=>s.z)) * .90f;
                string fish = stage == 6 ? "방어" : "줄가자미";
                string english = stage == 6 ? "YELLOWTAIL" : "ROUGHSCALE SOLE";
                string title = "STAGE 0"+stage;
                foreach (var label in All<UnityEngine.UI.Text>(scene))
                {
                    string value = label.text.Replace("줄가자미","가자미").Replace("가자미",fish)
                        .Replace("FLOUNDER",english).Replace("STAGE 03",title);
                    if (value == label.text) continue;
                    label.text = value;
                    EditorUtility.SetDirty(label);
                }
                var hud = controller.hudView;
                hud.shared.stageTitleText.text = hud.shared.stageTitle = title;
                hud.shared.fishTypeText.text = hud.shared.fishLabel = english + " / " + fish;
                hud.startText.text = fish+" 손질\n\nSpace · 박자에 맞춰 손질\n" + (stage == 6
                    ? "와이어 · 내장 · 머리 · 턱 · 꼬리 · 뼈 · 껍질\n각 구간 70% · 네 부위 · 회 24점"
                    : "내장 · 머리 · 꼬리 · 껍질 · 지느러미 · 양면 칼집\n각 구간 70% · 회 24점 · 뼈와 지느러미 다지기");
                EditorUtility.SetDirty(controller);
                EditorUtility.SetDirty(hud.shared);
                Stage03PlayableAuthoring.Scan(scene);
                EditorSceneManager.MarkSceneDirty(scene);
                Require(EditorSceneManager.SaveScene(scene),"Cannot save "+ScenePath);
            }

            private void Normalize()
            {
                string chart = LateStageChartAuthoring.ChartPath(stage);
                var paths = Directory.GetFiles(root,"*",SearchOption.AllDirectories).Concat(new[] {
                    ScenePath, ScenePath+".meta", chart, chart+".meta",
                    Game+"Data/Generated/Stage_0"+stage+"_"+species+".asset" });
                foreach (string path in paths)
                {
                    if (!new[] {".asset",".mat",".meta",".prefab",".unity"}.Contains(Path.GetExtension(path))) continue;
                    if (Path.GetExtension(path)==".asset") { using var stream=File.OpenRead(path); if(stream.ReadByte()!='%') continue; }
                    WriteIfDifferent(path,string.Join("\n",File.ReadAllLines(path).Select(line=>line.TrimEnd(' ','\t')))+"\n");
                }
            }
        }
    }
}
