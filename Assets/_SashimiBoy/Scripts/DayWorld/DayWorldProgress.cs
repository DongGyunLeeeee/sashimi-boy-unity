using System;
using System.Collections.Generic;

namespace SashimiBoy
{
    // Append new beats: existing integer values are persisted in version-one saves.
    public enum DayWorldBeat { Wake, MorningConversation, Work, AfterWorkConversation, Purchase, Placement, Practice, Sleep, Complete, EveningConversation, ShopConversation }

    [Serializable]
    public sealed class DayWorldProgress
    {
        public bool active;
        public int day = 1;
        public DayWorldBeat beat = DayWorldBeat.Wake;
        public string checkpointScene = "KevinHome";
        public string checkpointSpawn = "Wake";
        public List<string> completedDialogues = new List<string>();
        public List<string> placedEquipment = new List<string>();
        public List<int> practicedDays = new List<int>();
        public int nightsSlept;
        public int pendingStageClear;
        // Kept for old saves; arrival at the former endpoint no longer blocks Stage2.
        public bool reachedStageTwoBoundary;

        public void Normalize()
        {
            completedDialogues ??= new List<string>();
            placedEquipment ??= new List<string>();
            practicedDays ??= new List<int>();
            day = Math.Max(1, Math.Min(DayWorldRules.LastPlayableDay, day));
            if (string.IsNullOrWhiteSpace(checkpointScene)) checkpointScene = "KevinHome";
            // The former two-day endpoint becomes the next morning, with the old clear
            // screen retained until the player chooses Continue. No reward is issued here.
            if (active && nightsSlept >= 2 && nightsSlept < 3 &&
                (beat == DayWorldBeat.Complete || pendingStageClear == 2 && day == 2))
            {
                day = 3;
                beat = DayWorldBeat.Wake;
                pendingStageClear = 2;
                checkpointScene = "KevinHome";
                checkpointSpawn = "Wake";
            }
            else if (active && beat == DayWorldBeat.Complete && nightsSlept >= 3 && nightsSlept < DayWorldRules.LastPlayableDay)
            {
                // Retain the previous endpoint's clear screen until Continue.
                // Normalization never replays a clear or grants its rewards.
                day = nightsSlept + 1;
                beat = DayWorldBeat.Wake;
                pendingStageClear = nightsSlept;
                checkpointScene = "KevinHome";
                checkpointSpawn = "Wake";
            }
            else if (active && beat == DayWorldBeat.Complete && nightsSlept >= DayWorldRules.LastPlayableDay)
            {
                day = pendingStageClear = DayWorldRules.LastPlayableDay;
            }
            // Before the revised Day3 route, Plugin purchase/practice came before
            // Jaehoon. Retain every item/reward and resume the missing conversation.
            // Completed days and the former Day2 clear screen are never rewound.
            if (active && day == 3 && nightsSlept < 3 && pendingStageClear == 0 &&
                !completedDialogues.Contains("3:jaehoon") &&
                (beat == DayWorldBeat.Purchase || beat == DayWorldBeat.Placement ||
                 beat == DayWorldBeat.Practice || beat == DayWorldBeat.Sleep))
            {
                beat = DayWorldBeat.EveningConversation;
                checkpointScene = "Street";
                checkpointSpawn = "FishShopDialogue";
            }
        }
    }

