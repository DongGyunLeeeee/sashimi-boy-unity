using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SashimiBoy.EditorTools
{
    // Reuse the supplied Day3 visuals and interaction rig in two restaurant-only
    // prefabs. The scene's dialogue runner is attached when the encounter is due.
    public static class Stage05WorldAuthoring
    {
        public static void BuildAssets()
        {
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject("Day5Actors");
                SceneManager.MoveGameObjectToScene(root, preview);
                BuildActor(root.transform, "Jaehoon", "jaehoon", "재훈");
                BuildActor(root.transform, "Junseok", "junseok", "준석");
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        static void BuildActor(Transform parent, string model, string id, string display)
        {
            string name = "Day5_" + id;
            var actor = Stage03DayWorldAuthoring.Npc(parent, name, model, id, display, Vector3.zero, 0f, null, 5);
            PrefabUtility.SaveAsPrefabAsset(actor.gameObject, "Assets/_SashimiBoy/Art/Resources/" + name + ".prefab", out bool saved);
            if (!saved) throw new InvalidOperationException("Could not save restaurant actor " + name);
        }
    }
}
