using System;
using System.Reflection;
using UnityEngine;

/// Run from component context menu outside Play Mode.
/// Materials: one shared resource that Lv4 and Lv5 upgrades take on top of Coins,
/// that VIP requests will spend later, and that waves rated 4* or better give.
/// The real buildings stop at Lv3 fro now, so the checks use a test-only building with five levels.
public sealed class MaterialsSmokeTest : MonoBehaviour
{
    [ContextMenu("Materials/Run Materials Tests")]
    public void RunTests()
    {
        int passed = 0, failed = 0;
        BuildingDefinition prototypeDefinition = ScriptableObject.CreateInstance<BuildingDefinition>();
        BuildingDefinition fiveLevels = CreateFiveLevelDefinition();
        try
        {
            Check("Prototype levels need no Materials",
                prototypeDefinition.GetCostMaterials(1) == 0 && prototypeDefinition.GetCostMaterials(2) == 0 &&
                prototypeDefinition.GetCostMaterials(3) == 0, ref passed, ref failed);
            Check("Only Lv4 and Lv5 need Materials",
                fiveLevels.GetCostMaterials(2) == 0 && fiveLevels.GetCostMaterials(3) == 0 &&
                fiveLevels.GetCostMaterials(4) == 3 && fiveLevels.GetCostMaterials(5) == 5,
                ref passed, ref failed);

            Check("Lv1 -> Lv2 takes only Coins", () =>
            {
                ResortData data = NewData(1, 2000, 0);
                bool upgraded = new ResortSession(data).TryUpgradeBuilding(fiveLevels, out _);
                return upgraded && data.coins == 1500 && data.materials == 0 && Reception(data).level == 2;
            }, ref passed, ref failed);

            Check("Lv3 -> Lv4 takes Coins and Materials", () =>
            {
                ResortData data = NewData(3, 3000, 5);
                bool upgraded = new ResortSession(data).TryUpgradeBuilding(fiveLevels, out string error);
                return upgraded && error == null && data.coins == 500 && data.materials == 2 &&
                       Reception(data).level == 4;
            }, ref passed, ref failed);

            Check("Lv4 -> Lv5 takes Coins and Materials", () =>
            {
                ResortData data = NewData(4, 5000, 5);
                bool upgraded = new ResortSession(data).TryUpgradeBuilding(fiveLevels, out _);
                return upgraded && data.coins == 0 && data.materials == 0 && Reception(data).level == 5;
            }, ref passed, ref failed);

            Check("Too few Materials: blocked and nothing changes", () =>
            {
                ResortData data = NewData(3, 3000, 2);
                var session = new ResortSession(data);
                bool upgraded = session.TryUpgradeBuilding(fiveLevels, out string error);
                return !upgraded && error == "Not enough Materials." &&
                       session.GetUpgradeBlockReason(fiveLevels) == "Not enough Materials." &&
                       data.coins == 3000 && data.materials == 2 && Reception(data).level == 3;
            }, ref passed, ref failed);

            Check("Too few Coins: blocked and nothing changes", () =>
            {
                ResortData data = NewData(3, 100, 10);
                bool upgraded = new ResortSession(data).TryUpgradeBuilding(fiveLevels, out string error);
                return !upgraded && error == "Not enough Coins." && data.coins == 100 && data.materials == 10 &&
                       Reception(data).level == 3;
            }, ref passed, ref failed);

            Check("Too few of both: blocked and nothing changes", () =>
            {
                ResortData data = NewData(3, 100, 0);
                bool upgraded = new ResortSession(data).TryUpgradeBuilding(fiveLevels, out string error);
                return !upgraded && error == "Not enough Coins and Materials." && data.coins == 100 &&
                       data.materials == 0 && Reception(data).level == 3;
            }, ref passed, ref failed);

            Check("During a wave the upgrade is blocked and nothing changes", () =>
            {
                ResortData data = NewData(3, 3000, 5);
                var session = new ResortSession(data);
                session.TryStartWave();
                bool upgraded = session.TryUpgradeBuilding(fiveLevels, out _);
                return !upgraded && data.coins == 3000 && data.materials == 5 && Reception(data).level == 3;
            }, ref passed, ref failed);

            Check("Maximum level blocks further upgrades and keeps Materials", () =>
            {
                ResortData data = NewData(5, 10000, 10);
                bool upgraded = new ResortSession(data).TryUpgradeBuilding(fiveLevels, out string error);
                return !upgraded && error == "This building is already at maximum level." &&
                       data.coins == 10000 && data.materials == 10;
            }, ref passed, ref failed);

            Check("Missing Materials are counted correctly", () =>
            {
                var session = new ResortSession(NewData(1, 0, 2));
                return session.GetMissingMaterials(5) == 3 && session.GetMissingMaterials(2) == 0 &&
                       session.GetMissingMaterials(1) == 0 && session.GetMissingMaterials(0) == 0;
            }, ref passed, ref failed);

            Check("Spending Materials takes the amount", () =>
            {
                ResortData data = NewData(1, 0, 5);
                bool spent = new ResortSession(data).TrySpendMaterials(2, out string error);
                return spent && error == null && data.materials == 3;
            }, ref passed, ref failed);

            Check("Spending more than the player has fails and changes nothing", () =>
            {
                ResortData data = NewData(1, 0, 2);
                bool spent = new ResortSession(data).TrySpendMaterials(3, out string error);
                return !spent && error == "Not enough Materials." && data.materials == 2;
            }, ref passed, ref failed);

            Check("A negative amount fails and changes nothing", () =>
            {
                ResortData data = NewData(1, 0, 2);
                bool spent = new ResortSession(data).TrySpendMaterials(-1, out string error);
                return !spent && error == "Invalid Materials amount." && data.materials == 2;
            }, ref passed, ref failed);

            Check("Spending exactly all Materials leaves 0", () =>
            {
                ResortData data = NewData(1, 0, 4);
                return new ResortSession(data).TrySpendMaterials(4, out _) && data.materials == 0;
            }, ref passed, ref failed);

            Check("Save round-trip keeps Materials", () =>
            {
                ResortData data = NewData(4, 0, 7);
                ResortData restored = JsonUtility.FromJson<ResortData>(JsonUtility.ToJson(data));
                return restored.materials == 7 && Reception(restored).level == 4;
            }, ref passed, ref failed);

            // Wave rewards: 4★ = 1, 5★ = 2, Perfect = 3, set in Waves.json (materialsByRating).
            Check("Waves below 4★ give no Materials", () =>
            {
                WaveRewardSettings settings = RewardSettings();
                return WaveRewardCalculator.GetMaterialsReward(settings, 1, false) == 0 &&
                       WaveRewardCalculator.GetMaterialsReward(settings, 2, false) == 0 &&
                       WaveRewardCalculator.GetMaterialsReward(settings, 3, false) == 0;
            }, ref passed, ref failed);

            Check("4★ gives 1, 5★ gives 2, Perfect gives 3 Materials", () =>
            {
                WaveRewardSettings settings = RewardSettings();
                return WaveRewardCalculator.GetMaterialsReward(settings, 4, false) == 1 &&
                       WaveRewardCalculator.GetMaterialsReward(settings, 5, false) == 2 &&
                       WaveRewardCalculator.GetMaterialsReward(settings, 5, true) == 3;
            }, ref passed, ref failed);

            Check("A perfect wave's reward includes 3 Materials", () =>
            {
                WaveData wave = MakeCompletedWave();
                WaveRewardResult reward = WaveRewardCalculator.Calculate(wave,
                    WaveEvaluator.Evaluate(wave, new WaveEvaluationSettings()), RewardSettings());
                return reward.IsPerfect && reward.Materials == 3;
            }, ref passed, ref failed);

            Check("Without materialsByRating a wave gives no Materials", () =>
            {
                WaveRewardSettings settings = RewardSettings();
                settings.materialsByRating = null;
                settings.Validate();
                WaveData wave = MakeCompletedWave();
                WaveRewardResult reward = WaveRewardCalculator.Calculate(wave,
                    WaveEvaluator.Evaluate(wave, new WaveEvaluationSettings()), settings);
                return reward.Materials == 0;
            }, ref passed, ref failed);

            Check("A wrong materialsByRating list is rejected", () =>
            {
                WaveRewardSettings settings = RewardSettings();
                settings.materialsByRating = new[] { 0, 0, 1, 2, 3 };
                try { settings.Validate(); return false; }
                catch (ArgumentException) { }
                settings.materialsByRating = new[] { 0, 0, 0, -1, 2, 3 };
                try { settings.Validate(); return false; }
                catch (ArgumentException) { return true; }
            }, ref passed, ref failed);

            Check("Waves.json gives 0/0/0/1/2/3 Materials", () =>
            {
                TextAsset file = Resources.Load<TextAsset>("Waves");
                if (file == null) return false;
                WaveCatalog catalog = JsonUtility.FromJson<WaveCatalog>(file.text);
                int[] values = catalog.rewards.materialsByRating;
                return values != null && values.Length == 6 && values[0] == 0 && values[1] == 0 &&
                       values[2] == 0 && values[3] == 1 && values[4] == 2 && values[5] == 3;
            }, ref passed, ref failed);
        }
        catch (Exception exception)
        {
            failed++;
            Debug.LogError("[Materials] Unexpected test exception: " + exception);
        }
        finally
        {
            DestroyDefinition(prototypeDefinition);
            DestroyDefinition(fiveLevels);
        }
        Debug.Log($"[Materials] FINAL: {passed} PASSED, {failed} FAILED");
    }

