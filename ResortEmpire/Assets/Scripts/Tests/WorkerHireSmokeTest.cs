using System;
using System.Reflection;
using UnityEngine;

/// Run from component context menu outside Play Mode.
/// Hiring extra Workers for Coins, up to the 80 % cap, only into a building with an empty slot.
/// The prototype buildings have one slot each, so the real game is always at the cap. Most checks
/// therefore use test-only building definitions with two slots per level.
public sealed class WorkerHireSmokeTest : MonoBehaviour
{
    private const int BaseCost = ResortSession.DefaultWorkerHireBaseCost;  // 400
    private const int CostStep = ResortSession.DefaultWorkerHireCostStep; // 200

    [ContextMenu("Worker Hire/Run Worker Hire Tests")]
    public void RunTests()
    {
        int passed = 0, failed = 0;
        BuildingDefinition oneSlot = ScriptableObject.CreateInstance<BuildingDefinition>();
        BuildingDefinition twoSlots = CreateDefinition(BuildingType.Reception, 2);
        BuildingDefinition twoSlotPool = CreateDefinition(BuildingType.Pool, 2);
        try
        {
            // The real prototype data: 3 buildings with 1 slot -> cap 2, and 2 Workers already.
            ResortData prototype = ResortData.CreatePrototypeStart(10000, 5, 0);
            var prototypeSession = new ResortSession(prototype);
            var prototypeRoster = new WorkerRoster(prototype, type => oneSlot);
            Check("Prototype buildings are already at the cap",
                prototypeSession.GetWorkerHireStatus(prototypeRoster, BuildingType.BeachBar, BaseCost, CostStep) ==
                WorkerHireStatus.AtCap, ref passed, ref failed);
            Check("Hiring at the cap fails and changes nothing",
                !prototypeSession.TryHireWorker(prototypeRoster, BuildingType.BeachBar, BaseCost, CostStep,
                    out _, out string error) &&
                error == "Upgrade buildings to open more shifts" && prototype.coins == 10000 &&
                prototype.workers.Count == 2 && prototype.hiredWorkers == 0, ref passed, ref failed);

            // Reception has 1 slot, the other buildings 2: 5 slots -> cap 4.
            // Start: Reception full (1/1), Restaurant semi-occupied (1/2), Beach Bar empty (0/2).
            ResortData resort = ResortData.CreatePrototypeStart(399, 5, 0);
            var session = new ResortSession(resort);
            var roster = new WorkerRoster(resort, type =>
            {
                if (type == BuildingType.Reception) return oneSlot;
                else return twoSlots;
            });
            int changes = 0;
            roster.Changed += () => changes++;
            BuildingData beachBar = resort.GetBuilding(BuildingType.BeachBar);
            BuildingData restaurant = resort.GetBuilding(BuildingType.Restaurant);

            Check("Cap counts every slot of owned buildings", roster.WorkerCap == 4 && resort.workers.Count == 2,
                ref passed, ref failed);
            Check("First hire costs the base price", session.GetWorkerHireCost(BaseCost, CostStep) == 400,
                ref passed, ref failed);

            Check("Too few Coins: Not affordable",
                session.GetWorkerHireStatus(roster, BuildingType.BeachBar, BaseCost, CostStep) ==
                WorkerHireStatus.NotAffordable, ref passed, ref failed);
            Check("A failed purchase does not change Coins or Workers",
                !session.TryHireWorker(roster, BuildingType.BeachBar, BaseCost, CostStep, out _, out error) &&
                error == "Not enough Coins." && resort.coins == 399 && resort.workers.Count == 2 &&
                resort.hiredWorkers == 0 && beachBar.assignedWorkerId == -1 && changes == 0,
                ref passed, ref failed);

            resort.coins = 1000;
            session.TryStartWave();
            Check("During a wave: Not between waves",
                session.GetWorkerHireStatus(roster, BuildingType.BeachBar, BaseCost, CostStep) ==
                WorkerHireStatus.NotBetweenWaves, ref passed, ref failed);
            Check("Hiring during a wave fails and changes nothing",
                !session.TryHireWorker(roster, BuildingType.BeachBar, BaseCost, CostStep, out _, out error) &&
                error == "Hire only between waves" && resort.coins == 1000 && resort.workers.Count == 2,
                ref passed, ref failed);
            session.PrepareWaveForTesting(1);

            Check("Full building: No free slot, hiring fails and changes nothing",
                session.GetWorkerHireStatus(roster, BuildingType.Reception, BaseCost, CostStep) ==
                WorkerHireStatus.NoFreeSlot &&
                !session.TryHireWorker(roster, BuildingType.Reception, BaseCost, CostStep, out _, out error) &&
                error == "No free slot in this building." && resort.coins == 1000 &&
                resort.workers.Count == 2 && changes == 0, ref passed, ref failed);
            Check("Semi-occupied building: No free slot for now (one Worker per building)",
                session.GetWorkerHireStatus(roster, BuildingType.Restaurant, BaseCost, CostStep) ==
                WorkerHireStatus.NoFreeSlot, ref passed, ref failed);
            Check("Building that is not owned: No free slot",
                session.GetWorkerHireStatus(roster, BuildingType.Pool, BaseCost, CostStep) ==
                WorkerHireStatus.NoFreeSlot, ref passed, ref failed);

            Check("Empty building, enough Coins, under the cap: Affordable",
                session.GetWorkerHireStatus(roster, BuildingType.BeachBar, BaseCost, CostStep) ==
                WorkerHireStatus.Affordable, ref passed, ref failed);
            Check("Hire takes the price and places the Worker on the empty building",
                session.TryHireWorker(roster, BuildingType.BeachBar, BaseCost, CostStep, out int hiredId, out error) &&
                error == null && resort.coins == 600 && resort.workers.Count == 3 && resort.hiredWorkers == 1 &&
                beachBar.assignedWorkerId == hiredId && resort.GetWorker(hiredId).isAssigned &&
                resort.GetWorker(hiredId).assignedBuilding == BuildingType.BeachBar && changes == 1,
                ref passed, ref failed);
            Check("Each hire makes the next one more expensive", session.GetWorkerHireCost(BaseCost, CostStep) == 600,
                ref passed, ref failed);
            Check("After the hire that building is no longer empty",
                session.GetWorkerHireStatus(roster, BuildingType.BeachBar, BaseCost, CostStep) ==
                WorkerHireStatus.NoFreeSlot, ref passed, ref failed);

            // Moving the Restaurant Worker out leaves the Restaurant empty, so it can take a hire.
            WorkerAllocation.TryUnassign(resort, 2, out _);
            Check("A building emptied by moving its Worker can take a hire",
                session.TryHireWorker(roster, BuildingType.Restaurant, BaseCost, CostStep, out hiredId, out error) &&
                resort.coins == 0 && resort.workers.Count == 4 && resort.hiredWorkers == 2 &&
                restaurant.assignedWorkerId == hiredId, ref passed, ref failed);

            resort.coins = 100000;
            WorkerAllocation.TryUnassign(resort, 1, out _); // Reception is empty again
            Check("At the cap even rich players cannot hire",
                session.GetWorkerHireStatus(roster, BuildingType.Reception, BaseCost, CostStep) ==
                WorkerHireStatus.AtCap &&
                !session.TryHireWorker(roster, BuildingType.Reception, BaseCost, CostStep, out _, out error) &&
                resort.coins == 100000 && resort.workers.Count == 4 && resort.hiredWorkers == 2,
                ref passed, ref failed);

            // A bought building adds slots and brings its own Worker, which also counts towards the cap.
            BuildingData pool = resort.GetBuilding(BuildingType.Pool);
            pool.availableToPurchase = true;
            Check("Buying a building raises the cap and adds its Worker",
                session.TryPurchaseBuilding(twoSlotPool, roster, out error) && pool.owned &&
                roster.WorkerCap == 5 && resort.workers.Count == 5, ref passed, ref failed);
            Check("The bought building's Worker counts: still at the cap",
                session.GetWorkerHireStatus(roster, BuildingType.Reception, BaseCost, CostStep) ==
                WorkerHireStatus.AtCap, ref passed, ref failed);
            Check("The Worker count never goes over the cap", resort.workers.Count <= roster.WorkerCap,
                ref passed, ref failed);

            // Saving keeps the hire count, so the price does not reset after loading.
            ResortData restored = JsonUtility.FromJson<ResortData>(JsonUtility.ToJson(resort));
            var restoredSession = new ResortSession(restored);
            Check("Save round-trip keeps hires and the next price", restored.hiredWorkers == 2 &&
                restored.workers.Count == 5 && restoredSession.GetWorkerHireCost(BaseCost, CostStep) == 800,
                ref passed, ref failed);

            string oldSave = JsonUtility.ToJson(ResortData.CreatePrototypeStart(100, 5, 0))
                .Replace("\"hiredWorkers\":0,", "");
            ResortData oldData = JsonUtility.FromJson<ResortData>(oldSave);
            Check("An old save without the field starts at the base price", !oldSave.Contains("hiredWorkers") &&
                oldData.hiredWorkers == 0 && new ResortSession(oldData).GetWorkerHireCost(BaseCost, CostStep) == 400,
                ref passed, ref failed);
        }
        catch (Exception exception)
        {
            failed++;
            Debug.LogError("[Worker Hire] Unexpected test exception: " + exception);
        }
        finally
        {
            DestroyDefinition(oneSlot);
            DestroyDefinition(twoSlots);
            DestroyDefinition(twoSlotPool);
        }
        Debug.Log($"[Worker Hire] FINAL: {passed} PASSED, {failed} FAILED");
    }

