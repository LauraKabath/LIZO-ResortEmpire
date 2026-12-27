using System;
using System.Collections.Generic;

// Runtime/save-game data only. ScriptableObject definitions are not embedded in JSON.
[Serializable]
public sealed class ResortData
{
    public int saveVersion = 1;
    public ResortPhase phase = ResortPhase.AWAITING_WAVE;
    public int nextWaveNumber = 1;
    public int coins;
    public int energy;
    public int resortValue;
    public int reputation; // MVP-ready
    public int gems;       // MVP-ready
    public int materials;  // MVP-ready
    public int hiredWorkers; // Workers bought for Coins; each one raises the next price.
    public List<BuildingData> buildings = new List<BuildingData>();
    public List<WorkerData> workers = new List<WorkerData>();
    // Hired Managers, stored as the building each one runs (one Manager per building).
    public List<BuildingType> managers = new List<BuildingType>();
    // Hired Specialists. They are not Workers and take no slot.
    public List<SpecialistType> specialists = new List<SpecialistType>();
    public VIPData vip = new VIPData();

    // Balancing values for coins/energy/value deliberately left to game initialization.
    public static ResortData CreatePrototypeStart(int coins, int energy, int resortValue,
        int workerCapPercent = WorkerRoster.DefaultCapPercent)
    {
        var resort = new ResortData
        {
            coins = coins,
            energy = energy,
            resortValue = resortValue
        };
        resort.buildings.Add(new BuildingData(BuildingType.Reception, true, false));
        resort.buildings.Add(new BuildingData(BuildingType.Restaurant, true, false));
        resort.buildings.Add(new BuildingData(BuildingType.BeachBar, true, false));
        resort.buildings.Add(new BuildingData(BuildingType.Pool, false, false));
        resort.buildings.Add(new BuildingData(BuildingType.Bungalows, false, false));
        resort.buildings.Add(new BuildingData(BuildingType.Spa, false, false));

        // Starting buildings have one Lv1 slot each.
        int startingSlots = resort.buildings.FindAll(building => building.owned).Count;
        int workerCap = WorkerRoster.CalculateCap(startingSlots, workerCapPercent);
        foreach (BuildingData building in resort.buildings)
        {
            if (resort.workers.Count == workerCap) break;
            if (!building.owned) continue;
            int workerId = resort.workers.Count + 1;
            resort.workers.Add(new WorkerData(workerId, building.type));
            building.assignedWorkerId = workerId;
        }
        return resort;
    }
    public void AddMissingSpa()
    {
        if (GetBuilding(BuildingType.Spa) == null)
            buildings.Add(new BuildingData(BuildingType.Spa, false, false));
    }

    public BuildingData GetBuilding(BuildingType type)
    {
        return buildings.Find(building => building.type == type);
    }

    public bool HasManager(BuildingType building) => managers != null && managers.Contains(building);

    public bool HasSpecialist(SpecialistType specialist) => specialists != null && specialists.Contains(specialist);

    public WorkerData GetWorker(int id)
    {
        return workers.Find(worker => worker.id == id);
    }
}
