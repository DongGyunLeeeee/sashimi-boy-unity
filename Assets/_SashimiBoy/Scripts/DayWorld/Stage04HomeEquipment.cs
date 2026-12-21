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
            int day = showMidi ? save.dayWorld.day : 0;
            BindDisplayStation(director, template, EquipmentId.MonitoringHeadphones, 5, day);
            BindDisplayStation(director, template, EquipmentId.AudioInterface, 6, day);
            BindDisplayStation(director, template, EquipmentId.XlrCable, 7, day);
            BindDisplayStation(director, template, EquipmentId.MicStand, 8, day);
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

        static void BindDisplayStation(DayWorldSceneDirector director, HomeEquipmentStation template,
            EquipmentId equipment, int slotNumber, int day)
        {
            bool visible = day >= slotNumber;
            string name = "HomeStation_" + equipment;
            var existing = director.transform.Find(name);
            if (existing != null) existing.gameObject.SetActive(visible);
            if (!visible || existing != null) return;
            var slot = director.transform.Find($"HomeEquipmentSlots/Slot_{slotNumber:00}");
            if (template == null || slot == null)
            {
                Debug.LogError($"{equipment} needs the home workstation and Slot_{slotNumber:00}.");
                return;
            }
            // Reuse the display, practice camera and hand targets where no
            // dedicated equipment mesh is supplied. Keep earlier stations usable.
            var station = Object.Instantiate(template, director.transform);
            station.name = name;
            station.transform.SetPositionAndRotation(slot.position, slot.rotation);
            station.equipmentId = equipment;
            var label = station.transform.Find("StationName")?.GetComponent<TextMesh>();
            if (label != null) label.text = ContentDefaults.FindEquipment(station.equipmentId).displayName + " · E";
            director.equipmentStations = director.GetComponentsInChildren<HomeEquipmentStation>(true);
            station.Refresh();
        }
    }
}
