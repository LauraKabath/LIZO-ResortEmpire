using System;
using System.Collections.Generic;

// Owns game phase rules independently of Unity scene objects.
public sealed class ResortSession
{
    public const int PurchaseLevel = 1;
    public const int DefaultWorkerHireBaseCost = 400; // tuning
    public const int DefaultWorkerHireCostStep = 200; // tuning

    public ResortData Data { get; }
    public ResortPhase Phase => Data.phase;
    public bool CanStartWave => Phase == ResortPhase.AWAITING_WAVE;
    public bool CanManageWorkers =>
        Phase == ResortPhase.AWAITING_WAVE ||
        Phase == ResortPhase.WAVE_ACTIVE ||
        Phase == ResortPhase.UPGRADE;

    public bool CanUpgradeBuildings =>
        Phase == ResortPhase.AWAITING_WAVE ||
        Phase == ResortPhase.UPGRADE;

    public event Action<ResortPhase> PhaseChanged;

    public ResortSession(ResortData data)
    {
        Data = data ?? throw new ArgumentNullException(nameof(data));
    }

    // What the player can do with the building's plot, whatever the game phase is.
    internal BuildingPurchaseState GetPurchaseState(BuildingDefinition definition)
    {
        BuildingData building = Data.GetBuilding(definition.Type);
        if (building != null && building.owned) return BuildingPurchaseState.Owned;
        if (building == null || !building.availableToPurchase) return BuildingPurchaseState.Locked;
        return Data.coins >= definition.GetCostCoins(PurchaseLevel)
            ? BuildingPurchaseState.Available
            : BuildingPurchaseState.NotAffordable;
    }

    // Makes every building whose Reputation milestone is reached available to buy.
    // An unlock is never taken back, so older saves keep what they already had.
    internal bool UnlockBuildingsByReputation(ReputationMilestones milestones)
    {
        bool anyUnlocked = false;
        foreach (BuildingData building in Data.buildings)
        {
            if (building.owned || building.availableToPurchase) continue;
            if (milestones == null || !milestones.TryGetRequiredReputation(building.type, out int required)) continue;
            if (Data.reputation < required) continue;
            building.availableToPurchase = true;
            anyUnlocked = true;
        }
        return anyUnlocked;
    }

    // The Worker cap is not checked: it limits hiring, never buying a building. The bundled Worker
    // may push the count over the cap, but it brings its own slot, so one slot always stays empty.
    internal string GetPurchaseBlockReason(BuildingDefinition definition)
    {
        BuildingData building = Data.GetBuilding(definition.Type);
        if (building == null || !building.availableToPurchase || building.owned)
            return "This building is unavailable.";
        if (!CanUpgradeBuildings) return "Purchase only between waves";
        int price = definition.GetCostCoins(PurchaseLevel);
        if (price < 0) return "This building has an invalid price.";
        if (Data.coins < price) return "Not enough Coins.";
        return null;
    }

    internal bool TryPurchaseBuilding(BuildingDefinition definition, WorkerRoster roster, out string error)
    {
        error = GetPurchaseBlockReason(definition);
        if (error != null) return false;

        BuildingData building = Data.GetBuilding(definition.Type);
        int price = definition.GetCostCoins(PurchaseLevel);
        bool hasStaff = building.type.HasStaff(); // SPA

        if (hasStaff) // SPA: no bundled Worker
        {
            int workerId = 1;
            while (Data.GetWorker(workerId) != null) workerId++;
            Data.workers.Add(new WorkerData(workerId, building.type));
            building.assignedWorkerId = workerId;
        }

        Data.coins -= price;
        building.owned = true;
        building.availableToPurchase = false;
        building.level = PurchaseLevel;
        building.firstWavePending = hasStaff; // SPA: no wave need
        roster.NotifyChanged();
        return true;
    }

