using System;
using System.Collections.Generic;

public enum ServiceLoadState
{
    NORMAL,
    BOTTLENECK,
    RECOVERING
}

public enum BottleneckCause
{
    NONE,
    MISSING_WORKER,
    INSUFFICIENT_CAPACITY
}

// Live load of one need's service during a wave, for the Wave Needs Panel and wave results.
public sealed class ServiceLoad
{
    public NeedType Need { get; }
    public BuildingType Building { get; }
    public ServiceLoadState State { get; internal set; }
    // Set only while the service is a bottleneck.
    public BottleneckCause Cause { get; internal set; }
    // Set only while the service is recovering: the cause of the bottleneck it is recovering from.
    // Lets the panel keep explaining the row after the bottleneck (and its alert) is gone.
    public BottleneckCause RecoveringFrom { get; internal set; }
    public int QueueCount { get; internal set; }
    public int PeakQueue { get; internal set; }
    public double SecondsAsBottleneck { get; internal set; }
    // Needs per second: arriving guests, what the building finishes now, and what it would with a Worker.
    public double ArrivalRate { get; internal set; }
    public double ServiceRate { get; internal set; }
    public double ServiceRateWithWorker { get; internal set; }
    public double SecondsMissingWorker { get; internal set; }
    public double SecondsInsufficientCapacity { get; internal set; }

    internal ServiceLoad(NeedType need, BuildingType building)
    {
        Need = need;
        Building = building;
    }
}

// Watches the queues of a running wave and flags services that cannot keep up: guests arrive
// faster than the building can serve them, so its queue grows. Comparing the rates, rather than
// waiting to see the queue grow, reacts at once when a Worker is assigned or moved away.
// It only reads WaveData and ResortData; call Update() after every WaveSimulation.Tick.
public sealed class ServiceLoadMonitor
{
    private const double Epsilon = 1e-9;

    private readonly WaveData wave;
    private readonly ResortData resort;
    private readonly List<ServiceLoad> loads = new List<ServiceLoad>();
    private readonly List<BuildingData> buildings = new List<BuildingData>(); // Same order as loads.
    private double lastUpdateSeconds;

    public IReadOnlyList<ServiceLoad> Loads => loads;

    public event Action<ServiceLoad> StateChanged;

    public ServiceLoadMonitor(WaveData wave, ResortData resort, IReadOnlyList<ServiceLoadSaveData> saved = null)
    {
        this.wave = wave ?? throw new ArgumentNullException(nameof(wave));
        this.resort = resort ?? throw new ArgumentNullException(nameof(resort));
        foreach (WaveNeedData need in wave.needs)
        {
            loads.Add(new ServiceLoad(need.need, need.building));
            // Looked up once: Update runs every frame and must not search or allocate.
            buildings.Add(resort.GetBuilding(need.building));
        }

        // A loaded wave keeps its bottleneck history, so the upgrade suggestion stays correct.
        if (saved != null && saved.Count == loads.Count)
        {
            for (int index = 0; index < loads.Count; index++)
            {
                ServiceLoadSaveData source = saved[index];
                ServiceLoad load = loads[index];
                if (source == null || source.need != load.Need) continue;
                load.State = source.state;
                load.Cause = source.cause;
                load.RecoveringFrom = source.recoveringFrom;
                load.PeakQueue = source.peakQueue;
                load.SecondsAsBottleneck = source.secondsAsBottleneck;
                load.SecondsMissingWorker = source.secondsMissingWorker;
                load.SecondsInsufficientCapacity = source.secondsInsufficientCapacity;
            }
        }

        lastUpdateSeconds = wave.elapsedSeconds;
        Update();
    }

