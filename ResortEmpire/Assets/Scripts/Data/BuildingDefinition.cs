using System;
using UnityEngine;

// Designer-editable static configuration. Store assets in Assets/Resources/Buildings if needed later.
[CreateAssetMenu(fileName = "BuildingDefinition", menuName = "Resort Empire/Building Definition")]
public sealed class BuildingDefinition : ScriptableObject
{
    // Three, as in the build document: every extra Worker also adds an icon next to the building.
    public const int MaxWorkerSlots = 3;
    public const float DefaultSecondWorkerSpeed = 0.5f;
    public const float DefaultThirdWorkerSpeed = 0.25f;

    [Serializable]
    public sealed class LevelConfig
    {
        [Min(1)] public int capacity = 3;
        [Range(1, MaxWorkerSlots)] public int workerSlots = 1;
        [Min(0)] public int costCoins;
        [Min(0)] public int costMaterials; // only Lv4 and Lv5 need Materials
        // Percentage points added to the satisfaction of every guest need served by this building.
        [Range(0f, 100f)] public float qualityBonus;
        // Used when BuildingLevelVisuals has no sprite of its own for this level (Lv4 and Lv5).
        public Sprite sprite;
    }

    [SerializeField] private BuildingType type;
    [SerializeField] private string displayName;
    [SerializeField] private NeedType servicedNeed;
    [SerializeField] private Sprite constructionSiteSprite;
    [SerializeField, Min(0.01f)] private float serviceTimeSeconds = 12f;
    [SerializeField, Range(0.01f, 1f)] private float utilizationWithoutWorker = 0.33f;
    [Tooltip("Speed added by the second Worker. 0.5 = two Workers serve at 150 %.")]
    [SerializeField, Range(0f, 1f)] private float secondWorkerSpeed = DefaultSecondWorkerSpeed;
    [Tooltip("Speed added by the third Worker. 0.25 = three Workers serve at 175 %. Keep it below the second one.")]
    [SerializeField, Range(0f, 1f)] private float thirdWorkerSpeed = DefaultThirdWorkerSpeed;
    [SerializeField] private LevelConfig[] levels =
    {
        new LevelConfig { capacity = 3, workerSlots = 1 },
        new LevelConfig { capacity = 5, workerSlots = 1, costCoins = 500 },
        new LevelConfig { capacity = 7, workerSlots = 1, costCoins = 1200 },
        new LevelConfig { capacity = 7, workerSlots = 2, costCoins = 2500, costMaterials = 3, qualityBonus = 5f },
        new LevelConfig { capacity = 10, workerSlots = 3, costCoins = 5000, costMaterials = 5, qualityBonus = 10f }
    };

    public BuildingType Type => type;
    public bool IsSpa => type == BuildingType.Spa;
    public string DisplayName => displayName;
    public NeedType ServicedNeed => servicedNeed;
    public Sprite ConstructionSiteSprite => constructionSiteSprite;
    public float ServiceTimeSeconds => serviceTimeSeconds;
    public float UtilizationWithoutWorker => utilizationWithoutWorker;
    public float SecondWorkerSpeed => secondWorkerSpeed;
    public float ThirdWorkerSpeed => thirdWorkerSpeed;
    public int MaxLevel => levels == null ? 0 : levels.Length;

    public int GetCapacity(int level) => GetLevel(level).capacity;
    public int GetWorkerSlots(int level) => GetLevel(level).workerSlots;
    // Lv1 is the purchase price. Later levels store the price to upgrade to that level.
    public int GetCostCoins(int level) => GetLevel(level).costCoins;
    // Materials needed to upgrade to that level, on top of the Coins.
    public int GetCostMaterials(int level) => GetLevel(level).costMaterials;
    public float GetQualityBonus(int level) => GetLevel(level).qualityBonus;
    public Sprite GetSprite(int level) => GetLevel(level).sprite;

    private LevelConfig GetLevel(int level)
    {
        if (levels == null || level < 1 || level > levels.Length || levels[level - 1] == null)
            throw new ArgumentOutOfRangeException(nameof(level),
                $"Invalid level {level} for building {name}.");
        return levels[level - 1];
    }

    private void OnValidate()
    {
        if (levels == null) return;
        foreach (LevelConfig config in levels)
        {
            if (config == null) continue;
            config.capacity = Mathf.Max(1, config.capacity);
            config.workerSlots = Mathf.Clamp(config.workerSlots, 1, MaxWorkerSlots);
        }
    }
}