    // The next wave, calmer when it is the first one for a building that was just bought.
    internal WaveDefinition GetUpcomingWave(WaveCatalog catalog, Func<BuildingType, NeedType> servicedNeed)
    {
        var newNeeds = new List<NeedType>();
        var otherNeeds = new List<NeedType>();
        foreach (BuildingData building in Data.buildings)
        {
            if (!building.owned || !building.type.HasStaff()) continue; // SPA
            if (building.firstWavePending) newNeeds.Add(servicedNeed(building.type));
            else otherNeeds.Add(servicedNeed(building.type));
        }
        return catalog.GetWaveWithNewNeeds(Data.nextWaveNumber, newNeeds, otherNeeds);
    }

    // Call when a wave is finished: from now on every owned building follows Waves.json.
    internal void MarkFirstWavesFinished()
    {
        foreach (BuildingData building in Data.buildings)
            building.firstWavePending = false;
    }

    // Returns null when the selected owned building can be upgraded to the next level.
    internal string GetUpgradeBlockReason(BuildingDefinition definition)
    {
        if (definition == null) return "Building definition is missing.";

        BuildingData building = Data.GetBuilding(definition.Type);
        if (building == null || !building.owned)
            return "This building is not owned.";
        if (!CanUpgradeBuildings)
            return "Upgrade during preparation or upgrades.";
        if (building.level < PurchaseLevel || building.level > definition.MaxLevel)
            return "This building has an invalid level.";
        if (building.level >= definition.MaxLevel)
            return "This building is already at maximum level.";

        int nextLevel = building.level + 1;
        int cost = definition.GetCostCoins(nextLevel);
        int materialsCost = definition.GetCostMaterials(nextLevel);
        if (cost < 0 || materialsCost < 0) return "This upgrade has an invalid price.";

        bool enoughCoins = Data.coins >= cost;
        bool enoughMaterials = Data.materials >= materialsCost;
        if (!enoughCoins && !enoughMaterials) return "Not enough Coins and Materials.";
        if (!enoughCoins) return "Not enough Coins.";
        if (!enoughMaterials) return "Not enough Materials.";
        return null;
    }

    // Applies a single upgrade. Failure does not modify coins or building state.
    internal bool TryUpgradeBuilding(BuildingDefinition definition, out string error)
    {
        error = GetUpgradeBlockReason(definition);
        if (error != null) return false;

        BuildingData building = Data.GetBuilding(definition.Type);
        int nextLevel = building.level + 1;
        int cost = definition.GetCostCoins(nextLevel);
        Data.coins -= cost;
        Data.materials -= definition.GetCostMaterials(nextLevel);
        building.level = nextLevel;
        return true;
    }

    // --- Materials ---
    // One shared resource, like Coins. Lv4 and Lv5 upgrades take it (see GetUpgradeBlockReason),
    // and VIP requests will spend it through TrySpendMaterials.

    // How many Materials are still missing for `amount`; 0 when the player has enough.
    internal int GetMissingMaterials(int amount) => Math.Max(0, amount - Data.materials);

    // Takes `amount` Materials. Fails without changing anything when there are too few.
    internal bool TrySpendMaterials(int amount, out string error)
    {
        if (amount < 0)
        {
            error = "Invalid Materials amount.";
            return false;
        }
        if (Data.materials < amount)
        {
            error = "Not enough Materials.";
            return false;
        }

        Data.materials -= amount;
        error = null;
        return true;
    }

    // --- Worker hiring ---
    // The cap is WorkerRoster.WorkerCap (80 % of the slots in owned buildings, rounded down).
    // The free Workers that come with bought buildings are in Data.workers, so they count too.

    // Price of the next hire: the base cost plus one step for every Worker hired so far.
    internal int GetWorkerHireCost(int baseCost, int costStep) =>
        checked(Math.Max(0, baseCost) + Math.Max(0, costStep) * Math.Max(0, Data.hiredWorkers));

    // A hired Worker can only start on a building with an empty slot.
    private static bool HasFreeSlotForHire(WorkerRoster roster, BuildingType target) =>
        roster.GetFreeSlots(target) > 0;