    public List<ServiceLoadSaveData> CreateSnapshots()
    {
        var snapshots = new List<ServiceLoadSaveData>();
        foreach (ServiceLoad load in loads)
        {
            snapshots.Add(new ServiceLoadSaveData
            {
                need = load.Need,
                state = load.State,
                cause = load.Cause,
                recoveringFrom = load.RecoveringFrom,
                peakQueue = load.PeakQueue,
                secondsAsBottleneck = load.SecondsAsBottleneck,
                secondsMissingWorker = load.SecondsMissingWorker,
                secondsInsufficientCapacity = load.SecondsInsufficientCapacity
            });
        }
        return snapshots;
    }

    public ServiceLoad Get(NeedType need)
    {
        foreach (ServiceLoad load in loads)
            if (load.Need == need) return load;
        return null;
    }

    public void Update()
    {
        double now = wave.elapsedSeconds;
        double step = Math.Max(0, now - lastUpdateSeconds);
        lastUpdateSeconds = now;

        for (int index = 0; index < loads.Count; index++)
        {
            WaveNeedData need = wave.needs[index];
            ServiceLoad load = loads[index];
            
            if (load.State == ServiceLoadState.BOTTLENECK)
            {
                load.SecondsAsBottleneck += step;

                switch (load.Cause)
                {
                    case BottleneckCause.MISSING_WORKER:
                        load.SecondsMissingWorker += step;
                        break;

                    case BottleneckCause.INSUFFICIENT_CAPACITY:
                        load.SecondsInsufficientCapacity += step;
                        break;
                }
            }


            int queue = need.QueueCount;
            load.QueueCount = queue;
            load.PeakQueue = Math.Max(load.PeakQueue, queue);
            // Sudden Rush units arrive on top of the regular rate and can outlast the arrival window.
            load.ArrivalRate = (wave.arrivalsClosed ? 0 : need.arrivalRate) + need.rushArrivalRate;
            load.ServiceRate = need.fillRate;
            load.ServiceRateWithWorker = need.capacity / need.serviceTimeSeconds;

            // Assigning a Worker is free and instant, so it is suggested before more capacity.
            BuildingData building = buildings[index];
            bool staffed = building != null && building.assignedWorkerId != -1;

            bool tooSlow = load.ArrivalRate > load.ServiceRate + Epsilon;
            // A Sudden Rush arrives faster than any building serves, but only for a few seconds. Once
            // the building has a Worker and keeps up with its regular guests, the rush is answered:
            // the extra queue is caught up, and it is not reported as a lack of capacity.
            double regularRate = wave.arrivalsClosed ? 0 : need.arrivalRate;
            bool onlyRushTooFast = staffed && need.rushArrivalRate > 0 && regularRate <= load.ServiceRate + Epsilon;
            // Flagged once guests actually wait. It then stays a bottleneck while the service is too
            // slow, even if its queue briefly empties, so a slightly overloaded service cannot flicker.
            bool bottleneck = tooSlow && !onlyRushTooFast && (queue > 0 || load.State == ServiceLoadState.BOTTLENECK);
            ServiceLoadState state = bottleneck ? ServiceLoadState.BOTTLENECK
                : queue > 0 && load.State != ServiceLoadState.NORMAL ? ServiceLoadState.RECOVERING
                : ServiceLoadState.NORMAL;
            BottleneckCause cause = state != ServiceLoadState.BOTTLENECK ? BottleneckCause.NONE
                : staffed ? BottleneckCause.INSUFFICIENT_CAPACITY
                : BottleneckCause.MISSING_WORKER;

            // Kept for the whole recovery: taken from the bottleneck's cause when recovery starts,
            // cleared when the need returns to normal or becomes a bottleneck again.
            BottleneckCause recoveringFrom = state != ServiceLoadState.RECOVERING ? BottleneckCause.NONE
                : load.State == ServiceLoadState.BOTTLENECK ? load.Cause
                : load.RecoveringFrom;

            if (state == load.State && cause == load.Cause && recoveringFrom == load.RecoveringFrom) continue;
            load.State = state;
            load.Cause = cause;
            load.RecoveringFrom = recoveringFrom;
            StateChanged?.Invoke(load);
        }
    }
}