    public static class DayWorldRules
    {
        public const string Home = "KevinHome";
        public const string StageTwoScene = "Stage02_Rockfish";
        public const string StageThreeScene = SashimiBoyConstants.Scenes.Stage03Flounder;
        public const string StageFourScene = "Stage04_Mullet";
        public const string StageFiveScene = "Stage05_Mackerel";
        public const string StageSixScene = "Stage06_Yellowtail";
        public const string StageSevenScene = "Stage07_RoughscaleSole";
        public const string StageEightScene = "Stage08_ConvictGrouper";
        public const int LastPlayableDay = 8;
        public static bool Active(SaveData save) => save != null && save.dayWorld != null && save.dayWorld.active;
        public static string StageId(SaveData save) => save.dayWorld.day switch
        {
            1 => SashimiBoyConstants.StageIds.Salmon,
            2 => SashimiBoyConstants.StageIds.Rockfish,
            3 => SashimiBoyConstants.StageIds.Sole,
            4 => SashimiBoyConstants.StageIds.Mullet,
            5 => SashimiBoyConstants.StageIds.Mackerel,
            6 => SashimiBoyConstants.StageIds.Yellowtail,
            7 => SashimiBoyConstants.StageIds.RoughscaleSole,
            8 => SashimiBoyConstants.StageIds.ConvictGrouper,
            _ => ""
        };
        public static string StageScene(SaveData save) => save.dayWorld.day switch
        {
            1 => SashimiBoyConstants.Scenes.Stage01Salmon,
            2 => StageTwoScene,
            3 => StageThreeScene,
            4 => StageFourScene,
            5 => StageFiveScene,
            6 => StageSixScene,
            7 => StageSevenScene,
            8 => StageEightScene,
            _ => ""
        };
        public static EquipmentId Equipment(SaveData save) => ContentDefaults.FindStage(StageId(save)).rewardEquipment;
        public static string RequiredNpc(SaveData save)
        {
            var progress = save.dayWorld;
            if (progress.day is 6 or 7 or 8)
            {
                var done = progress.completedDialogues;
                return (progress.day, progress.beat) switch
                {
                    (6, DayWorldBeat.AfterWorkConversation) => "cheolsu",
                    (6, DayWorldBeat.ShopConversation) when done.Contains("6:cheolsu") => "seojin",
                    (6, DayWorldBeat.EveningConversation) when done.Contains("6:seojin") &&
                        save.HasEquipment(EquipmentId.AudioInterface) => "misuk",
                    (7, DayWorldBeat.Work) when !done.Contains("7:seongho") => "seongho",
                    (7, DayWorldBeat.EveningConversation) when done.Contains("7:seongho") => "jaehoon",
                    (7, DayWorldBeat.ShopConversation) when done.Contains("7:jaehoon") => "seojin",
                    (8, DayWorldBeat.MorningConversation) => "junseok",
                    (8, DayWorldBeat.AfterWorkConversation) when done.Contains("8:junseok") => "cheolsu",
                    (8, DayWorldBeat.ShopConversation) when done.Contains("8:junseok") && done.Contains("8:cheolsu") => "seojin",
                    _ => ""
                };
            }
            if (save.dayWorld.day == 5)
            {
                if (save.dayWorld.beat == DayWorldBeat.Work && !save.dayWorld.completedDialogues.Contains("5:jaehoon")) return "jaehoon";
                if (save.dayWorld.beat == DayWorldBeat.AfterWorkConversation) return "junseok";
                return "";
            }
            if (save.dayWorld.day == 4)
            {
                if (save.dayWorld.beat == DayWorldBeat.Work && !save.dayWorld.completedDialogues.Contains("4:seongho")) return "seongho";
                if (save.dayWorld.beat == DayWorldBeat.AfterWorkConversation) return "minjae";
                if (save.dayWorld.beat == DayWorldBeat.EveningConversation) return "misuk";
                return "";
            }
            return save.dayWorld.beat == DayWorldBeat.MorningConversation
                ? (save.dayWorld.day == 1 ? "misuk" : save.dayWorld.day == 2 ? "seongho" : "junseok")
                : save.dayWorld.beat == DayWorldBeat.AfterWorkConversation ? (save.dayWorld.day == 2 ? "minjae" : "cheolsu")
                : save.dayWorld.day == 3 && save.dayWorld.beat == DayWorldBeat.EveningConversation ? "jaehoon" : "";
        }

