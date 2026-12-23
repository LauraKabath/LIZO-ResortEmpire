using System;
using UnityEngine;

/// Run from component context menu outside Play Mode.
/// Which building a Sudden Rush hits, how big it is there, and what counts as answering it.
public sealed class SuddenRushSmokeTest : MonoBehaviour
{
    private const int Units = 6;
    private const int UnitsWithWorker = 12;

    [ContextMenu("Sudden Rush/Run Sudden Rush Tests")]
    public void RunTests()
    {
        int passed = 0, failed = 0;

        // Workers / slots in this order: Reception (12 Rooms), Restaurant (10 Food), Beach Bar (16 Drinks).
        SuddenRushState rush = StartRush(out ResortData resort, (1, 1), (0, 1), (1, 2));
        Check("An empty building is hit before a 1/2 one, even with less demand",
            rush.started && rush.building == BuildingType.Restaurant && rush.units == Units, ref passed, ref failed);
        Check("An empty building waits for its first Worker",
            !rush.HasExtraWorker(resort.GetBuilding(BuildingType.Restaurant)), ref passed, ref failed);
        SetWorkers(resort.GetBuilding(BuildingType.Restaurant), 1, 90);
        Check("The first Worker answers the rush",
            rush.HasExtraWorker(resort.GetBuilding(BuildingType.Restaurant)), ref passed, ref failed);

        rush = StartRush(out resort, (1, 2), (1, 1), (1, 2));
        BuildingData beachBar = resort.GetBuilding(BuildingType.BeachBar);
        Check("Without an empty building, the 1/2 one with the most demand is hit by the bigger rush",
            rush.started && rush.building == BuildingType.BeachBar && rush.units == UnitsWithWorker,
            ref passed, ref failed);
        Check("The Worker already there does not answer the rush", !rush.HasExtraWorker(beachBar),
            ref passed, ref failed);
        SetWorkers(beachBar, 2, 90);
        Check("The second Worker answers the rush", rush.HasExtraWorker(beachBar), ref passed, ref failed);

        rush = StartRush(out _, (1, 2), (1, 1), (2, 3));
        Check("A 1/2 building is hit before a 2/3 one, even with less demand",
            rush.building == BuildingType.Reception && rush.units == UnitsWithWorker, ref passed, ref failed);

        rush = StartRush(out resort, (1, 1), (1, 1), (2, 3));
        beachBar = resort.GetBuilding(BuildingType.BeachBar);
        Check("A 2/3 building gets the bigger rush twice, once for every Worker",
            rush.building == BuildingType.BeachBar && rush.units == 2 * UnitsWithWorker, ref passed, ref failed);
        Check("The two Workers already there do not answer the rush", !rush.HasExtraWorker(beachBar),
            ref passed, ref failed);
        SetWorkers(beachBar, 3, 90);
        Check("The third Worker answers the rush", rush.HasExtraWorker(beachBar), ref passed, ref failed);

        rush = StartRush(out _, (1, 2), (1, 1), (2, 2));
        Check("A full building is never hit", rush.started && rush.building == BuildingType.Reception,
            ref passed, ref failed);

        rush = StartRush(out _, (1, 1), (1, 1), (2, 2));
        Check("With every slot filled the rush is skipped", !rush.started && rush.skipped, ref passed, ref failed);

        rush = StartRush(out _, 0, (1, 2), (1, 1), (1, 2));
        Check("Without its own size, a 1/2 building gets the normal rush", rush.started && rush.units == Units,
            ref passed, ref failed);

        Debug.Log($"[Sudden Rush] FINAL: {passed} PASSED, {failed} FAILED");
    }

    private static SuddenRushState StartRush(out ResortData resort, params (int workers, int slots)[] buildings) =>
        StartRush(out resort, UnitsWithWorker, buildings);

    // Runs a wave past the whole rush.
    private static SuddenRushState StartRush(out ResortData resort, int unitsWithWorker,
        params (int workers, int slots)[] buildings)
    {
        resort = ResortData.CreatePrototypeStart(0, 0, 0);
        BuildingType[] types = { BuildingType.Reception, BuildingType.Restaurant, BuildingType.BeachBar };
        NeedType[] needs = { NeedType.Rooms, NeedType.Food, NeedType.Drinks };
        var services = new WaveBuildingService[types.Length];
        for (int index = 0; index < types.Length; index++)
        {
            BuildingData building = resort.GetBuilding(types[index]);
            SetWorkers(building, buildings[index].workers, index * 10 + 1);
            services[index] = new WaveBuildingService(building, needs[index], 3, 12, 0.33,
                workerSlots: buildings[index].slots);
        }

        var wave = new WaveDefinition
        {
            waveNumber = 1, guestCount = 18, rooms = 12, food = 10, drinks = 16,
            suddenRush = new SuddenRushDefinition
            {
                startSeconds = 45, units = Units, unitsWithWorker = unitsWithWorker, durationSeconds = 10
            }
        };
        var simulation = new WaveSimulation(wave, 90, services);
        for (int step = 0; step < 120; step++) simulation.Tick(0.5);

        SuddenRushState rush = simulation.Data.suddenRush;
        if (rush.started && (rush.arrived != rush.units || simulation.Data.GetNeed(rush.need).rushArrived != rush.units))
            throw new InvalidOperationException("Not every rush guest arrived.");
        return rush;
    }

    private static void SetWorkers(BuildingData building, int count, int firstId)
    {
        while (building.WorkerCount > 0) building.RemoveWorker(building.LastWorkerId);
        for (int index = 0; index < count; index++) building.AddWorker(firstId + index);
    }

    private static void Check(string name, bool ok, ref int passed, ref int failed)
    {
        if (ok) { passed++; Debug.Log("[PASS] " + name); }
        else { failed++; Debug.LogError("[FAIL] " + name); }
    }
}
