using UnityEngine;

namespace SashimiBoy
{
    public static class Stage04WorldEncounters
    {
        public static void Bind(DayWorldSceneDirector director, SaveData save)
        {
            if (director == null || director.gameObject.scene.name != SashimiBoyConstants.Scenes.FishShopDialogue ||
                !DayWorldRules.Active(save) || (save.dayWorld.day != 4 && save.dayWorld.day != 5)) return;
            string npcId = DayWorldRules.RequiredNpc(save);
            if (!DayWorldRules.NpcSceneAvailable(save, npcId, director.gameObject.scene.name)) return;
            string name = "Day" + save.dayWorld.day + "_" + npcId;
            if (director.transform.Find(name) != null) return;
            GameObject prefab;
            if (save.dayWorld.day == 5) prefab = Resources.Load<GameObject>(name);
            else
            {
                var data = Resources.Load<Stage04WorldAssets>("Stage04WorldAssets");
                prefab = data != null ? (npcId == "seongho" ? data.seonghoPrefab : data.minjaePrefab) : null;
            }
            bool beforeWork = save.dayWorld.beat == DayWorldBeat.Work;
            var runner = director.transform.Find("DayWorldDialogue")?.GetComponent<DialogueRunner>();
            var anchor = director.FindSpawn(beforeWork ? "Entry" : "StageReturn");
            if (prefab == null || runner == null || anchor == null)
            {
                Debug.LogError("Restaurant encounter reference is missing: " + name);
                return;
            }
            var actor = Object.Instantiate(prefab, director.transform);
            actor.name = name;
            // Keep the entry and kitchen return aisle clear. The supplied actor's
            // collider, face focus and dialogue lifecycle are reused without scene edits.
            Vector3 position = anchor.position + (beforeWork ? new Vector3(-.95f, 0f, 1.35f) : new Vector3(.95f, 0f, -1.40f));
            position.y = .05f;
            Vector3 towardPlayer = anchor.position - position; towardPlayer.y = 0f;
            actor.transform.SetPositionAndRotation(position, Quaternion.LookRotation(towardPlayer));
            var npc = actor.GetComponent<DayWorldNpc>();
            npc.runner = runner;
            director.npcs = director.GetComponentsInChildren<DayWorldNpc>(true);
        }
    }
}