        public static bool NpcAvailable(SaveData save, int day, string npcId) => Active(save) &&
            (save.dayWorld.day == day || save.dayWorld.day == 3 && day == 1 && npcId == "cheolsu" ||
             save.dayWorld.day == 4 && (day == 2 && (npcId == "seongho" || npcId == "minjae") || day == 1 && npcId == "misuk") ||
             save.dayWorld.day == 6 && day == 1 && (npcId == "cheolsu" || npcId == "misuk") ||
             save.dayWorld.day == 7 && (day == 2 && npcId == "seongho" || day == 3 && npcId == "jaehoon") ||
             save.dayWorld.day == 8 && (day == 3 && npcId == "junseok" || day == 1 && npcId == "cheolsu")) &&
            !string.IsNullOrEmpty(npcId) && RequiredNpc(save) == npcId &&
            !save.dayWorld.completedDialogues.Contains(save.dayWorld.day + ":" + npcId);
        public static bool NpcSceneAvailable(SaveData save, string npcId, string scene)
        {
            if (!Active(save)) return true;
            if (save.dayWorld.day is 6 or 7 or 8)
                return (save.dayWorld.day, npcId) switch
                {
                    (6, "cheolsu") or (7, "seongho") or (8, "cheolsu") => scene == SashimiBoyConstants.Scenes.FishShopDialogue,
                    (6, "misuk") or (7, "jaehoon") or (8, "junseok") => scene == SashimiBoyConstants.Scenes.Street,
                    (_, "seojin") => scene == SashimiBoyConstants.Scenes.EquipmentShop,
                    _ => false
                };
            if (save.dayWorld.day == 5)
                return (npcId == "jaehoon" || npcId == "junseok") && scene == SashimiBoyConstants.Scenes.FishShopDialogue;
            return save.dayWorld.day != 4 ||
                (npcId == "seongho" || npcId == "minjae") && scene == SashimiBoyConstants.Scenes.FishShopDialogue ||
                npcId == "misuk" && scene == SashimiBoyConstants.Scenes.Street;
        }
        public static bool BedAvailable(SaveData save) => Active(save) &&
            save.dayWorld.beat == DayWorldBeat.Sleep && save.dayWorld.pendingStageClear == 0;
        public static bool ShopAvailable(SaveData save) => Active(save) && CanPurchase(save, StageId(save));
        public static bool EquipmentAvailable(SaveData save, EquipmentId equipment) => Active(save) &&
            (CanPlaceEquipment(save, equipment) || CanPracticeEquipment(save, equipment));
        public static bool CanPlaceEquipment(SaveData save, EquipmentId equipment) => Active(save) &&
            save.dayWorld.beat == DayWorldBeat.Placement && Equipment(save) == equipment &&
            EveningDialogueComplete(save) && save.HasEquipment(equipment) &&
            !save.dayWorld.placedEquipment.Contains(equipment.ToString());
        public static bool CanPracticeEquipment(SaveData save, EquipmentId equipment) => Active(save) &&
            save.HasEquipment(equipment) && save.dayWorld.placedEquipment.Contains(equipment.ToString());
        public static bool IsRequiredPractice(SaveData save, EquipmentId equipment) =>
            CanPracticeEquipment(save, equipment) && save.dayWorld.beat == DayWorldBeat.Practice &&
            Equipment(save) == equipment && EveningDialogueComplete(save) &&
            !save.dayWorld.practicedDays.Contains(save.dayWorld.day);
        private static bool EveningDialogueComplete(SaveData save)
        {
            if (!Active(save)) return true;
            var done = save.dayWorld.completedDialogues;
            return save.dayWorld.day switch
            {
                3 => done.Contains("3:jaehoon"),
                4 => done.Contains("4:seongho") && done.Contains("4:minjae") && done.Contains("4:misuk"),
                5 => done.Contains("5:jaehoon") && done.Contains("5:junseok"),
                6 => done.Contains("6:cheolsu") && done.Contains("6:seojin") && done.Contains("6:misuk"),
                7 => done.Contains("7:seongho") && done.Contains("7:jaehoon") && done.Contains("7:seojin"),
                8 => done.Contains("8:junseok") && done.Contains("8:cheolsu") && done.Contains("8:seojin"),
                _ => true
            };
        }
        public static bool CanVisitEquipmentShop(SaveData save)
        {
            if (!Active(save) || save.dayWorld.day < 3 || save.dayWorld.nightsSlept >= save.dayWorld.day || EveningDialogueComplete(save)) return true;
            // The sixth evening starts in the shop. A save after the exchange
            // must resume there even though Misuk is still waiting outside.
            if (save.dayWorld.day == 6) return save.dayWorld.completedDialogues.Contains("6:cheolsu");
            if (save.dayWorld.day == 7) return save.dayWorld.completedDialogues.Contains("7:seongho") &&
                save.dayWorld.completedDialogues.Contains("7:jaehoon");
            if (save.dayWorld.day == 8) return save.dayWorld.completedDialogues.Contains("8:junseok") &&
                save.dayWorld.completedDialogues.Contains("8:cheolsu");
            var beat = save.dayWorld.beat;
            return beat != DayWorldBeat.AfterWorkConversation && beat != DayWorldBeat.EveningConversation &&
                beat != DayWorldBeat.Purchase && beat != DayWorldBeat.Placement &&
                beat != DayWorldBeat.Practice && beat != DayWorldBeat.Sleep;
        }

