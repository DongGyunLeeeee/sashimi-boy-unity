using System.Linq;
using UnityEngine;

namespace SashimiBoy
{
    public static class Stage04HomeEquipment
    {
        private const string StationName = "HomeStation_MidiKeyboard";

        public static void Bind(DayWorldSceneDirector director, SaveData save)
        {
            if (director == null || director.gameObject.scene.name != DayWorldRules.Home) return;
            var existing = director.transform.Find(StationName);
            bool showMidi = DayWorldRules.Active(save) && save.dayWorld.day >= 4;
            if (existing != null) existing.gameObject.SetActive(showMidi);
            var template = director.equipmentStations?.FirstOrDefault(station => station != null && station.equipmentId == EquipmentId.Plugin);
            BindMonitoringStation(director, template, showMidi && save.dayWorld.day == 5);
            if (!showMidi || existing != null) return;
            var slot = director.transform.Find("HomeEquipmentSlots/Slot_04");
            if (template == null || slot == null) return;
            var data = Resources.Load<Stage04WorldAssets>("Stage04WorldAssets");
            if (data == null || data.midiKeyboardPrefab == null)
            {
                Debug.LogError("Day4 MIDI home reference is missing.");
                return;
            }

            // Reuse the existing desk, interaction collider and practice anchors.
            // No new materials, source models or serialized scene objects are authored.
            var station = Object.Instantiate(template, director.transform);
            station.name = StationName;
            station.transform.SetPositionAndRotation(slot.position, slot.rotation);
            station.equipmentId = EquipmentId.MidiKeyboard;
            station.equipmentVisual.SetActive(false);
            foreach (Transform child in station.equipmentVisual.transform)
                child.gameObject.SetActive(child.name == "Desk" || child.name.StartsWith("DeskLeg", System.StringComparison.Ordinal));
            var keyboard = Object.Instantiate(data.midiKeyboardPrefab, station.equipmentVisual.transform);
            keyboard.name = "MidiKeyboardController";
            keyboard.transform.localPosition = new Vector3(0f, .90f, -.10f);
            keyboard.transform.localRotation = Quaternion.identity;
            keyboard.transform.localScale = Vector3.one;
            var label = station.transform.Find("StationName")?.GetComponent<TextMesh>();
            if (label != null) label.text = "MIDI 키보드 · E";
            director.equipmentStations = director.GetComponentsInChildren<HomeEquipmentStation>(true);
            station.Refresh();
        }

        static void BindMonitoringStation(DayWorldSceneDirector director, HomeEquipmentStation template, bool visible)
        {
            const string name = "HomeStation_MonitoringHeadphones";
            var existing = director.transform.Find(name);
            if (existing != null) existing.gameObject.SetActive(visible);
            if (!visible || existing != null) return;
            var slot = director.transform.Find("HomeEquipmentSlots/Slot_05");
            if (template == null || slot == null)
            {
                Debug.LogError("Day5 monitoring station needs the home workstation and Slot_05.");
                return;
            }
            // No dedicated headset mesh in the supplied assets. Reuse the existing
            // monitoring display, practice camera and hand targets at the fifth slot.
            var station = Object.Instantiate(template, director.transform);
            station.name = name;
            station.transform.SetPositionAndRotation(slot.position, slot.rotation);
            station.equipmentId = EquipmentId.MonitoringHeadphones;
            var label = station.transform.Find("StationName")?.GetComponent<TextMesh>();
            if (label != null) label.text = ContentDefaults.FindEquipment(station.equipmentId).displayName + " · E";
            director.equipmentStations = director.GetComponentsInChildren<HomeEquipmentStation>(true);
            station.Refresh();
        }
    }
}
