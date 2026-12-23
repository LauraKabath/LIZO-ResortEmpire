using System;

// Pure rules for placing Workers. A building holds as many Workers as it has slots; the slot count
// comes from its definition, so callers pass it in (WorkerRoster.GetTotalSlots). The versions
// without workerSlots treat every building as a one-slot building.
public static class WorkerAllocation
{
    public static bool TryAssign(ResortData resort, int workerId, BuildingType target, out string error) =>
        TryAssign(resort, workerId, target, 1, out error);

    public static bool TryMove(ResortData resort, int workerId, BuildingType target, out string error) =>
        TryMove(resort, workerId, target, 1, out error);

    // Places a waiting worker; a worker that is already assigned moves instead.
    public static bool TryAssign(ResortData resort, int workerId, BuildingType target,
        int workerSlots, out string error)
    {
        error = null;
        if (resort == null) { error = "Missing resort data."; return false; }
        WorkerData worker = resort.GetWorker(workerId);
        if (worker == null)
        {
            error = "Worker does not exist.";
            return false;
        }
        if (worker.isAssigned) return TryMove(resort, workerId, target, workerSlots, out error);

        BuildingData destination = resort.GetBuilding(target);
        if (destination == null || !destination.owned)
        {
            error = "Target building is not owned.";
            return false;
        }
        if (destination.WorkerCount >= workerSlots)
        {
            error = "Target building has no free Worker slot.";
            return false;
        }

        destination.AddWorker(worker.id);
        worker.isAssigned = true;
        worker.assignedBuilding = target;
        return true;
    }

    public static bool TryUnassign(ResortData resort, int workerId, out string error)
    {
        error = null;
        if (resort == null) { error = "Missing resort data."; return false; }
        WorkerData worker = resort.GetWorker(workerId);
        if (worker == null || !worker.isAssigned)
        {
            error = "Worker does not exist or is not assigned.";
            return false;
        }
        BuildingData source = resort.GetBuilding(worker.assignedBuilding);
        if (source == null || !source.HasWorker(worker.id))
        {
            error = "Worker assignment is inconsistent.";
            return false;
        }

        source.RemoveWorker(worker.id);
        worker.isAssigned = false;
        return true;
    }

    public static bool TryMove(ResortData resort, int workerId, BuildingType target,
        int workerSlots, out string error)
    {
        error = null;
        if (resort == null) { error = "Missing resort data."; return false; }
        WorkerData worker = resort.GetWorker(workerId);
        BuildingData destination = resort.GetBuilding(target);
        if (worker == null || !worker.isAssigned)
        {
            error = "Worker does not exist or is not assigned.";
            return false;
        }
        if (destination == null || !destination.owned)
        {
            error = "Target building is not owned.";
            return false;
        }
        BuildingData source = resort.GetBuilding(worker.assignedBuilding);
        if (source == null || !source.HasWorker(worker.id))
        {
            error = "Worker assignment is inconsistent.";
            return false;
        }
        if (source.type == destination.type) return true; // No change.
        if (destination.WorkerCount >= workerSlots)
        {
            error = "Target building has no free Worker slot.";
            return false;
        }

        source.RemoveWorker(worker.id);
        destination.AddWorker(worker.id);
        worker.assignedBuilding = target;
        return true;
    }

    public static float GetUtilization(BuildingDefinition definition, BuildingData state)
    {
        if (definition == null || state == null || !state.owned)
            throw new ArgumentException("Missing definition or owned building.");
        return (float)GetUtilization(state.WorkerCount, definition.UtilizationWithoutWorker,
            definition.SecondWorkerSpeed, definition.ThirdWorkerSpeed);
    }

    // Share of full speed: reduced while unoccupied, 1 with one Worker. The second and the third
    // Worker each add their own part, the third one less than the second.
    public static double GetUtilization(int workerCount, double withoutWorker,
        double secondWorkerSpeed, double thirdWorkerSpeed)
    {
        if (workerCount <= 0)
            return withoutWorker;

        double speed = 1d;
        if (workerCount >= 2) speed += secondWorkerSpeed;
        if (workerCount >= 3) speed += thirdWorkerSpeed;
        return speed;
    }

    public static float GetFillRate(BuildingDefinition definition, BuildingData state)
    {
        if (definition.Type != state.type)
            throw new ArgumentException("Building definition and state types differ.");
        return definition.GetCapacity(state.level) * GetUtilization(definition, state)
               / definition.ServiceTimeSeconds;
    }
}
