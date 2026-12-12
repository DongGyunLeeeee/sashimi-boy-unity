using UnityEngine;

namespace SashimiBoy
{
    public static class Stage04WorldEncounters
    {
        public static void Bind(DayWorldSceneDirector director, SaveData save)
        {
            if (director == null || director.gameObject.scene.name != SashimiBoyConstants.Scenes.FishShopDialogue ||
                !DayWorldRules.Active(save) || save.dayWorld.day != 4) return;
            string npcId = DayWorldRules.RequiredNpc(save);
            if (npcId != "seongho" && npcId != "minjae") return;
            string name = "Day4_" + npcId;
            if (director.transform.Find(name) != null) return;
            var data = Resources.Load<Stage04WorldAssets>("Stage04WorldAssets");
            var prefab = data != null ? (npcId == "seongho" ? data.seonghoPrefab : data.minjaePrefab) : null;
            var runner = director.transform.Find("DayWorldDialogue")?.GetComponent<DialogueRunner>();
            var anchor = director.FindSpawn(npcId == "seongho" ? "Entry" : "StageReturn");
            if (prefab == null || runner == null || anchor == null)
            {
                Debug.LogError("Day4 restaurant encounter reference is missing: " + npcId);
                return;
            }
            var actor = Object.Instantiate(prefab, director.transform);
            actor.name = name;
            // Keep the entry and kitchen return aisle clear. The supplied actor's
            // collider, face focus and dialogue lifecycle are reused without scene edits.
            Vector3 position = anchor.position + (npcId == "seongho" ? new Vector3(-.95f, 0f, 1.35f) : new Vector3(.95f, 0f, -1.40f));
            position.y = .05f;
            Vector3 towardPlayer = anchor.position - position; towardPlayer.y = 0f;
            actor.transform.SetPositionAndRotation(position, Quaternion.LookRotation(towardPlayer));
            var npc = actor.GetComponent<DayWorldNpc>();
            npc.runner = runner;
            director.npcs = director.GetComponentsInChildren<DayWorldNpc>(true);
        }
    }
}
