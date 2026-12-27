using System;
using System.Collections.Generic;

// Worker data and operations for the UI, independent of Unity scene objects.
// Everything lives in ResortData, so assignments survive between waves and the
// running WaveSimulation picks up changes immediately.
public sealed class WorkerRoster
{
    public const int DefaultCapPercent = 80;

    private readonly ResortData data;
    private readonly Func<BuildingType, BuildingDefinition> getDefinition;
    private readonly int capPercent;
    private readonly Func<bool> canChangeWorkers;

    public IReadOnlyList<WorkerData> Workers => data.workers;

    // Limits hiring only. A bought building always brings its Worker, even over the cap.
    public int WorkerCap
    {
        get
        {
            int slots = 0;
            foreach (BuildingData building in data.buildings)
            {
                if (building.owned && building.type.HasStaff()) // SPA
                    slots += getDefinition(building.type).GetWorkerSlots(building.level);
            }
            return CalculateCap(slots, capPercent);
        }
    }

    // The game phase decides when Workers may change (ResortSession.CanManageWorkers).
    public bool CanChangeWorkers => canChangeWorkers == null || canChangeWorkers();

    public event Action Changed;

    internal void NotifyChanged() => Changed?.Invoke();

    public WorkerRoster(ResortData data, Func<BuildingType, BuildingDefinition> getDefinition,
        int capPercent = DefaultCapPercent, Func<bool> canChangeWorkers = null)
    {
        this.data = data ?? throw new ArgumentNullException(nameof(data));
        this.getDefinition = getDefinition ?? throw new ArgumentNullException(nameof(getDefinition));
        this.capPercent = capPercent;
        this.canChangeWorkers = canChangeWorkers;
    }

    internal static int CalculateCap(int slots, int percent) =>
        slots * Math.Clamp(percent, 0, 99) / 100;

    public List<WorkerData> GetAvailableWorkers() => data.workers.FindAll(worker => !worker.isAssigned);

    // Locked buildings offer no slots until they are owned.
    public int GetTotalSlots(BuildingType type)
    {
        if (!type.HasStaff()) return 0; // SPA
        BuildingData building = data.GetBuilding(type);
        return building == null || !building.owned ? 0 : getDefinition(type).GetWorkerSlots(building.level);
    }

    public int GetOccupiedSlots(BuildingType type)
    {
        BuildingData building = data.GetBuilding(type);
        if (building == null) return 0;
        return building.WorkerCount;
    }

    public int GetFreeSlots(BuildingType type) => GetTotalSlots(type) - GetOccupiedSlots(type);

    public bool TryAssign(int workerId, BuildingType target, out string error)
    {
        if (!CheckPhase(out error) || !WorkerAllocation.TryAssign(data, workerId, target, GetTotalSlots(target), out error)) return false;
        NotifyChanged();
        return true;
    }

    public bool TryUnassign(int workerId, out string error)
    {
        if (!CheckPhase(out error) || !WorkerAllocation.TryUnassign(data, workerId, out error)) return false;
        NotifyChanged();
        return true;
    }

    // Moves an assigned worker to another building as one operation.
    // If the target rejects the worker, the worker is returned to the source building.
    public bool TryMove(int workerId, BuildingType target, out string error)
    {
        if (!CheckPhase(out error)) return false;

        WorkerData worker = data.GetWorker(workerId);
        if (worker == null || !worker.isAssigned)
        {
            error = "Worker is not assigned to any building.";
            return false;
        }

        BuildingType source = worker.assignedBuilding;
        if (source == target)
        {
            error = "Source and target building are the same.";
            return false;
        }

        if (!WorkerAllocation.TryUnassign(data, workerId, out error)) return false;

        if (!WorkerAllocation.TryAssign(data, workerId, target, GetTotalSlots(target), out error))
        {
            WorkerAllocation.TryAssign(data, workerId, source, GetTotalSlots(source), out _); // rollback
            return false;
        }

        NotifyChanged(); // a single notification, so the UI does not flicker
        return true;
    }

    private bool CheckPhase(out string error)
    {
        error = CanChangeWorkers ? null : $"Workers cannot be changed during {data.phase}.";
        return error == null;
    }
}