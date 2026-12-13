// Shared identifiers for the prototype. Do not rename serialized enum values after saves exist.
public enum BuildingType
{
    Reception,
    Restaurant,
    BeachBar,
    Pool,
    Bungalows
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