        public static bool Wake(SaveData save)
        {
            if (!Active(save) || save.dayWorld.beat != DayWorldBeat.Wake) return false;
            save.dayWorld.beat = save.dayWorld.day is >= 4 and <= 7 ? DayWorldBeat.Work : DayWorldBeat.MorningConversation;
            return true;
        }
        public static bool FinishDialogue(SaveData save, string npcId)
        {
            if (!Active(save) || RequiredNpc(save) != npcId || string.IsNullOrEmpty(npcId)) return false;
            string id = save.dayWorld.day + ":" + npcId;
            if (save.dayWorld.completedDialogues.Contains(id)) return false;
            save.dayWorld.completedDialogues.Add(id);
            if (save.dayWorld.beat == DayWorldBeat.MorningConversation || save.dayWorld.beat == DayWorldBeat.Work)
                save.dayWorld.beat = DayWorldBeat.Work;
            else if ((save.dayWorld.day is 6 or 8) && save.dayWorld.beat == DayWorldBeat.AfterWorkConversation ||
                     save.dayWorld.day == 7 && save.dayWorld.beat == DayWorldBeat.EveningConversation)
                save.dayWorld.beat = DayWorldBeat.ShopConversation;
            else if (save.dayWorld.day == 5 && save.dayWorld.beat == DayWorldBeat.AfterWorkConversation)
                save.dayWorld.beat = RemainingEquipmentStep(save);
            else if (save.dayWorld.day >= 3 && save.dayWorld.beat == DayWorldBeat.AfterWorkConversation)
                save.dayWorld.beat = DayWorldBeat.EveningConversation;
            else if (save.dayWorld.day >= 3 && save.dayWorld.beat == DayWorldBeat.EveningConversation)
                save.dayWorld.beat = RemainingEquipmentStep(save);
            else save.dayWorld.beat = DayWorldBeat.Purchase;
            return true;
        }
        private static DayWorldBeat RemainingEquipmentStep(SaveData save)
        {
            var equipment = Equipment(save);
            if (!save.HasEquipment(equipment)) return DayWorldBeat.Purchase;
            if (!save.dayWorld.placedEquipment.Contains(equipment.ToString())) return DayWorldBeat.Placement;
            return save.dayWorld.practicedDays.Contains(save.dayWorld.day) ? DayWorldBeat.Sleep : DayWorldBeat.Practice;
        }
        public static bool CanStart(SaveData save, string stageId) => !Active(save) ||
            (save.dayWorld.beat == DayWorldBeat.Work && StageId(save) == stageId && save.IsStageUnlocked(stageId) &&
             (save.dayWorld.day != 8 || save.dayWorld.completedDialogues.Contains("8:junseok")) &&
             string.IsNullOrEmpty(RequiredNpc(save)));
        public static bool CanRecordClear(SaveData save, string stageId) => CanStart(save, stageId);
        public static void RecordClear(SaveData save, string stageId)
        {
            if (!Active(save) || !CanRecordClear(save, stageId)) return;
            save.dayWorld.beat = save.dayWorld.day == 7 ? DayWorldBeat.EveningConversation : DayWorldBeat.AfterWorkConversation;
            save.dayWorld.checkpointScene = SashimiBoyConstants.Scenes.FishShopDialogue;
            save.dayWorld.checkpointSpawn = "StageReturn";
        }
        public static bool CanPurchase(SaveData save, string stageId) => !Active(save) ||
            (save.dayWorld.beat == DayWorldBeat.Purchase && StageId(save) == stageId &&
             (save.dayWorld.day == 6 ? CanVisitEquipmentShop(save) && save.dayWorld.completedDialogues.Contains("6:seojin")
                                     : EveningDialogueComplete(save)));
        public static void RecordPurchase(SaveData save, string stageId)
        {
            if (Active(save) && CanPurchase(save, stageId))
                save.dayWorld.beat = save.dayWorld.day == 6 ? DayWorldBeat.EveningConversation : DayWorldBeat.Placement;
        }
        public static bool Place(SaveData save, EquipmentId equipment)
        {
            if (!CanPlaceEquipment(save, equipment)) return false;
            string id = equipment.ToString();
            if (!save.dayWorld.placedEquipment.Contains(id)) save.dayWorld.placedEquipment.Add(id);
            save.dayWorld.beat = DayWorldBeat.Practice;
            return true;
        }
        public static bool Practice(SaveData save, EquipmentId equipment)
        {
            if (!IsRequiredPractice(save, equipment)) return false;
            save.dayWorld.practicedDays.Add(save.dayWorld.day);
            save.dayWorld.beat = DayWorldBeat.Sleep;
            return true;
        }
        public static bool Sleep(SaveData save)
        {
            if (!Active(save) || save.dayWorld.beat != DayWorldBeat.Sleep || !save.dayWorld.practicedDays.Contains(save.dayWorld.day) ||
                !save.dayWorld.placedEquipment.Contains(Equipment(save).ToString()) || !EveningDialogueComplete(save) ||
                save.dayWorld.nightsSlept >= save.dayWorld.day) return false;
            save.dayWorld.nightsSlept = save.dayWorld.day;
            save.dayWorld.pendingStageClear = save.dayWorld.day;
            save.dayWorld.checkpointScene = Home;
            save.dayWorld.checkpointSpawn = "Wake";
            if (save.dayWorld.day < LastPlayableDay) { save.dayWorld.day++; save.dayWorld.beat = DayWorldBeat.Wake; }
            else save.dayWorld.beat = DayWorldBeat.Complete;
            return true;
        }
        public static bool ContinueAfterStageClear(SaveData save)
        {
            if (!Active(save) || save.dayWorld.pendingStageClear < 1 || save.dayWorld.pendingStageClear >= LastPlayableDay ||
                save.dayWorld.day != save.dayWorld.pendingStageClear + 1 || save.dayWorld.beat != DayWorldBeat.Wake ||
                save.dayWorld.nightsSlept < save.dayWorld.pendingStageClear) return false;
            save.dayWorld.pendingStageClear = 0;
            Wake(save);
            return true;
        }
        public static string Objective(SaveData save)
        {
            if (!Active(save)) return "";
            switch (save.dayWorld.beat)
            {
                case DayWorldBeat.Wake: return "새로운 하루를 시작합니다";
                case DayWorldBeat.MorningConversation: return save.dayWorld.day == 1 ? "집 앞에서 미숙과 대화하기" : save.dayWorld.day == 2 ? "출근길에서 성호와 대화하기" : "출근길에서 준석과 대화하기";
                case DayWorldBeat.Work when save.dayWorld.day == 8: return "횟집에서 능성어 손질을 마치기";
                case DayWorldBeat.Work when save.dayWorld.day == 6: return "횟집에서 방어 손질을 마치기";
                case DayWorldBeat.Work when save.dayWorld.day == 7:
                    return RequiredNpc(save) == "seongho" ? "작업을 시작하기 전에 횟집에서 성호와 대화하기" : "횟집에서 줄가자미 손질을 마치기";
                case DayWorldBeat.Work when save.dayWorld.day == 5:
                    return RequiredNpc(save) == "jaehoon" ? "작업을 시작하기 전에 횟집에서 재훈과 대화하기" : "횟집에서 고등어 손질을 마치기";
                case DayWorldBeat.Work: return save.dayWorld.day == 1 ? "횟집에서 연어 손질을 마치기" : save.dayWorld.day == 2 ? "횟집에서 우럭 손질을 마치기" :
                    save.dayWorld.day == 3 ? "횟집에서 가자미 손질을 마치기" : RequiredNpc(save) == "seongho" ? "작업을 시작하기 전에 성호와 대화하기" : "횟집에서 숭어 손질을 마치기";
                case DayWorldBeat.AfterWorkConversation when save.dayWorld.day == 5: return "손질을 마친 뒤 횟집에서 준석과 대화하기";
                case DayWorldBeat.AfterWorkConversation: return save.dayWorld.day == 4 ? "손질을 마친 뒤 횟집에서 민재와 대화하기" :
                    save.dayWorld.day == 2 ? "악기 상점 앞에서 민재와 대화하기" : "횟집 손님 자리의 철수와 대화하기";
                case DayWorldBeat.ShopConversation: return "악기 상점 카운터에서 서진과 대화하기";
                case DayWorldBeat.EveningConversation when save.dayWorld.day == 6: return "집으로 가는 길에 미숙과 대화하기";
                case DayWorldBeat.Purchase: return "악기 상점에서 " + ContentDefaults.FindEquipment(Equipment(save)).displayName + " 구매하기";
                case DayWorldBeat.Placement: return "집으로 돌아가 구매한 장비 배치하기";
                case DayWorldBeat.Practice: return "배치한 장비 앞에서 짧게 연습하기";
                case DayWorldBeat.EveningConversation: return save.dayWorld.day == 4 ? "퇴근길에서 미숙과 대화한 뒤 악기 상점 가기" : "횟집 밖에서 재훈과 대화한 뒤 악기 상점 가기";
                case DayWorldBeat.Sleep: return "침대에서 잠들기";
                default: return "현재 준비된 스테이지를 모두 마쳤습니다";
            }
        }
    }
}