    // Checked in this order: phase, cap, free slot, Coins. At the cap no amount of Coins helps.
    internal WorkerHireStatus GetWorkerHireStatus(WorkerRoster roster, BuildingType target,
        int baseCost, int costStep)
    {
        if (roster == null) throw new ArgumentNullException(nameof(roster));
        if (!CanUpgradeBuildings) return WorkerHireStatus.NotBetweenWaves;
        if (!target.HasStaff()) return WorkerHireStatus.NoFreeSlot; // SPA
        if (roster.Workers.Count >= roster.WorkerCap) return WorkerHireStatus.AtCap;
        if (!HasFreeSlotForHire(roster, target)) return WorkerHireStatus.NoFreeSlot;
        if (Data.coins >= GetWorkerHireCost(baseCost, costStep))
            return WorkerHireStatus.Affordable;
        else
            return WorkerHireStatus.NotAffordable;
    }

    // Text for a status that blocks hiring; null when the Worker can be hired.
    internal static string GetWorkerHireBlockReason(WorkerHireStatus status)
    {
        switch (status)
        {
            case WorkerHireStatus.Affordable: return null;
            case WorkerHireStatus.NotAffordable: return "Not enough Coins.";
            case WorkerHireStatus.AtCap: return "Upgrade buildings to open more shifts";
            case WorkerHireStatus.NoFreeSlot: return "No free slot in this building.";
            default: return "Hire only between waves";
        }
    }

    // Adds one Worker for Coins straight onto `target`, which needs an empty slot.
    // Failure changes nothing.
    internal bool TryHireWorker(WorkerRoster roster, BuildingType target, int baseCost, int costStep,
        out int workerId, out string error)
    {
        workerId = -1;
        error = GetWorkerHireBlockReason(GetWorkerHireStatus(roster, target, baseCost, costStep));
        if (error != null) return false;

        int cost = GetWorkerHireCost(baseCost, costStep);
        int id = 1;
        while (Data.GetWorker(id) != null) id++;

        var worker = new WorkerData(id, default) { isAssigned = false };
        Data.workers.Add(worker);
        if (!WorkerAllocation.TryAssign(Data, id, target, roster.GetTotalSlots(target), out error))
        {
            Data.workers.Remove(worker); // undo, so a failed hire leaves nothing behind
            return false;
        }

        Data.coins -= cost;
        Data.hiredWorkers++;
        workerId = id;
        roster.NotifyChanged();
        return true;
    }

    // --- Managers and Specialists ---
    // Each one is hired once for Coins, between waves. A Manager belongs to one building and
    // speeds up only that building. A Specialist belongs to no building and takes no Worker slot.

    // Checked in this order: already hired, building, phase, Coins.
    internal StaffHireStatus GetManagerHireStatus(BuildingType building, int cost)
    {
        if (!building.HasStaff()) return StaffHireStatus.BuildingNotOwned; // SPA
        if (Data.HasManager(building)) return StaffHireStatus.AlreadyHired;
        BuildingData target = Data.GetBuilding(building);
        if (target == null || !target.owned) return StaffHireStatus.BuildingNotOwned;
        if (!CanUpgradeBuildings) return StaffHireStatus.NotBetweenWaves;
        return Data.coins >= Math.Max(0, cost) ? StaffHireStatus.Affordable : StaffHireStatus.NotAffordable;
    }

    internal StaffHireStatus GetSpecialistHireStatus(SpecialistType specialist, int cost)
    {
        if (Data.HasSpecialist(specialist)) return StaffHireStatus.AlreadyHired;
        if (!CanUpgradeBuildings) return StaffHireStatus.NotBetweenWaves;
        return Data.coins >= Math.Max(0, cost) ? StaffHireStatus.Affordable : StaffHireStatus.NotAffordable;
    }

