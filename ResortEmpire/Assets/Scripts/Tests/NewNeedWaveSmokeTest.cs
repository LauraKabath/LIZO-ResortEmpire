using System;
using System.Linq;
using UnityEngine;

/// Run from component context menu outside Play Mode. Uses the real Waves.json.
/// The first wave after buying the Pool or the Bungalows, for every wave they can be bought after.
public sealed class NewNeedWaveSmokeTest : MonoBehaviour
{
    private static readonly NeedType[] StartNeeds = { NeedType.Rooms, NeedType.Food, NeedType.Drinks };

    [ContextMenu("New Need Wave/Run New Need Wave Tests")]
    public void RunTests()
    {
        int passed = 0, failed = 0;
        WaveCatalog catalog = JsonUtility.FromJson<WaveCatalog>(Resources.Load<TextAsset>("Waves").text);
        catalog.Validate();
        int lastWave = catalog.waves.Max(wave => wave.waveNumber);

        for (int wave = 2; wave <= lastWave; wave++)
        {
            CheckFirstWave(catalog, wave, NeedType.Relax, StartNeeds, ref passed, ref failed);
            CheckFirstWave(catalog, wave, NeedType.OceanView, StartNeeds.Append(NeedType.Relax).ToArray(),
                ref passed, ref failed);
        }

        WaveDefinition pool4 = catalog.GetWaveWithNewNeeds(4, new[] { NeedType.Relax }, StartNeeds);
        WaveDefinition bungalows7 = catalog.GetWaveWithNewNeeds(7, new[] { NeedType.OceanView },
            StartNeeds.Append(NeedType.Relax).ToArray());
        Check("The usual first waves match the build document (Waves 4 and 7)",
            (pool4.rooms, pool4.drinks, pool4.food, pool4.relax) == (16, 18, 14, 8) &&
            (bungalows7.rooms, bungalows7.drinks, bungalows7.food, bungalows7.relax, bungalows7.oceanView) == (25, 28, 22, 20, 10),
            ref passed, ref failed);

        // The calm waves are worked out at the purchase, so the table itself never pauses.
        Check("Every need in Waves.json grows every wave",
            Enumerable.Range(2, lastWave - 1).All(wave => Enum.GetValues(typeof(NeedType)).Cast<NeedType>()
                .All(need => catalog.GetWave(wave).GetDemand(need) > catalog.GetWave(wave - 1).GetDemand(need))),
            ref passed, ref failed);

        // The flag that remembers a building's first wave.
        ResortData resort = ResortData.CreatePrototypeStart(0, 0, 0);
        var session = new ResortSession(resort);
        resort.nextWaveNumber = 5;
        BuildingData pool = resort.GetBuilding(BuildingType.Pool);
        pool.owned = true;
        pool.firstWavePending = true;
        WaveDefinition first = session.GetUpcomingWave(catalog, NeedOf);
        Check("The first wave with a new Pool is the calm one", first.rooms == catalog.GetWave(4).rooms, ref passed, ref failed);
        ResortData loaded = JsonUtility.FromJson<ResortData>(JsonUtility.ToJson(resort));
        Check("Saving and loading keeps it calm",
            new ResortSession(loaded).GetUpcomingWave(catalog, NeedOf).rooms == first.rooms, ref passed, ref failed);
        session.MarkFirstWavesFinished();
        Check("Later waves follow Waves.json again",
            ReferenceEquals(session.GetUpcomingWave(catalog, NeedOf), catalog.GetWave(5)), ref passed, ref failed);

        Debug.Log($"[New Need Wave] FINAL: {passed} PASSED, {failed} FAILED");
    }

    private static void CheckFirstWave(WaveCatalog catalog, int waveNumber, NeedType newNeed, NeedType[] others,
        ref int passed, ref int failed)
    {
        WaveDefinition previous = catalog.GetWave(waveNumber - 1);
        int authored = catalog.GetWave(waveNumber).rooms;
        WaveDefinition wave = catalog.GetWaveWithNewNeeds(waveNumber, new[] { newNeed }, others);
        int demand = wave.GetDemand(newNeed);
        Check($"Wave {waveNumber}, new {newNeed} x{demand}: the others stay the same and are larger",
            demand > 0 && others.All(need => wave.GetDemand(need) == previous.GetDemand(need)) &&
            StartNeeds.All(need => demand < wave.GetDemand(need)) &&
            catalog.GetWave(waveNumber).rooms == authored, ref passed, ref failed);
    }

    private static NeedType NeedOf(BuildingType type)
    {
        switch (type)
        {
            case BuildingType.Reception: return NeedType.Rooms;
            case BuildingType.Restaurant: return NeedType.Food;
            case BuildingType.BeachBar: return NeedType.Drinks;
            case BuildingType.Pool: return NeedType.Relax;
            case BuildingType.Bungalows: return NeedType.OceanView;
            default: throw new ArgumentOutOfRangeException(nameof(type));
        }
    }

    private static void Check(string name, bool ok, ref int passed, ref int failed)
    {
        if (ok) { passed++; Debug.Log("[PASS] " + name); }
        else { failed++; Debug.LogError("[FAIL] " + name); }
    }
}
