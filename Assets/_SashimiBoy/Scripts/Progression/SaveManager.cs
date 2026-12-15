using System;
using System.IO;
using UnityEngine;

namespace SashimiBoy
{
    [DefaultExecutionOrder(-9900)]
    public sealed class SaveManager : MonoBehaviour
    {
        public static SaveManager Instance { get; private set; }

        public event Action<SaveData> OnSaveLoaded;
        public event Action<SaveData> OnSaveChanged;

        [SerializeField] private bool loadOnAwake = true;
        [SerializeField] private bool autoSaveOnChange = true;
        [SerializeField] private SaveData current;
        private string validationSavePath;

        public SaveData Current => current;
        public static bool IsStage01ValidationSession => (Application.isEditor || Debug.isDebugBuild) &&
            Array.IndexOf(Environment.GetCommandLineArgs(), "-stage1Validation") >= 0;
        public string SavePath => string.IsNullOrEmpty(validationSavePath)
            ? Path.Combine(Application.persistentDataPath, SashimiBoyConstants.SaveKeys.SaveFileName) : validationSavePath;
        private bool IsVolatileValidation => IsStage01ValidationSession && string.IsNullOrEmpty(validationSavePath);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;

            string[] arguments = Environment.GetCommandLineArgs();
            if ((Application.isEditor || Debug.isDebugBuild) && Array.IndexOf(arguments, "-dayWorldValidation") >= 0)
            {
                string profile = "review";
                int index = Array.IndexOf(arguments, "-dayWorldProfile");
                if (index >= 0 && index + 1 < arguments.Length) profile = arguments[index + 1];
                ConfigureValidationProfile(profile);
            }

            if (IsVolatileValidation)
            {
                loadOnAwake = autoSaveOnChange = false;
                current = SaveData.CreateNew();
            }

            if (loadOnAwake)
            {
                LoadOrCreate();
            }
        }

        public void LoadOrCreate()
        {
            if (IsVolatileValidation)
            {
                current = current ?? SaveData.CreateNew();
                OnSaveLoaded?.Invoke(current);
                return;
            }
            if (File.Exists(SavePath))
            {
                try
                {
                    string json = File.ReadAllText(SavePath);
                    current = JsonUtility.FromJson<SaveData>(json);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"Save load failed. New save will be created. {ex.Message}");
                    current = SaveData.CreateNew();
                }
            }
            else
            {
                current = SaveData.CreateNew();
            }

            if (current == null)
            {
                current = SaveData.CreateNew();
            }

            current.dayWorld ??= new DayWorldProgress();
            current.dayWorld.Normalize();
            // Legacy saves at the former Day2 endpoint already finished the day.
            // Restore access to Day3 without replaying clear rewards or purchases.
            if (DayWorldRules.Active(current) && current.dayWorld.day == 3 && current.dayWorld.nightsSlept >= 2)
            {
                current.UnlockStage(SashimiBoyConstants.StageIds.Sole);
                if (current.currentStageId == SashimiBoyConstants.StageIds.Salmon || current.currentStageId == SashimiBoyConstants.StageIds.Rockfish)
                    current.currentStageId = SashimiBoyConstants.StageIds.Sole;
            }

            // A completed Day3 save may predate the playable Day4 route. Unlock
            // access once without issuing plates, clear counts, or equipment again.
            if (DayWorldRules.Active(current) && current.dayWorld.day == 4 && current.dayWorld.nightsSlept >= 3)
            {
                current.UnlockStage(SashimiBoyConstants.StageIds.Mullet);
                if (current.currentStageId == SashimiBoyConstants.StageIds.Salmon || current.currentStageId == SashimiBoyConstants.StageIds.Rockfish ||
                    current.currentStageId == SashimiBoyConstants.StageIds.Sole)
                    current.currentStageId = SashimiBoyConstants.StageIds.Mullet;
            }

            // A former Day4 endpoint can predate the Mackerel unlock. Keep any
            // later target already recorded by the Day5 clear.
            if (DayWorldRules.Active(current) && current.dayWorld.day == 5 && current.dayWorld.nightsSlept >= 4)
            {
                current.UnlockStage(SashimiBoyConstants.StageIds.Mackerel);
                if (!current.IsStageCleared(SashimiBoyConstants.StageIds.Mackerel))
                    current.currentStageId = SashimiBoyConstants.StageIds.Mackerel;
            }

            // Continue from the former Day5 endpoint without replaying a clear.
            // A post-work save already targets the following stage.
            if (DayWorldRules.Active(current) && current.dayWorld.day is 6 or 7 &&
                current.dayWorld.nightsSlept >= current.dayWorld.day - 1)
            {
                string stageId = DayWorldRules.StageId(current);
                current.UnlockStage(stageId);
                if (!current.IsStageCleared(stageId)) current.currentStageId = stageId;
            }

