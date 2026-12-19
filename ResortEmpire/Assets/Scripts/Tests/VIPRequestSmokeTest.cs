using System;
using System.IO;
using System.Linq;
using UnityEngine;

public sealed class VIPRequestSmokeTest : MonoBehaviour
{
    private void Start() => RunTests();

    [ContextMenu("Run VIP Request Tests")]
    public void RunTests()
    {
        int passed = 0, failed = 0;
        string folder = Path.Combine(Path.GetTempPath(), "ResortEmpire-VIPRequests-" + Guid.NewGuid().ToString("N"));
        try
        {
            TextAsset asset = Resources.Load<TextAsset>("VIPGuests");
            if (asset == null) throw new InvalidOperationException("VIPGuests.json not found.");
            VIPCatalog catalog = JsonUtility.FromJson<VIPCatalog>(asset.text);
            catalog.Validate();

            ResortData resort = ResortData.CreatePrototypeStart(3700, 5, 0);
            var vip = new VIPService(resort, catalog);
            var rules = new SaveRules { VIPCatalog = catalog };
            const string welcome = "blogger_welcome_tour";
            const string cuisine = "blogger_local_cuisine";
            const string island = "blogger_island_experience";
            const string bonus = "blogger_sunset_cocktail";
            const string spa = "wedding_couples_spa";
            const string pool = "investor_pool_experience";
            const string romantic = "wedding_romantic_welcome";
            VIPRequest Find(string id) => vip.GetRequests().Single(r => r.requestId == id);

            Check("Unknown and unaccepted requests have no readiness",
                vip.GetReadiness("unknown") == null && vip.GetReadiness(welcome) == null, ref passed, ref failed);

            Check("Accept creates three regular requests; bonus stays locked",
                vip.TryAccept("travel_blogger", 1, out _) && vip.GetRequests().Count == 3 &&
                vip.GetReadiness(bonus) == null && !vip.RefreshRequests(), ref passed, ref failed);
            Check("Free request is READY despite missing Manager",
                Find(welcome).state == VIPRequestState.READY &&
                vip.GetReadiness(welcome).MissingManagers.SequenceEqual(new[] { BuildingType.Reception }) &&
                vip.GetReadiness(welcome).HasMissingSoftRequirements, ref passed, ref failed);

            Check("Materials shortage is reported separately",
                Find(cuisine).state == VIPRequestState.MISSING &&
                vip.GetReadiness(cuisine).RequiredMaterials == 1 &&
                vip.GetReadiness(cuisine).AvailableMaterials == 0 &&
                vip.GetReadiness(cuisine).MissingMaterials == 1 &&
                !vip.GetReadiness(cuisine).HasEnoughMaterials, ref passed, ref failed);

            int coins = resort.coins, energy = resort.energy;
            int[] workers = resort.buildings.Select(b => b.assignedWorkerId).ToArray();
            int workerCount = resort.workers.Count;
            resort.materials = 1;
            Check("Increasing Materials switches MISSING to READY",
                vip.RefreshRequests() && Find(cuisine).state == VIPRequestState.READY &&
                Find(island).state == VIPRequestState.READY && vip.GetReadiness(cuisine).HasEnoughMaterials,
                ref passed, ref failed);
            Check("Readiness refresh is idempotent and consumes no resources or Worker slots",
                !vip.RefreshRequests() && resort.materials == 1 && resort.coins == coins &&
                resort.energy == energy && resort.workers.Count == workerCount &&
                resort.buildings.Select(b => b.assignedWorkerId).SequenceEqual(workers), ref passed, ref failed);

            resort.managers.Add(BuildingType.Reception);
            Check("Hiring Manager removes a soft gap without changing READY",
                !vip.RefreshRequests() && Find(welcome).state == VIPRequestState.READY &&
                !vip.GetReadiness(welcome).HasMissingSoftRequirements, ref passed, ref failed);
            Check("Missing Specialist does not block READY",
                Find(island).state == VIPRequestState.READY &&
                vip.GetReadiness(island).MissingSpecialists.SequenceEqual(new[] { SpecialistType.Captain }),
                ref passed, ref failed);
            resort.specialists.Add(SpecialistType.Captain);
            Check("Hiring Specialist removes the independent soft gap",
                !vip.RefreshRequests() && !vip.GetReadiness(island).HasMissingSoftRequirements,
                ref passed, ref failed);

            resort.materials = 0;
            Check("Spending Materials elsewhere switches READY back to MISSING",
                vip.RefreshRequests() && Find(cuisine).state == VIPRequestState.MISSING &&
                Find(island).state == VIPRequestState.MISSING && Find(welcome).state == VIPRequestState.READY,
                ref passed, ref failed);

            Find(welcome).state = VIPRequestState.COMPLETED;
            Find(island).state = VIPRequestState.IN_PROGRESS;
            Check("Refresh preserves IN_PROGRESS and COMPLETED states",
                !vip.RefreshRequests() && Find(welcome).state == VIPRequestState.COMPLETED &&
                Find(island).state == VIPRequestState.IN_PROGRESS, ref passed, ref failed);
            Find(cuisine).state = VIPRequestState.COMPLETED;
            Check("Two completed regular requests do not unlock bonus",
                !vip.RefreshRequests() && vip.GetReadiness(bonus) == null && vip.GetRequests().Count == 3,
                ref passed, ref failed);
            var premature = JsonUtility.FromJson<ResortData>(JsonUtility.ToJson(resort));
            premature.vip.requests.Add(new VIPRequest { requestId = bonus, state = VIPRequestState.MISSING });
            Check("SaveValidator rejects premature bonus",
                SaveValidator.Validate(new GameSaveData { resort = premature }, rules) != null,
                ref passed, ref failed);

            Find(island).state = VIPRequestState.COMPLETED;
            Check("All three completed requests unlock one bonus with current Materials state",
                vip.RefreshRequests() && vip.GetRequests().Count == 4 &&
                Find(bonus).state == VIPRequestState.MISSING && vip.GetReadiness(bonus) != null,
                ref passed, ref failed);
            Check("Repeated refresh never duplicates bonus",
                !vip.RefreshRequests() && vip.GetRequests().Count == 4, ref passed, ref failed);
            resort.materials = 2;
            Check("Bonus becomes READY when Materials are available",
                vip.RefreshRequests() && Find(bonus).state == VIPRequestState.READY, ref passed, ref failed);

            Check("Other VIP guests remain independent",
                vip.TryAccept("wedding_couple", 3, out _) &&
                vip.TryAccept("investor", 5, out _) && vip.GetRequests().Count == 10 &&
                vip.GetReadiness("wedding_sunset_cruise") == null &&
                vip.GetReadiness("investor_investment_reception") == null, ref passed, ref failed);

            Check("Pool ownership and Pool Manager are distinct soft conditions",
                Find(pool).state == VIPRequestState.READY &&
                vip.GetReadiness(pool).MissingBuildings.SequenceEqual(new[] { BuildingType.Pool }) &&
                vip.GetReadiness(pool).MissingManagers.SequenceEqual(new[] { BuildingType.Pool }),
                ref passed, ref failed);
            resort.GetBuilding(BuildingType.Pool).owned = true;
            Check("Purchasing Pool clears only the building gap",
                vip.GetReadiness(pool).MissingBuildings.Count == 0 &&
                vip.GetReadiness(pool).MissingManagers.Count == 1 &&
                Find(pool).state == VIPRequestState.READY, ref passed, ref failed);
            resort.GetBuilding(BuildingType.Pool).owned = false;

            Check("Butler requirement is independent of hired Reception Manager",
                vip.GetReadiness(romantic).MissingManagers.Count == 0 &&
                vip.GetReadiness(romantic).MissingSpecialists.SequenceEqual(new[] { SpecialistType.Butler }),
                ref passed, ref failed);
            Check("Spa availability changes soft gap only, not request state",
                Find(spa).state == VIPRequestState.READY && vip.GetReadiness(spa).MissingSpa &&
                !vip.GetReadiness(spa, hasSpa: true).MissingSpa, ref passed, ref failed);

            resort.nextWaveNumber = 6;
            var save = new GameSaveData { resort = resort };
            Check("SaveValidator accepts completed regular requests with unlocked bonus",
                SaveValidator.Validate(save, rules) == null, ref passed, ref failed);
            var repository = new SaveRepository(new SaveFileStore(folder, "vip_requests.json"),
                json => JsonUtility.FromJson<GameSaveData>(json), data => JsonUtility.ToJson(data));
            repository.Save(save);
            SaveLoadResult loaded = repository.Load(rules, false);
            Check("SaveRepository round-trip preserves request progress and bonus",
                loaded.HasData && loaded.Status == SaveLoadStatus.Loaded &&
                loaded.Data.resort.vip.requests.Count == 10 &&
                loaded.Data.resort.vip.requests.Single(r => r.requestId == bonus).state == VIPRequestState.READY &&
                loaded.Data.resort.vip.requests.Count(r => r.state == VIPRequestState.COMPLETED) == 3,
                ref passed, ref failed);
            if (!loaded.HasData) throw new InvalidOperationException("Temporary save failed to load.");
            var restored = new VIPService(loaded.Data.resort, catalog);
            Check("Loaded readiness is stable",
                !restored.RefreshRequests() &&
                restored.GetReadiness(pool).MissingBuildings.Count == 1 &&
                restored.GetReadiness(welcome).MissingManagers.Count == 0, ref passed, ref failed);

            loaded.Data.resort.vip.requests.RemoveAll(r => r.requestId == bonus);
            Check("Missing earned bonus can be reconstructed on load",
                SaveValidator.Validate(loaded.Data, rules) == null && restored.RefreshRequests() &&
                restored.GetRequests().Count == 10 && !restored.RefreshRequests(), ref passed, ref failed);
        }
        catch (Exception exception)
        {
            failed++;
            Debug.LogException(exception, this);
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Debug.Log($"VIP Request Results: {passed} PASSED, {failed} FAILED", this);
        }
    }

    private void Check(string name, bool condition, ref int passed, ref int failed)
    {
        if (condition) { passed++; Debug.Log("[PASS] " + name, this); }
        else { failed++; Debug.LogError("[FAIL] " + name, this); }
    }
}
