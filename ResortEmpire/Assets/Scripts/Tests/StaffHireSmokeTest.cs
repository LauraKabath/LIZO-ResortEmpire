using System;
using System.Collections.Generic;
using UnityEngine;

/// Run from component context menu outside Play Mode.
/// Hiring Managers (SCRUM-85) and Specialists (SCRUM-87) for Coins, the Manager's speed bonus
/// on its own building only, and staff presence as a VIP condition that never blocks.
public sealed class StaffHireSmokeTest : MonoBehaviour
{
    private const int ManagerCost = StaffCatalog.DefaultManagerHireCost;       // 800
    private const int SpecialistCost = StaffCatalog.DefaultSpecialistHireCost; // 1000

    [ContextMenu("Staff Hire/Run Staff Hire Tests")]
    public void RunTests()
    {
        int passed = 0, failed = 0;
        try
        {
            // --- Managers ---
            ResortData resort = ResortData.CreatePrototypeStart(799, 5, 0);
            var session = new ResortSession(resort);

            Check("Every service building has its own Manager type", () =>
            {
                var names = new HashSet<string>();

                foreach (BuildingType building in Enum.GetValues(typeof(BuildingType)))
                {
                    if (!building.HasStaff()) continue;

                    if (!names.Add(StaffCatalog.GetManagerName(building)))
                        return false;
                }

                return names.Count == 5;
            }, ref passed, ref failed);

            Check("A new resort has no Managers and no Specialists",
                resort.managers.Count == 0 && resort.specialists.Count == 0, ref passed, ref failed);
            Check("Too few Coins: Manager is not affordable",
                session.GetManagerHireStatus(BuildingType.Reception, ManagerCost) == StaffHireStatus.NotAffordable,
                ref passed, ref failed);
            Check("A failed Manager hire changes nothing",
                !session.TryHireManager(BuildingType.Reception, ManagerCost, out string error) &&
                error == "Not enough Coins." && resort.coins == 799 && resort.managers.Count == 0,
                ref passed, ref failed);

            resort.coins = 5000;
            Check("A Manager needs an owned building",
                !session.TryHireManager(BuildingType.Pool, ManagerCost, out error) &&
                error == "Buy the building first." && resort.coins == 5000, ref passed, ref failed);

            int workersBefore = resort.workers.Count;
            Check("Every owned building's Manager can be hired for Coins", () =>
            {
                foreach (BuildingData building in resort.buildings)
                {
                    if (!building.owned) continue;
                    int coins = resort.coins;
                    if (!session.TryHireManager(building.type, ManagerCost, out _)) return false;
                    if (resort.coins != coins - ManagerCost || !resort.HasManager(building.type)) return false;
                }
                return resort.managers.Count == 3 && resort.coins == 5000 - 3 * ManagerCost;
            }, ref passed, ref failed);
            Check("Hiring Managers does not touch Workers or their slots",
                resort.workers.Count == workersBefore &&
                resort.GetBuilding(BuildingType.Reception).assignedWorkerId == 1, ref passed, ref failed);
            Check("The same Manager cannot be hired twice",
                !session.TryHireManager(BuildingType.Reception, ManagerCost, out error) &&
                error == "Already hired." && resort.managers.Count == 3 && resort.coins == 5000 - 3 * ManagerCost,
                ref passed, ref failed);

            // --- The Manager's bonus belongs to one building ---
            double multiplier = StaffCatalog.GetManagerSpeedMultiplier(StaffCatalog.DefaultManagerSpeedBonusPercent);
            BuildingData reception = resort.GetBuilding(BuildingType.Reception);
            BuildingData restaurant = resort.GetBuilding(BuildingType.Restaurant);
            var managed = new WaveBuildingService(reception, NeedType.Rooms, 3, 12, 0.33, multiplier);
            var plain = new WaveBuildingService(restaurant, NeedType.Food, 3, 12, 0.33);
            Check("A managed building serves 20 % faster",
                Math.Abs(managed.ProgressPerSecond - 1.2 / 12) < 1e-9, ref passed, ref failed);
            Check("A building without a Manager keeps its speed",
                Math.Abs(plain.ProgressPerSecond - 1d / 12) < 1e-9, ref passed, ref failed);
            Check("The bonus also works without a Worker and with an Energy boost", () =>
            {
                var free = new BuildingData(BuildingType.BeachBar, true, false);
                var service = new WaveBuildingService(free, NeedType.Drinks, 3, 12, 0.33, multiplier);
                bool unstaffed = Math.Abs(service.ProgressPerSecond - 0.33 * 1.2 / 12) < 1e-9;
                service.ActivateBoost(10, 2);
                return unstaffed && Math.Abs(service.ProgressPerSecond - 0.33 * 1.2 * 2 / 12) < 1e-9;
            }, ref passed, ref failed);
            Check("A Manager can never slow a building down", () =>
            {
                try { new WaveBuildingService(reception, NeedType.Rooms, 3, 12, 0.33, 0.5); return false; }
                catch (ArgumentException) { return true; }
            }, ref passed, ref failed);

            // --- Specialists ---
            ResortData second = ResortData.CreatePrototypeStart(1200, 5, 0);
            var secondSession = new ResortSession(second);
            BuildingDefinition oneSlot = ScriptableObject.CreateInstance<BuildingDefinition>();
            var roster = new WorkerRoster(second, type => oneSlot);
            int slotsBefore = roster.GetFreeSlots(BuildingType.BeachBar);
            int capBefore = roster.WorkerCap;
            Check("The Butler can be hired for Coins",
                secondSession.TryHireSpecialist(SpecialistType.Butler, SpecialistCost, out error) && error == null &&
                second.coins == 200 && second.HasSpecialist(SpecialistType.Butler), ref passed, ref failed);
            Check("Too few Coins: the Captain is not hired and nothing changes",
                !secondSession.TryHireSpecialist(SpecialistType.Captain, SpecialistCost, out error) &&
                error == "Not enough Coins." && second.coins == 200 && second.specialists.Count == 1,
                ref passed, ref failed);
            second.coins = 1000;
            Check("The Captain can be hired for Coins",
                secondSession.TryHireSpecialist(SpecialistType.Captain, SpecialistCost, out _) &&
                second.coins == 0 && second.HasSpecialist(SpecialistType.Captain), ref passed, ref failed);
            Check("Specialists take no Worker slot and are not Workers",
                second.workers.Count == 2 && roster.WorkerCap == capBefore &&
                roster.GetFreeSlots(BuildingType.BeachBar) == slotsBefore &&
                second.GetBuilding(BuildingType.BeachBar).assignedWorkerId == -1, ref passed, ref failed);
            Check("A Specialist cannot be hired twice",
                !secondSession.TryHireSpecialist(SpecialistType.Butler, 0, out error) && error == "Already hired." &&
                second.specialists.Count == 2, ref passed, ref failed);

            // --- Hiring happens between waves ---
            ResortData busy = ResortData.CreatePrototypeStart(5000, 5, 0);
            var busySession = new ResortSession(busy);
            busySession.TryStartWave();
            busySession.TryBeginWave();
            Check("No hiring while a wave runs",
                !busySession.TryHireManager(BuildingType.Reception, ManagerCost, out error) &&
                error == "Hire only between waves" &&
                !busySession.TryHireSpecialist(SpecialistType.Butler, SpecialistCost, out error) &&
                error == "Hire only between waves" && busy.coins == 5000, ref passed, ref failed);

            // --- VIP readiness: presence is a condition, absence never blocks ---
            var vipManagers = new[] { BuildingType.Restaurant, BuildingType.Pool };
            var vipSpecialists = new[] { SpecialistType.Butler, SpecialistType.Captain };
            Check("Nothing hired: every asked staff member is missing",
                busySession.CountMissingVipStaff(vipManagers, vipSpecialists) == 4, ref passed, ref failed);
            Check("Hired staff counts as a met VIP condition",
                session.CountMissingVipStaff(vipManagers, vipSpecialists) == 3 &&
                secondSession.CountMissingVipStaff(null, vipSpecialists) == 0, ref passed, ref failed);
            Check("A request that asks for no staff misses nothing",
                busySession.CountMissingVipStaff(null, null) == 0, ref passed, ref failed);

            // --- Saving ---
            ResortData restored = JsonUtility.FromJson<ResortData>(JsonUtility.ToJson(resort));
            Check("Save round-trip keeps Managers", restored.managers.Count == 3 &&
                restored.HasManager(BuildingType.BeachBar) && !restored.HasManager(BuildingType.Pool),
                ref passed, ref failed);
            ResortData restoredSecond = JsonUtility.FromJson<ResortData>(JsonUtility.ToJson(second));
            Check("Save round-trip keeps Specialists", restoredSecond.HasSpecialist(SpecialistType.Butler) &&
                restoredSecond.HasSpecialist(SpecialistType.Captain), ref passed, ref failed);
            Check("A save with hired staff is valid",
                SaveValidator.Validate(new GameSaveData { resort = restored }) == null, ref passed, ref failed);

            string oldSave = JsonUtility.ToJson(ResortData.CreatePrototypeStart(100, 5, 0))
                .Replace(",\"managers\":[],\"specialists\":[]", "");
            ResortData oldData = JsonUtility.FromJson<ResortData>(oldSave);
            Check("An old save without staff loads with nobody hired",
                !oldSave.Contains("managers") && !oldSave.Contains("specialists") &&
                SaveValidator.Validate(new GameSaveData { resort = oldData }) == null &&
                !oldData.HasManager(BuildingType.Reception) && !oldData.HasSpecialist(SpecialistType.Butler) &&
                new ResortSession(oldData).TryHireSpecialist(SpecialistType.Butler, 0, out _),
                ref passed, ref failed);

            Check("A save with a Manager of an unowned building is refused", () =>
            {
                ResortData broken = ResortData.CreatePrototypeStart(100, 5, 0);
                broken.managers.Add(BuildingType.Pool);
                return SaveValidator.Validate(new GameSaveData { resort = broken }) != null;
            }, ref passed, ref failed);
            Check("A save with a duplicate Specialist is refused", () =>
            {
                ResortData broken = ResortData.CreatePrototypeStart(100, 5, 0);
                broken.specialists.Add(SpecialistType.Butler);
                broken.specialists.Add(SpecialistType.Butler);
                return SaveValidator.Validate(new GameSaveData { resort = broken }) != null;
            }, ref passed, ref failed);
        }
        catch (Exception exception)
        {
            failed++;
            Debug.LogError("[Staff Hire] Unexpected test exception: " + exception);
        }

        Debug.Log($"[SCRUM-85/87] FINAL: {passed} PASSED, {failed} FAILED");
    }

    private static void Check(string name, Func<bool> test, ref int passed, ref int failed)
    {
        bool ok;
        try { ok = test(); }
        catch (Exception exception) { ok = false; Debug.LogError(exception); }
        Check(name, ok, ref passed, ref failed);
    }

    private static void Check(string name, bool ok, ref int passed, ref int failed)
    {
        if (ok) { passed++; Debug.Log("[PASS] " + name); }
        else { failed++; Debug.LogError("[FAIL] " + name); }
    }
}