            OnSaveLoaded?.Invoke(current);
        }

        public void Save()
        {
            if (IsVolatileValidation) return;
            if (current == null)
            {
                current = SaveData.CreateNew();
            }

            string directory = Path.GetDirectoryName(SavePath);
            if (!Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string json = JsonUtility.ToJson(current, true);
            File.WriteAllText(SavePath, json);
        }

        public void ResetSave()
        {
            current = SaveData.CreateNew();
            if (!IsVolatileValidation && File.Exists(SavePath))
            {
                File.Delete(SavePath);
            }

            RaiseChanged();
        }

        public void RaiseChanged()
        {
            OnSaveChanged?.Invoke(current);
            if (autoSaveOnChange)
            {
                Save();
            }
        }

        public void ApplyStageClear(StageClearPayload payload)
        {
            if (current == null)
            {
                LoadOrCreate();
            }

            if (payload == null || !DayWorldRules.CanRecordClear(current, payload.stageId)) return;
            StageRuntimeData stage = ContentDefaults.FindStage(payload.stageId);
            current.MarkStageCleared(payload.stageId);

            if (stage != null)
            {
                int plates = DayWorldRules.Active(current) && current.dayWorld.day >= 5
                    ? stage.rewardPlates : Mathf.Max(stage.rewardPlates, payload.rewardPlates);
                current.AddPlates(stage.fishType, plates);
                if (!string.IsNullOrWhiteSpace(stage.nextStageId))
                {
                    current.UnlockStage(stage.nextStageId);
                }
            }
            else
            {
                current.AddPlates(payload.fishType, payload.rewardPlates);
                if (!string.IsNullOrWhiteSpace(payload.nextStageId))
                {
                    current.UnlockStage(payload.nextStageId);
                }
            }

            if (payload.allNasty)
            {
                current.allNastyClearCount += 1;
            }

            current.currentStageId = string.IsNullOrWhiteSpace(payload.nextStageId) ? payload.stageId : payload.nextStageId;
            DayWorldRules.RecordClear(current, payload.stageId);
            RaiseChanged();
        }

        public static bool CanPurchaseReward(
            SaveData save,
            StageRuntimeData stage)
        {
            return CanPurchaseReward(save, stage, out _);
        }

        private static bool CanPurchaseReward(
            SaveData save,
            StageRuntimeData stage,
            out StageRuntimeData canonicalStage)
        {
            canonicalStage = null;
            if (save == null ||
                !TryResolvePurchaseMetadata(stage, out canonicalStage))
            {
                return false;
            }

            if (!save.IsStageCleared(canonicalStage.stageId) ||
                !DayWorldRules.CanPurchase(save, canonicalStage.stageId) ||
                save.HasEquipment(canonicalStage.rewardEquipment))
            {
                return false;
            }

            return save.GetPlates(canonicalStage.fishType) >=
                canonicalStage.requiredPlatesForExchange;
        }

        public bool TryPurchaseReward(StageRuntimeData stage)
        {
            if (!CanPurchaseReward(
                    current,
                    stage,
                    out StageRuntimeData canonicalStage))
            {
                return false;
            }

            if (!current.TryConsumePlates(
                    canonicalStage.fishType,
                    canonicalStage.requiredPlatesForExchange))
            {
                return false;
            }

            current.AddEquipment(canonicalStage.rewardEquipment);
            DayWorldRules.RecordPurchase(current, canonicalStage.stageId);
            RaiseChanged();
            return true;
        }

        public void StartDayWorldNewGame()
        {
            StartDayWorldNewGameWithFace("CuteFace");
        }

        public void StartDayWorldNewGameWithFace(string faceId)
        {
            current = SaveData.CreateNew();
            current.kevinFaceId = string.IsNullOrEmpty(faceId) ? "CuteFace" : faceId;
            current.dayWorld.active = true;
            DayWorldRules.Wake(current);
            RaiseChanged();
        }

        public void ConfigureValidationProfile(string profile)
        {
            if (!Application.isEditor && !Debug.isDebugBuild) throw new InvalidOperationException("Validation profiles require a development build.");
            if (string.IsNullOrWhiteSpace(profile) || profile.Length > 64 ||
                !System.Text.RegularExpressions.Regex.IsMatch(profile, "^[a-zA-Z0-9_-]+$"))
                throw new ArgumentException("Use a simple validation profile name.", nameof(profile));
            validationSavePath = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Logs", "DayWorld", "Profiles", profile + ".json");
        }

        private static bool TryResolvePurchaseMetadata(
            StageRuntimeData stage,
            out StageRuntimeData canonicalStage)
        {
            canonicalStage = null;
            if (stage == null ||
                string.IsNullOrWhiteSpace(stage.stageId) ||
                stage.requiredPlatesForExchange <= 0)
            {
                return false;
            }

            canonicalStage = ContentDefaults.FindStage(stage.stageId);
            if (canonicalStage == null ||
                string.IsNullOrWhiteSpace(canonicalStage.stageId) ||
                canonicalStage.requiredPlatesForExchange <= 0 ||
                canonicalStage.fishType != stage.fishType ||
                canonicalStage.rewardEquipment != stage.rewardEquipment ||
                canonicalStage.requiredPlatesForExchange !=
                    stage.requiredPlatesForExchange)
            {
                canonicalStage = null;
                return false;
            }

            EquipmentRuntimeData equipment = ContentDefaults.FindEquipment(
                canonicalStage.rewardEquipment);
            if (string.IsNullOrWhiteSpace(equipment.displayName))
            {
                canonicalStage = null;
                return false;
            }

            return true;
        }
    }
}