    // The prototype limits definitions to one slot and keeps the type and levels private,
    // so the test sets them through reflection. Only these in-memory copies change.
    private static BuildingDefinition CreateDefinition(BuildingType type, int workerSlots)
    {
        BuildingDefinition definition = ScriptableObject.CreateInstance<BuildingDefinition>();
        var levels = new[]
        {
            new BuildingDefinition.LevelConfig { capacity = 3, workerSlots = workerSlots, costCoins = 0 },
            new BuildingDefinition.LevelConfig { capacity = 5, workerSlots = workerSlots, costCoins = 500 },
            new BuildingDefinition.LevelConfig { capacity = 7, workerSlots = workerSlots, costCoins = 1200 }
        };
        typeof(BuildingDefinition)
            .GetField("type", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(definition, type);
        typeof(BuildingDefinition)
            .GetField("levels", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(definition, levels);
        return definition;
    }

    private static void DestroyDefinition(BuildingDefinition definition)
    {
        if (definition == null) return;
        if (Application.isPlaying) Destroy(definition); else DestroyImmediate(definition);
    }

    private static void Check(string name, bool ok, ref int passed, ref int failed)
    {
        if (ok) { passed++; Debug.Log("[PASS] " + name); }
        else { failed++; Debug.LogError("[FAIL] " + name); }
    }
}
