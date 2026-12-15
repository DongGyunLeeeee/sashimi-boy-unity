using UnityEngine;

namespace SashimiBoy
{
    public static class Stage04WorldEncounters
    {
        public static void Bind(DayWorldSceneDirector director, SaveData save)
        {
            if (director == null || !DayWorldRules.Active(save)) return;
            if (director.gameObject.scene.name == SashimiBoyConstants.Scenes.EquipmentShop && save.dayWorld.day is 6 or 7)
            {
                BindShopEmployee(director, save);
                return;
            }
            if (director.gameObject.scene.name != SashimiBoyConstants.Scenes.FishShopDialogue ||
                (save.dayWorld.day != 4 && save.dayWorld.day != 5 && save.dayWorld.day != 7)) return;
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

        // The owner still handles exchanges. Until Seojin has a dedicated model,
        // the existing counter target plays the employee's dialogue in first person.
        static void BindShopEmployee(DayWorldSceneDirector director, SaveData save)
        {
            bool due = DayWorldRules.RequiredNpc(save) == "seojin";
            var label = director.transform.Find("ShopPrompt")?.GetComponent<TextMesh>();
            if (label != null) label.text = due ? "서진 · E" : "";
            if (!due) return;
            var counter = director.transform.Find("ShopService");
            var runner = director.transform.Find("DayWorldDialogue")?.GetComponent<DialogueRunner>();
            if (counter == null || runner == null)
            {
                Debug.LogError("Seojin needs the shop counter and dialogue runner.");
                return;
            }
            var npc = counter.GetComponent<DayWorldNpc>();
            if (npc == null)
            {
                npc = counter.gameObject.AddComponent<DayWorldNpc>();
                npc.npcId = "seojin";
                npc.displayName = "서진";
                npc.runner = runner;
                director.npcs = director.GetComponentsInChildren<DayWorldNpc>(true);
            }
            npc.day = save.dayWorld.day;
        }
    }
}