    private static ResortData NewData(int receptionLevel, int coins, int materials)
    {
        ResortData data = ResortData.CreatePrototypeStart(coins, 5, 0);
        data.materials = materials;
        Reception(data).level = receptionLevel;
        return data;
    }

    private static BuildingData Reception(ResortData data) => data.GetBuilding(BuildingType.Reception);

    private static WaveRewardSettings RewardSettings() => new WaveRewardSettings
    {
        coinsPerNeedUnit = 16,
        coinMultipliersByRating = new[] { .4f, .6f, .8f, 1f, 1.2f, 1.3f },
        energyByStars = new[] { 0, 1, 2, 3, 5 },
        materialsByRating = new[] { 0, 0, 0, 1, 2, 3 },
        resortValueGain = 0
    };

    // Every guest served right away, so the wave ends Perfect.
    private static WaveData MakeCompletedWave()
    {
        var wave = new WaveData { waveNumber = 1, isComplete = true };
        var need = new WaveNeedData { need = NeedType.Rooms, demandTotal = 8, filled = 8 };
        for (int i = 0; i < 8; i++)
            need.completedUnits.Add(new NeedUnit { arrivedAtSeconds = 0, seatedAtSeconds = 0, completedAtSeconds = 12 });
        wave.needs.Add(need);
        return wave;
    }

