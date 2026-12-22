using UnityEngine;

namespace SashimiBoy
{
    public static class Stage04WorldEncounters
    {
        public static void Bind(DayWorldSceneDirector director, SaveData save)
        {
            if (director == null || !DayWorldRules.Active(save)) return;
            if (director.gameObject.scene.name == SashimiBoyConstants.Scenes.EquipmentShop && save.dayWorld.day is 6 or 7 or 8)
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

        // Keep the existing first-person counter interaction. The two actors
        // share a floor anchor, but only the owner can handle exchanges.
        static void BindShopEmployee(DayWorldSceneDirector director, SaveData save)
        {
            const string model = "Day8_seojin";
            bool due = DayWorldRules.NpcAvailable(save, save.dayWorld.day, "seojin");
            var visual = director.transform.Find(model);
            if (visual != null) visual.gameObject.SetActive(due);
            var label = director.transform.Find("ShopPrompt")?.GetComponent<TextMesh>();
            if (label != null) label.text = due ? "서진 · E" : "";
            if (!due) return;
            var counter = director.transform.Find("ShopService");
            var runner = director.transform.Find("DayWorldDialogue")?.GetComponent<DialogueRunner>();
            var owner = director.transform.Find("VenueAssets/Owner_EquipmentShopOwner");
            if (counter == null || runner == null || owner == null)
            {
                Debug.LogError("Seojin needs the existing counter, owner anchor and dialogue runner.");
                return;
            }
            if (visual == null)
            {
                var prefab = Resources.Load<GameObject>(model);
                if (prefab == null)
                {
                    Debug.LogError("Missing shop employee prefab: " + model);
                    return;
                }
                // ShopService is a scaled interaction volume. Parenting the mesh
                // to the scene director preserves the supplied model proportions.
                var actor = Object.Instantiate(prefab, owner.position, owner.rotation, director.transform);
                actor.name = model;
            }
            var npc = counter.GetComponent<DayWorldNpc>();
            if (npc == null)
            {
                // Extend only the top of the counter hit box to include the
                // employee's face. The original aisle and lower edge stay fixed.
                var box = counter.GetComponent<BoxCollider>();
                if (box != null)
                {
                    box.size += Vector3.up * .5f;
                    box.center += Vector3.up * .25f;
                }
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
