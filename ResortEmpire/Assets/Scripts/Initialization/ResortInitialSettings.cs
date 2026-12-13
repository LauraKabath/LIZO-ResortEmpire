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

    public int StartingCoins => startingCoins;
    public int StartingEnergy => startingEnergy;
    public int StartingResortValue => startingResortValue;
    public int WorkerCapPercent => workerCapPercent;
    public int StartingReputation => startingReputation;
    public int StartingGems => startingGems;
    public int StartingMaterials => startingMaterials;
    public int WorkerHireBaseCost => workerHireBaseCost;
    public int WorkerHireCostStep => workerHireCostStep;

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