    // Text for a status that blocks hiring; null when the hire can go ahead.
    internal static string GetStaffHireBlockReason(StaffHireStatus status)
    {
        switch (status)
        {
            case StaffHireStatus.Affordable: return null;
            case StaffHireStatus.NotAffordable: return "Not enough Coins.";
            case StaffHireStatus.AlreadyHired: return "Already hired.";
            case StaffHireStatus.BuildingNotOwned: return "Buy the building first.";
            default: return "Hire only between waves";
        }
    }

    // Hires the Manager of `building` and puts them in charge of it. Failure changes nothing.
    internal bool TryHireManager(BuildingType building, int cost, out string error)
    {
        error = GetStaffHireBlockReason(GetManagerHireStatus(building, cost));
        if (error != null) return false;
        Data.coins -= Math.Max(0, cost);
        if (Data.managers == null) Data.managers = new System.Collections.Generic.List<BuildingType>();
        Data.managers.Add(building);
        return true;
    }

    // Hires a Specialist. Workers and their slots are not touched. Failure changes nothing.
    internal bool TryHireSpecialist(SpecialistType specialist, int cost, out string error)
    {
        error = GetStaffHireBlockReason(GetSpecialistHireStatus(specialist, cost));
        if (error != null) return false;
        Data.coins -= Math.Max(0, cost);
        if (Data.specialists == null) Data.specialists = new System.Collections.Generic.List<SpecialistType>();
        Data.specialists.Add(specialist);
        return true;
    }

    // VIP readiness: how many of the Managers and Specialists a VIP request asks for are not hired.
    // Missing staff never blocks the request; the VIP rating uses this number to lower the best
    // quality that can be reached.
    public int CountMissingVipStaff(System.Collections.Generic.IEnumerable<BuildingType> requiredManagers,
        System.Collections.Generic.IEnumerable<SpecialistType> requiredSpecialists)
    {
        int missing = 0;
        if (requiredManagers != null)
            foreach (BuildingType building in requiredManagers)
                if (!Data.HasManager(building)) missing++;
        if (requiredSpecialists != null)
            foreach (SpecialistType specialist in requiredSpecialists)
                if (!Data.HasSpecialist(specialist)) missing++;
        return missing;
    }

    public bool TryStartWave() => TryTransition(ResortPhase.AWAITING_WAVE, ResortPhase.WAVE_INCOMING);

    public bool TryBeginWave() => TryTransition(ResortPhase.WAVE_INCOMING, ResortPhase.WAVE_ACTIVE);

    public bool TryPauseWave() => TryTransition(ResortPhase.WAVE_ACTIVE, ResortPhase.WAVE_PAUSED);

    public bool TryResumeWave() => TryTransition(ResortPhase.WAVE_PAUSED, ResortPhase.WAVE_ACTIVE);

    public bool TryResolveWave() => TryTransition(ResortPhase.WAVE_ACTIVE, ResortPhase.WAVE_RESOLVING);

    public bool TryCompleteWave() => TryTransition(ResortPhase.WAVE_RESOLVING, ResortPhase.WAVE_COMPLETE);

    public bool TryEnterUpgrade() => TryTransition(ResortPhase.WAVE_COMPLETE, ResortPhase.UPGRADE);

    public bool TryPrepareNextWave()
    {
        if (Phase != ResortPhase.UPGRADE) return false;
        Data.nextWaveNumber++;
        return TryTransition(ResortPhase.UPGRADE, ResortPhase.AWAITING_WAVE);
    }

    internal void PrepareWaveForTesting(int waveNumber)
    {
        Data.nextWaveNumber = waveNumber;
        Data.phase = ResortPhase.AWAITING_WAVE;
        PhaseChanged?.Invoke(Phase);
    }

    private bool TryTransition(ResortPhase expected, ResortPhase next)
    {
        if (Phase != expected)
            return false;

        Data.phase = next;
        PhaseChanged?.Invoke(next);
        return true;
    }
}