    private static BuildingDefinition CreateFiveLevelDefinition()
    {
        BuildingDefinition definition = ScriptableObject.CreateInstance<BuildingDefinition>();
        var levels = new[]
        {
            new BuildingDefinition.LevelConfig { capacity = 3, workerSlots = 1, costCoins = 0 },
            new BuildingDefinition.LevelConfig { capacity = 5, workerSlots = 1, costCoins = 500 },
            new BuildingDefinition.LevelConfig { capacity = 7, workerSlots = 1, costCoins = 1200 },
            new BuildingDefinition.LevelConfig { capacity = 7, workerSlots = 2, costCoins = 2500, costMaterials = 3 },
            new BuildingDefinition.LevelConfig { capacity = 10, workerSlots = 3, costCoins = 5000, costMaterials = 5 }
        };
        typeof(BuildingDefinition)
            .GetField("type", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(definition, BuildingType.Reception);
        typeof(BuildingDefinition)
            .GetField("levels", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(definition, levels);
        return definition;
    }

    private static void DestroyDefinition(BuildingDefinition definition)
    {
        if (definition == null) return;
        if (Application.isPlaying) Destroy(definition); else DestroyImmediate(definition);
    }

    private static void Check(string name, Func<bool> test, ref int passed, ref int failed)
    {
        bool ok;
        try
        {
            ok = test();
        }
        catch (Exception exception)
        {
            Debug.LogError($"[FAIL] {name}: {exception}");
            failed++;
            return;
        }
        Check(name, ok, ref passed, ref failed);
    }

    private static void Check(string name, bool ok, ref int passed, ref int failed)
    {
        if (ok) { passed++; Debug.Log("[PASS] " + name); }
        else { failed++; Debug.LogError("[FAIL] " + name); }
    }
}
