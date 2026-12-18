using UnityEngine;

/// Starting resources for a new game. No save/load or UI behavior
[CreateAssetMenu(fileName = "ResortInitialSettings", menuName = "Resort Empire/Initial Settings")]
public sealed class ResortInitialSettings : ScriptableObject
{
    [Header("Prototype resources (tuning values)")]
    [SerializeField, Min(0)] private int startingCoins = 100;
    [SerializeField, Min(0)] private int startingEnergy = 5;
    [SerializeField, Min(0)] private int startingResortValue = 0;
    [SerializeField, Range(0, 99)] private int workerCapPercent = WorkerRoster.DefaultCapPercent;

    [Header("MVP-ready resources")]
    [SerializeField, Min(0)] private int startingReputation = 0;
    [SerializeField, Min(0)] private int startingGems = 0;
    [SerializeField, Min(0)] private int startingMaterials = 0;

    [Header("Worker hiring (tuning values)")]
    [Tooltip("Coins for the first hired Worker.")]
    [SerializeField, Min(0)] private int workerHireBaseCost = ResortSession.DefaultWorkerHireBaseCost;
    [Tooltip("Each hired Worker makes the next one this many Coins more expensive.")]
    [SerializeField, Min(0)] private int workerHireCostStep = ResortSession.DefaultWorkerHireCostStep;

    [Header("Managers and Specialists (tuning values)")]
    [Tooltip("Coins for one Manager.")]
    [SerializeField, Min(0)] private int managerHireCost = StaffCatalog.DefaultManagerHireCost;
    [Tooltip("How much faster a building serves guests with its Manager, in percent.")]
    [SerializeField, Range(0, 200)] private int managerSpeedBonusPercent = StaffCatalog.DefaultManagerSpeedBonusPercent;
    [Tooltip("Coins for one Specialist (Butler, Captain).")]
    [SerializeField, Min(0)] private int specialistHireCost = StaffCatalog.DefaultSpecialistHireCost;

    public int StartingCoins => startingCoins;
    public int StartingEnergy => startingEnergy;
    public int StartingResortValue => startingResortValue;
    public int WorkerCapPercent => workerCapPercent;
    public int StartingReputation => startingReputation;
    public int StartingGems => startingGems;
    public int StartingMaterials => startingMaterials;
    public int WorkerHireBaseCost => workerHireBaseCost;
    public int WorkerHireCostStep => workerHireCostStep;
    public int ManagerHireCost => managerHireCost;
    public int ManagerSpeedBonusPercent => managerSpeedBonusPercent;
    public int SpecialistHireCost => specialistHireCost;

    // Used by automated tests; does not touch an asset on disk.
    public void SetForTesting(int coins, int energy, int value, int reputation,
        int gems, int materials)
    {
        startingCoins = coins;
        startingEnergy = energy;
        startingResortValue = value;
        startingReputation = reputation;
        startingGems = gems;
        startingMaterials = materials;
    }
}
