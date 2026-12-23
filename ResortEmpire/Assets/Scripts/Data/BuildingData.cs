using System;
using System.Collections.Generic;

// Mutable state, independent of Unity scene objects; JsonUtility-compatible fields.
[Serializable]
public sealed class BuildingData
{
    public BuildingType type;
    public bool owned;
    public bool availableToPurchase;
    public int level;
    public int assignedWorkerId; // First Worker. -1 means the building is unoccupied.
    // Workers beyond the first. Only used while assignedWorkerId is set, so older saves,
    // which do not have this list, load as buildings with at most one Worker.
    public List<int> extraWorkerIds = new List<int>();
    public bool firstWavePending; // Bought, but no wave with it was finished yet. See WaveCatalog.GetWaveWithNewNeeds.
    public bool unlockNoticeSeen; // The unlock notification was answered (View Building or Later).

    public BuildingData(BuildingType type, bool owned, bool availableToPurchase, int level = 1)
    {
        this.type = type;
        this.owned = owned;
        this.availableToPurchase = availableToPurchase;
        this.level = level;
        assignedWorkerId = -1;
    }

    // One Worker is enough to count as occupied (1/2, 1/3); only 0 does not.
    public bool IsOccupied => assignedWorkerId != -1;

    public int WorkerCount
    {
        get
        {
            if (!IsOccupied) return 0;
            if (extraWorkerIds == null) return 1;
            return 1 + extraWorkerIds.Count;
        }
    }

    // The Worker who joined last, so moving one away keeps the others in place. -1 when unoccupied.
    public int LastWorkerId
    {
        get
        {
            if (WorkerCount > 1) return extraWorkerIds[extraWorkerIds.Count - 1];
            return assignedWorkerId;
        }
    }

    public bool HasWorker(int workerId)
    {
        if (!IsOccupied) return false;
        return assignedWorkerId == workerId || (extraWorkerIds != null && extraWorkerIds.Contains(workerId));
    }

    // Only change the lists. WorkerAllocation checks slots and keeps WorkerData in sync.
    internal void AddWorker(int workerId)
    {
        if (!IsOccupied)
        {
            assignedWorkerId = workerId;
            return;
        }
        if (extraWorkerIds == null) extraWorkerIds = new List<int>();
        extraWorkerIds.Add(workerId);
    }

    internal void RemoveWorker(int workerId)
    {
        if (assignedWorkerId != workerId)
        {
            extraWorkerIds?.Remove(workerId);
            return;
        }

        // The next Worker takes the first place, so assignedWorkerId is -1 only when nobody is left.
        if (WorkerCount > 1)
        {
            assignedWorkerId = extraWorkerIds[0];
            extraWorkerIds.RemoveAt(0);
        }
        else
        {
            assignedWorkerId = -1;
        }
    }
}
