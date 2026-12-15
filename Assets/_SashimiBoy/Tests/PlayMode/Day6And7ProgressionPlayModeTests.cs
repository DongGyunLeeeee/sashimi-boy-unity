using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SashimiBoy.Tests
{
    // Share the isolated save, real door, raycast and dialogue fixtures. The
    // world tests inject receipts while the gameplay tests own judged cutting.
    public sealed partial class Day4ProgressionPlayModeTests
    {
        const string Yellowtail = "STAGE_06_YELLOWTAIL";
        const string Roughscale = "STAGE_07_ROUGHSCALE_SOLE";
        const string StageEight = "STAGE_08_CONVICT_GROUPER";

        void LoadFormerDayFiveEndpoint()
        {
            Set(Progress, "day", 5); Set(Progress, "nightsSlept", 5);
            Set(Progress, "beat", EnumValue("DayWorldBeat", "Complete")); Set(Progress, "pendingStageClear", 5);
            Set(Current, "currentStageId", "STAGE_05_MACKEREL");
            foreach (string stage in new[] { "STAGE_04_MULLET", "STAGE_05_MACKEREL" })
            {
                Call(Current, "UnlockStage", stage); Call(Current, "MarkStageCleared", stage);
            }
            foreach (string item in new[] { "MidiKeyboard", "MonitoringHeadphones" })
            {
                ((IList)Get(Current, "ownedEquipmentIds")).Add(item);
                ((IList)Get(Progress, "placedEquipment")).Add(item);
            }
            foreach (int day in new[] { 4, 5 }) ((IList)Get(Progress, "practicedDays")).Add(day);
            foreach (string id in new[] { "4:seongho", "4:minjae", "4:misuk", "5:jaehoon", "5:junseok" })
                ((IList)Get(Progress, "completedDialogues")).Add(id);
            Assert.That(Call(Current, "IsStageUnlocked", Yellowtail), Is.EqualTo(false));
            Call(manager, "Save"); Call(manager, "LoadOrCreate"); Call(manager, "RaiseChanged");
            Assert.That(Call(Current, "IsStageUnlocked", Yellowtail), Is.EqualTo(true));
            Assert.That(Get(Current, "currentStageId"), Is.EqualTo(Yellowtail));
            Assert.That((IList)Get(Current, "fishPlates"), Is.Empty);
            Assert.That(((IList)Get(Current, "ownedEquipmentIds")).Count, Is.EqualTo(5));
            Assert.That(Get(Progress, "pendingStageClear"), Is.EqualTo(5));
            RoundTrip();
        }

        static void AssertVisibleNpcs(params string[] ids)
        {
            CollectionAssert.AreEquivalent(ids, All("DayWorldNpc").Where(npc => npc.gameObject.activeInHierarchy)
                .Select(npc => (string)Get(npc, "npcId")).ToArray());
        }

        IEnumerator ResumeWorld(string checkpoint)
        {
            string before = JsonUtility.ToJson(Current);
            Call(flow, "ReturnToTitle"); yield return WaitScene("Bootstrap");
            Call(manager, "LoadOrCreate");
            ((Button)Get(Find("DayWorldSceneDirector"), "continueButton")).onClick.Invoke();
            yield return WaitScene(checkpoint);
            Assert.That(JsonUtility.ToJson(Current), Is.EqualTo(before));
        }

        IEnumerator FinishWork(int day, string stage, string scene, string fishName, string next)
        {
            var fish = EnumValue("FishType", fishName);
            Assert.That(Rule("CanStart", Current, stage), Is.EqualTo(true));
            Call(Find("StageStarterInteractable"), "Interact", Actor); yield return WaitScene(scene);
            Assert.That(Find("DayWorldStageBridge"), Is.Null);
            Assert.That(Get(Progress, "checkpointScene"), Is.EqualTo("FishShopDialogue"));
            Assert.That(Get(Progress, "checkpointSpawn"), Is.EqualTo("StageReturn"));
            yield return ResumeWorld("FishShopDialogue");
            Assert.That(Beat, Is.EqualTo("Work"));
            AssertVisibleNpcs();
            Assert.That(Call(Current, "GetPlates", fish), Is.Zero);
            Assert.That(Call(Current, "IsStageCleared", stage), Is.EqualTo(false));
            var payload = Activator.CreateInstance(RuntimeReflection.RuntimeType("SashimiBoy.StageClearPayload"));
            Set(payload, "stageId", stage); Set(payload, "nextStageId", next);
            Set(payload, "fishType", fish); Set(payload, "rewardPlates", 20);
            var gameFlow = Find("GameFlowManager");
            Call(gameFlow, "CompleteStage", payload);
            Assert.That(Call(Current, "GetPlates", fish), Is.Zero, "A receipt outside its work scene is inert.");
            Call(Find("StageStarterInteractable"), "Interact", Actor); yield return WaitScene(scene);
            Call(gameFlow, "CompleteStage", payload);
            Assert.That(Beat, Is.EqualTo(day == 6 ? "AfterWorkConversation" : "EveningConversation"));
            Assert.That(Call(Current, "GetPlates", fish), Is.EqualTo(1));
            Assert.That(Call(Current, "IsStageCleared", stage), Is.EqualTo(true));
            Assert.That(Get(Current, "currentStageId"), Is.EqualTo(next));
            string once = JsonUtility.ToJson(Current);
            Call(gameFlow, "CompleteStage", payload); Call(manager, "ApplyStageClear", payload);
            Assert.That(JsonUtility.ToJson(Current), Is.EqualTo(once));
            RoundTrip();
            Call(Find("Stage03GameController"), "ReturnToShop"); yield return WaitScene("FishShopDialogue");
            Assert.That(Rule("CanStart", Current, stage), Is.EqualTo(false));
            Assert.That(Rule("CanVisitEquipmentShop", Current), Is.EqualTo(false));
            Assert.That(Rule("CanPurchase", Current, stage), Is.EqualTo(false));
        }

        IEnumerator CounterExchange(int day, string stage, string fishName, string equipment)
        {
            var fish = EnumValue("FishType", fishName);
            Assert.That(Beat, Is.EqualTo("ShopConversation"));
            Assert.That(Rule("CanVisitEquipmentShop", Current), Is.EqualTo(true));
            Assert.That(Rule("CanPurchase", Current, stage), Is.EqualTo(false));
            yield return Door("EquipmentShop");
            AssertVisibleNpcs("seojin");
            var director = Find("DayWorldSceneDirector");
            var owner = director.transform.Find("VenueAssets/Owner_EquipmentShopOwner");
            Assert.That(owner.gameObject.activeInHierarchy, Is.False);
            Call(director, "OpenShop");
            Assert.That(Call(director, "get_ShopOpen"), Is.EqualTo(false));
            var recommendation = RuntimeReflection.InvokeStatic("SashimiBoy.ContentDefaults", "FindStage", stage);
            Assert.That(Call(manager, "TryPurchaseReward", recommendation), Is.EqualTo(false));
            var counter = All("DayWorldNpc").Single(npc => npc.gameObject.activeInHierarchy);
            Assert.That(counter.name, Is.EqualTo("ShopService"));
            Assert.That(Get(counter, "faceAnchor"), Is.Null);
            var runner = (Component)Get(counter, "runner");
            Call(counter, "Interact", Actor); yield return null;
            Assert.That(Call(runner, "get_IsRunning"), Is.EqualTo(true));
            Assert.That(Call(flow, "get_Busy"), Is.EqualTo(true));
            Assert.That(((Text)Get(Get(runner, "dialogueUI"), "speakerText")).text, Is.EqualTo("서진"));
            Call(runner, "Advance"); Call(runner, "Cancel"); yield return new WaitForSecondsRealtime(.35f);
            Assert.That(Beat, Is.EqualTo("ShopConversation"));
            Assert.That(Rule("ShopAvailable", Current), Is.EqualTo(false));
            yield return ResumeWorld("EquipmentShop");
            AssertVisibleNpcs("seojin");
            yield return Talk("seojin", day == 6 ? 16 : 13, true);
            AssertVisibleNpcs();
            Assert.That(Beat, Is.EqualTo("Purchase"));
            Assert.That(Rule("ShopAvailable", Current), Is.EqualTo(true));
            RoundTrip();
            var service = All("DayWorldInteractable").Single(item => item.gameObject.activeInHierarchy &&
                Get(item, "kind").ToString() == "Shop");
            Assert.That(service.name, Is.EqualTo("Owner_EquipmentShopOwner"));
            yield return Aim(service);
            Call(service, "Interact", Actor); yield return null;
            var shop = Find("EquipmentShopController");
            Assert.That(((Button)Get(shop, "buyButton")).interactable, Is.True);
            Call(shop, "BuyRecommended");
            Assert.That(Call(Current, "GetPlates", fish), Is.Zero);
            Assert.That(Beat, Is.EqualTo(day == 6 ? "EveningConversation" : "Placement"));
            Assert.That(((IList)Get(Current, "ownedEquipmentIds")).Cast<string>().Count(id => id == equipment), Is.EqualTo(1));
            string once = JsonUtility.ToJson(Current);
            Call(shop, "BuyRecommended"); Assert.That(Call(manager, "TryPurchaseReward", recommendation), Is.EqualTo(false));
            Assert.That(JsonUtility.ToJson(Current), Is.EqualTo(once));
            Call(Find("DayWorldSceneDirector"), "CloseShop"); yield return new WaitForSecondsRealtime(.35f);
            yield return ResumeWorld("EquipmentShop");
            AssertVisibleNpcs();
            yield return Door("Street");
        }

        IEnumerator PlacePracticeAndRest(int day, string equipment)
        {
            Assert.That(Beat, Is.EqualTo("Placement"));
            yield return Door("KevinHome");
            var stations = All("HomeEquipmentStation");
            Assert.That(stations.Length, Is.EqualTo(day));
            foreach (var item in stations.Where(s => Get(s, "equipmentId").ToString() != equipment))
            {
                Assert.That(((GameObject)Get(item, "equipmentVisual")).activeInHierarchy, Is.True);
                Assert.That(Call(item, "get_IsAvailable"), Is.EqualTo(true));
            }
            var station = stations.Single(item => Get(item, "equipmentId").ToString() == equipment);
            Assert.That(((GameObject)Get(station, "equipmentVisual")).activeSelf, Is.False);
            yield return Aim(station);
            Call(station, "Interact", Actor);
            Assert.That(Beat, Is.EqualTo("Practice")); RoundTrip();
            Assert.That(((GameObject)Get(station, "equipmentVisual")).activeInHierarchy, Is.True);
            yield return new WaitForSecondsRealtime(.35f);
            Call(station, "Interact", Actor); yield return new WaitForSecondsRealtime(.5f);
            Assert.That(Call(station, "get_IsPracticing"), Is.EqualTo(true));
            Call(station, "CancelPractice"); yield return new WaitForSecondsRealtime(.35f);
            Assert.That(Beat, Is.EqualTo("Practice"));
            Assert.That(Rule("BedAvailable", Current), Is.EqualTo(false));
            Call(station, "Interact", Actor); yield return new WaitForSecondsRealtime(4.8f);
            Assert.That(Beat, Is.EqualTo("Sleep"));
            Assert.That(((IList)Get(Progress, "practicedDays")).Cast<int>().Count(d => d == day), Is.EqualTo(1));
            RoundTrip();
            Call(Find("DayWorldSceneDirector"), "UseBed", Actor); yield return new WaitForSecondsRealtime(1.5f);
            Assert.That(Get(Progress, "pendingStageClear"), Is.EqualTo(day));
            Assert.That(Get(Progress, "nightsSlept"), Is.EqualTo(day));
            Assert.That(Beat, Is.EqualTo(day == 6 ? "Wake" : "Complete")); RoundTrip();
            ((Button)Get(Find("DayWorldStageClearScreen"), "saveAndExitButton")).onClick.Invoke();
            yield return WaitScene("Bootstrap"); Call(manager, "LoadOrCreate");
            Call(flow, "ContinueGame"); yield return WaitScene("KevinHome");
            Assert.That(Get(Progress, "pendingStageClear"), Is.EqualTo(day));
        }

        [UnityTest]
        public IEnumerator Day6And7_LegacyDay5ThroughBothExchangesAndStage8Boundary()
        {
            LoadFormerDayFiveEndpoint();
            Call(flow, "ContinueGame"); yield return WaitScene("KevinHome");
            ((Button)Get(Find("DayWorldStageClearScreen"), "continueButton")).onClick.Invoke();
            yield return WaitScene("KevinHome");
            Assert.That(((Text)Get(Find("DayWorldSceneDirector"), "dayText")).text, Is.EqualTo("여섯째 날"));
            Assert.That(Beat, Is.EqualTo("Work"));
            yield return Door("Street"); AssertVisibleNpcs();
            Assert.That(Rule("CanVisitEquipmentShop", Current), Is.EqualTo(false));
            yield return Door("FishShopDialogue"); AssertVisibleNpcs();
            yield return FinishWork(6, Yellowtail, "Stage06_Yellowtail", "Yellowtail", Roughscale);
            AssertVisibleNpcs("cheolsu");
            yield return Talk("cheolsu", 15, true); RoundTrip();
            yield return Door("Street"); AssertVisibleNpcs();
            yield return CounterExchange(6, Yellowtail, "Yellowtail", "AudioInterface");
            AssertVisibleNpcs("misuk");
            Assert.That(Rule("CanPlaceEquipment", Current, EnumValue("EquipmentId", "AudioInterface")), Is.EqualTo(false));
            yield return Talk("misuk", 16, true); RoundTrip();
            yield return PlacePracticeAndRest(6, "AudioInterface");
            var next = (Button)Get(Find("DayWorldStageClearScreen"), "continueButton");
            Assert.That(next.interactable, Is.True);
            next.onClick.Invoke(); yield return WaitScene("KevinHome");
            Assert.That(((Text)Get(Find("DayWorldSceneDirector"), "dayText")).text, Is.EqualTo("일곱째 날"));
            yield return Door("Street"); AssertVisibleNpcs();
            yield return Door("FishShopDialogue"); AssertVisibleNpcs("seongho");
            Assert.That(Rule("CanStart", Current, Roughscale), Is.EqualTo(false));
            yield return Talk("seongho", 6, true); RoundTrip();
            yield return FinishWork(7, Roughscale, "Stage07_RoughscaleSole", "RoughscaleSole", StageEight);
            AssertVisibleNpcs(); yield return Door("Street"); AssertVisibleNpcs("jaehoon");
            Assert.That(Rule("CanVisitEquipmentShop", Current), Is.EqualTo(false));
            yield return Talk("jaehoon", 13, true); RoundTrip();
            yield return CounterExchange(7, Roughscale, "RoughscaleSole", "XlrCable");
            AssertVisibleNpcs(); yield return PlacePracticeAndRest(7, "XlrCable");
            next = (Button)Get(Find("DayWorldStageClearScreen"), "continueButton");
            Assert.That(next.interactable, Is.False);
            Assert.That(next.GetComponentInChildren<Text>().text, Is.EqualTo("다음 스테이지 준비 중"));
            string endpoint = JsonUtility.ToJson(Current);
            next.onClick.Invoke();
            Assert.That(JsonUtility.ToJson(Current), Is.EqualTo(endpoint));
            Assert.That(Rule("CanStart", Current, StageEight), Is.EqualTo(false));
            Assert.That(((IList)Get(Current, "ownedEquipmentIds")).Count, Is.EqualTo(7));
            CollectionAssert.AreEqual(new[] { "6:cheolsu", "6:seojin", "6:misuk", "7:seongho", "7:jaehoon", "7:seojin" },
                ((IList)Get(Progress, "completedDialogues")).Cast<string>().Where(id => id.StartsWith("6:") || id.StartsWith("7:")).ToArray());
        }
    }
}
