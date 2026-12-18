using System;

// Names and default tuning of the staff that is hired once: Managers and Specialists.
public static class StaffCatalog
{
    public const int DefaultManagerHireCost = 800;    // tuning
    public const int DefaultSpecialistHireCost = 1000; // tuning
    public const int DefaultManagerSpeedBonusPercent = 20; // tuning (manager_multiplier x1.2)

    // Every building has exactly one Manager type.
    public static string GetManagerName(BuildingType building)
    {
        switch (building)
        {
            case BuildingType.Reception: return "Receptionist";
            case BuildingType.Restaurant: return "Chef";
            case BuildingType.BeachBar: return "Bartender";
            case BuildingType.Pool: return "Lifeguard";
            case BuildingType.Bungalows: return "Bellhop";
            default: throw new ArgumentOutOfRangeException(nameof(building));
        }
    }

    public static string GetSpecialistName(SpecialistType specialist)
    {
        switch (specialist)
        {
            case SpecialistType.Butler: return "Butler";
            case SpecialistType.Captain: return "Captain";
            default: throw new ArgumentOutOfRangeException(nameof(specialist));
        }
    }

    // Service speed of a building with a Manager, as a multiplier (20 % -> 1.2).
    public static double GetManagerSpeedMultiplier(int bonusPercent) => 1d + Math.Max(0, bonusPercent) / 100d;
}
