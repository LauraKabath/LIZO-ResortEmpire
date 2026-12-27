// Shared identifiers for the prototype. Do not rename serialized enum values after saves exist.
public enum BuildingType
{
    Reception,
    Restaurant,
    BeachBar,
    Pool,
    Bungalows,
    Spa
}
public static class BuildingTypeExtensions
{
    // Spa has no Worker, Manager or wave need.
    public static bool HasStaff(this BuildingType type) => type != BuildingType.Spa;
}
public enum NeedType
{
    Rooms,
    Food,
    Drinks,
    Relax,
    OceanView
}

// The player's answer to the Sudden Rush prompt. NONE means it is still waiting for an answer.
public enum SuddenRushChoice
{
    NONE,
    MOVE_WORKER,
    USE_ENERGY,
    IGNORE
}

public enum ResortPhase
{
    AWAITING_WAVE,
    WAVE_INCOMING,
    WAVE_ACTIVE,
    WAVE_PAUSED,
    WAVE_RESOLVING,
    WAVE_COMPLETE,
    UPGRADE
}

// Whether one more Worker can be hired right now. The UI shows the hire button by this.
public enum WorkerHireStatus
{
    Affordable,      // can be hired now
    NotAffordable,   // not enough Coins for the next hire
    AtCap,           // the Worker cap is reached; upgrades open more slots
    NoFreeSlot,      // the chosen building has no empty slot (or is not owned)
    NotBetweenWaves  // hiring only happens between waves
}

// Specialists are staff outside the buildings: they take no Worker slot and serve no need.
// They only count towards VIP requests. Do not rename after saves exist.
public enum SpecialistType
{
    Butler,
    Captain
}

// Whether a Manager or a Specialist can be hired right now. The Staff panel shows the button by this.
public enum StaffHireStatus
{
    Affordable,       // can be hired now
    NotAffordable,    // not enough Coins
    AlreadyHired,     // each Manager and Specialist exists once
    BuildingNotOwned, // a Manager needs its building first
    NotBetweenWaves   // hiring only happens between waves
}
