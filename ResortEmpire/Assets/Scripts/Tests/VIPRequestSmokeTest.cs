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
            Find(welcome).qualityPercent = 100;
            Find(island).state = VIPRequestState.IN_PROGRESS;
            Find(island).remainingSeconds = 10f;
            Find(island).qualityPercent = 100;
            Check("Refresh preserves IN_PROGRESS and COMPLETED states",
                !vip.RefreshRequests() && Find(welcome).state == VIPRequestState.COMPLETED &&
                Find(island).state == VIPRequestState.IN_PROGRESS, ref passed, ref failed);
            Find(cuisine).state = VIPRequestState.COMPLETED;
            Find(cuisine).qualityPercent = 75;
            Check("Two completed regular requests do not unlock bonus",
                !vip.RefreshRequests() && vip.GetReadiness(bonus) == null && vip.GetRequests().Count == 3,
                ref passed, ref failed);
            var premature = JsonUtility.FromJson<ResortData>(JsonUtility.ToJson(resort));
            premature.vip.requests.Add(new VIPRequest { requestId = bonus, state = VIPRequestState.MISSING });
            Check("SaveValidator rejects premature bonus",
                SaveValidator.Validate(new GameSaveData { resort = premature }, rules) != null,
                ref passed, ref failed);

            Find(island).state = VIPRequestState.COMPLETED;
            Find(island).remainingSeconds = 0f;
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

            // Separate scenario for the targeted FIX purchase and persistent resource changes.
            ResortData fixResort = ResortData.CreatePrototypeStart(3700, 5, 0);
            var fix = new VIPService(fixResort, catalog);
            int unitCost = VIPService.DefaultMaterialCoinCost;
            Check("FIX rejects unknown and unaccepted requests",
                !fix.TryFixMaterials("unknown", out _) && !fix.TryFixMaterials(cuisine, out _) &&
                fixResort.coins == 3700 && fixResort.materials == 0, ref passed, ref failed);
            Check("Accept creates missing requests for FIX", fix.TryAccept("travel_blogger", 1, out _),
                ref passed, ref failed);
            Check("FIX rejects READY and locked bonus requests",
                !fix.TryFixMaterials(welcome, out _) && !fix.TryFixMaterials(bonus, out _) &&
                fixResort.coins == 3700 && fixResort.materials == 0, ref passed, ref failed);
            fixResort.coins = unitCost - 1;
            Check("FIX reports insufficient Coins and changes nothing",
                fix.GetReadiness(cuisine).MissingCoinsForFix == 1 &&
                !fix.GetReadiness(cuisine).CanFixMaterials &&
                !fix.TryFixMaterials(cuisine, out _) && fixResort.coins == unitCost - 1 &&
                fixResort.materials == 0 &&
                fix.GetRequests().Single(r => r.requestId == cuisine).state == VIPRequestState.MISSING,
                ref passed, ref failed);
            fixResort.coins = unitCost;
            Check("FIX buys only the missing Material, updates shared readiness, costs no Energy",
                fix.GetReadiness(cuisine).FixCoinCost == unitCost && fix.TryFixMaterials(cuisine, out _) &&
                fixResort.coins == 0 && fixResort.materials == 1 && fixResort.energy == 5 &&
                fix.GetRequests().Single(r => r.requestId == cuisine).state == VIPRequestState.READY &&
                fix.GetRequests().Single(r => r.requestId == island).state == VIPRequestState.READY &&
                fix.GetReadiness(cuisine).HasMissingSoftRequirements, ref passed, ref failed);
            Check("Repeated FIX cannot purchase again",
                !fix.TryFixMaterials(cuisine, out _) && fixResort.coins == 0 && fixResort.materials == 1,
                ref passed, ref failed);
            fixResort.nextWaveNumber = 2;
            repository.Save(new GameSaveData { resort = fixResort });
            SaveLoadResult fixLoaded = repository.Load(rules, false);
            Check("Save/Load preserves FIX resources and READY state",
                fixLoaded.HasData && fixLoaded.Data.resort.coins == 0 &&
                fixLoaded.Data.resort.materials == 1 &&
                fixLoaded.Data.resort.vip.requests.Single(r => r.requestId == cuisine).state == VIPRequestState.READY,
                ref passed, ref failed);
            fixResort.materials = 0;
            fix.RefreshRequests();
            fixResort.coins = unitCost;
            fix.GetRequests().Single(r => r.requestId == cuisine).state = VIPRequestState.IN_PROGRESS;
            fix.GetRequests().Single(r => r.requestId == cuisine).remainingSeconds = 10f;
            fix.GetRequests().Single(r => r.requestId == cuisine).qualityPercent = 75;
            fix.GetRequests().Single(r => r.requestId == island).state = VIPRequestState.COMPLETED;
            fix.GetRequests().Single(r => r.requestId == island).qualityPercent = 75;
            Check("FIX rejects running and completed requests",
                !fix.TryFixMaterials(cuisine, out _) && !fix.TryFixMaterials(island, out _) &&
                fixResort.materials == 0 && fixResort.coins == unitCost, ref passed, ref failed);

            // A two-Material request with one already in stock buys exactly one.
            var multiGuest = catalog.guests.First(g => g.requests.Any(r => !r.isBonus && r.requiredMaterials == 2));
            var multiRequest = multiGuest.requests.First(r => !r.isBonus && r.requiredMaterials == 2);
            var multiResort = ResortData.CreatePrototypeStart(3700, 5, 0);
            multiResort.materials = 1;
            var multi = new VIPService(multiResort, catalog, 125);
            Check("FIX uses configured cost and buys only the shortage of a multi-Material request",
                multi.TryAccept(multiGuest.id, 100, out _) &&
                multi.GetReadiness(multiRequest.id).FixCoinCost == 125 &&
                multi.TryFixMaterials(multiRequest.id, out _) && multiResort.coins == 3575 &&
                multiResort.materials == 2, ref passed, ref failed);

            // Execution scenario: independent timers, cost, quality, persistence and bonus.
            var runResort = ResortData.CreatePrototypeStart(3700, 5, 0);
            var run = new VIPService(runResort, catalog);
            runResort.nextWaveNumber = 2;
            runResort.materials = 1;
            Check("Execution accepts the first guest", run.TryAccept("travel_blogger", 1, out _),
                ref passed, ref failed);
            VIPRequest Run(string id) => run.GetRequests().Single(r => r.requestId == id);
            Check("Unknown, locked bonus and invalid duration cannot start",
                !run.TryStartRequest("unknown", 15f, false, out _) &&
                !run.TryStartRequest(bonus, 15f, false, out _) &&
                !run.TryStartRequest(welcome, float.NaN, false, out _) &&
                runResort.materials == 1, ref passed, ref failed);
            runResort.managers.Add(BuildingType.Reception);
            Check("Fully prepared free request starts at 100% without Energy",
                run.TryStartRequest(welcome, 15f, false, out _) &&
                Run(welcome).state == VIPRequestState.IN_PROGRESS &&
                Run(welcome).qualityPercent == 100 && Run(welcome).remainingSeconds == 15f &&
                runResort.materials == 1 && runResort.energy == 5 && runResort.coins == 3700,
                ref passed, ref failed);
            Check("Second request starts in parallel and consumes Materials once",
                run.TryStartRequest(cuisine, 15f, false, out _) &&
                Run(cuisine).qualityPercent == 75 &&
                Run(cuisine).state == VIPRequestState.IN_PROGRESS && runResort.materials == 0 &&
                Run(island).state == VIPRequestState.MISSING, ref passed, ref failed);
            Check("Repeated START and MISSING request cannot spend Materials again",
                !run.TryStartRequest(cuisine, 15f, false, out _) &&
                !run.TryStartRequest(island, 15f, false, out _) && runResort.materials == 0,
                ref passed, ref failed);
            runResort.managers.Add(BuildingType.Restaurant);
            Check("Timer advances both requests and keeps start-time quality",
                !run.TickRequests(5f) && Run(welcome).remainingSeconds == 10f &&
                Run(cuisine).remainingSeconds == 10f && Run(cuisine).qualityPercent == 75 &&
                run.HasRunningRequests, ref passed, ref failed);
            Check("Zero or invalid time cannot advance requests",
                !run.TickRequests(0f) && !run.TickRequests(float.PositiveInfinity) &&
                Run(cuisine).remainingSeconds == 10f, ref passed, ref failed);

            repository.Save(new GameSaveData { resort = runResort });
            SaveLoadResult runningSave = repository.Load(rules, false);
            Check("Save/Load retains countdown, quality and already spent Materials",
                runningSave.Status == SaveLoadStatus.Loaded && runningSave.HasData &&
                runningSave.Data.resort.materials == 0 &&
                runningSave.Data.resort.vip.requests.Single(r => r.requestId == cuisine).remainingSeconds == 10f &&
                runningSave.Data.resort.vip.requests.Single(r => r.requestId == cuisine).qualityPercent == 75,
                ref passed, ref failed);
            if (!runningSave.HasData) throw new InvalidOperationException("Running save failed to load.");
            runResort = runningSave.Data.resort;
            run = new VIPService(runResort, catalog);
            var broken = JsonUtility.FromJson<ResortData>(JsonUtility.ToJson(runResort));
            broken.vip.requests.Single(r => r.requestId == cuisine).remainingSeconds = -1f;
            Check("Save rejects invalid execution time",
                SaveValidator.Validate(new GameSaveData { resort = broken }, rules) != null,
                ref passed, ref failed);
            Check("Resume completes both requests without consuming additional resources",
                run.TickRequests(10f) && Run(welcome).state == VIPRequestState.COMPLETED &&
                Run(cuisine).state == VIPRequestState.COMPLETED && Run(cuisine).remainingSeconds == 0f &&
                !run.HasRunningRequests && runResort.materials == 0 && run.GetReadiness(bonus) == null,
                ref passed, ref failed);
            Check("Completed request cannot start again",
                !run.TryStartRequest(cuisine, 15f, false, out _) && !run.TickRequests(1f),
                ref passed, ref failed);
            Check("FIX then START completes third request without requiring Specialist",
                run.TryFixMaterials(island, out _) && run.TryStartRequest(island, 15f, false, out _) &&
                Run(island).qualityPercent == 75 && run.TickRequests(15f) &&
                Run(island).state == VIPRequestState.COMPLETED &&
                Run(bonus).state == VIPRequestState.MISSING && run.GetRequests().Count == 4,
                ref passed, ref failed);
            Check("Unlocked bonus can be fixed, started and completed once",
                run.TryFixMaterials(bonus, out _) && run.TryStartRequest(bonus, 15f, false, out _) &&
                run.TickRequests(15f) && Run(bonus).state == VIPRequestState.COMPLETED &&
                !run.TickRequests(15f) && run.GetRequests().Count == 4 &&
                runResort.energy == 5 && runResort.materials == 0 &&
                runResort.phase == ResortPhase.AWAITING_WAVE && runResort.nextWaveNumber == 2,
                ref passed, ref failed);
            Check("All completed results form a valid save",
                SaveValidator.Validate(new GameSaveData { resort = runResort }, rules) == null,
                ref passed, ref failed);

            var spaResort = ResortData.CreatePrototypeStart(3700, 5, 0);
            spaResort.materials = 1;
            var spaService = new VIPService(spaResort, catalog);
            Check("Missing Spa is a 60% cap, owned Spa allows 100%",
                spaService.TryAccept("wedding_couple", 3, out _) &&
                spaService.GetReadiness(spa).QualityCapPercent == 60 &&
                spaService.GetReadiness(spa, true).QualityCapPercent == 100 &&
                spaService.TryStartRequest(spa, 15f, false, out _) &&
                spaService.GetRequests().Single(r => r.requestId == spa).qualityPercent == 60,
                ref passed, ref failed);

            // Optional Energy modes: atomic paid START and separate speed boost.
            var energyResort = ResortData.CreatePrototypeStart(3700, 6, 0);
            energyResort.nextWaveNumber = 2;
            var energyService = new VIPService(energyResort, catalog);
            Check("Energy scenario accepts guest", energyService.TryAccept("travel_blogger", 1, out _),
                ref passed, ref failed);
            VIPRequest EnergyRequest(string id) => energyService.GetRequests().Single(r => r.requestId == id);
            Check("Missing Materials blocks paid START without spending Energy",
                !energyService.TryStartRequest(cuisine, 15f, false, true, out _) &&
                energyResort.energy == 6 && energyResort.materials == 0, ref passed, ref failed);
            energyResort.materials = 1;
            energyService.RefreshRequests();
            energyResort.energy = 2;
            Check("Insufficient Energy prevents BOOST but preserves READY and Materials",
                !energyService.GetReadiness(cuisine).CanQualityBoost &&
                !energyService.TryStartRequest(cuisine, 15f, false, true, out _) &&
                EnergyRequest(cuisine).state == VIPRequestState.READY &&
                energyResort.energy == 2 && energyResort.materials == 1, ref passed, ref failed);
            energyResort.energy = 6;
            energyResort.managers.Add(BuildingType.Reception);
            Check("Fully prepared request cannot waste Energy on a quality boost",
                !energyService.TryStartRequest(welcome, 15f, false, true, out _) &&
                energyResort.energy == 6 && EnergyRequest(welcome).state == VIPRequestState.READY,
                ref passed, ref failed);
            Check("BOOST adds 15 points at START and charges Energy and Materials once",
                energyService.GetReadiness(cuisine).BoostedQualityPercent == 90 &&
                energyService.GetReadiness(cuisine).CanQualityBoost &&
                energyService.TryStartRequest(cuisine, 15f, false, true, out _) &&
                EnergyRequest(cuisine).qualityBoostUsed && EnergyRequest(cuisine).qualityPercent == 90 &&
                EnergyRequest(cuisine).state == VIPRequestState.IN_PROGRESS &&
                energyResort.energy == 3 && energyResort.materials == 0, ref passed, ref failed);
            Check("BOOST cannot repeat and SPEED UP cannot act on READY",
                !energyService.TryStartRequest(cuisine, 15f, false, true, out _) &&
                !energyService.TrySpeedUpRequest(welcome, out _) && energyResort.energy == 3,
                ref passed, ref failed);
            energyService.TickRequests(5f);
            Check("SPEED UP halves remaining time and does not change quality",
                energyService.TrySpeedUpRequest(cuisine, out _) &&
                EnergyRequest(cuisine).remainingSeconds == 5f && EnergyRequest(cuisine).qualityPercent == 90 &&
                EnergyRequest(cuisine).speedUpUsed && energyResort.energy == 0, ref passed, ref failed);
            Check("Paid actions are independent and repeat speed-up cannot charge",
                !energyService.TrySpeedUpRequest(cuisine, out _) && energyResort.energy == 0 &&
                EnergyRequest(cuisine).remainingSeconds == 5f, ref passed, ref failed);
            Check("Zero Energy still permits fully prepared 100% START",
                energyService.TryStartRequest(welcome, 15f, false, out _) &&
                EnergyRequest(welcome).qualityPercent == 100 && !EnergyRequest(welcome).qualityBoostUsed &&
                !energyService.TrySpeedUpRequest(welcome, out _) && energyResort.energy == 0,
                ref passed, ref failed);
            repository.Save(new GameSaveData { resort = energyResort });
            SaveLoadResult energyLoaded = repository.Load(rules, false);
            Check("Save/Load retains Energy, boosted quality, time and one-use flags",
                energyLoaded.Status == SaveLoadStatus.Loaded && energyLoaded.HasData &&
                energyLoaded.Data.resort.energy == 0 &&
                energyLoaded.Data.resort.vip.requests.Single(r => r.requestId == cuisine).qualityBoostUsed &&
                energyLoaded.Data.resort.vip.requests.Single(r => r.requestId == cuisine).speedUpUsed &&
                energyLoaded.Data.resort.vip.requests.Single(r => r.requestId == cuisine).remainingSeconds == 5f &&
                energyLoaded.Data.resort.vip.requests.Single(r => r.requestId == cuisine).qualityPercent == 90,
                ref passed, ref failed);
            if (!energyLoaded.HasData) throw new InvalidOperationException("Energy save failed to load.");
            energyResort = energyLoaded.Data.resort;
            energyService = new VIPService(energyResort, catalog);
            energyResort.energy = 6;
            Check("Loaded request cannot spend on SPEED UP twice",
                !energyService.TrySpeedUpRequest(cuisine, out _) && energyResort.energy == 6,
                ref passed, ref failed);
            Check("Boosted request completes with captured quality and no extra cost",
                energyService.TickRequests(5f) && EnergyRequest(cuisine).state == VIPRequestState.COMPLETED &&
                EnergyRequest(cuisine).qualityPercent == 90 &&
                !energyService.TrySpeedUpRequest(cuisine, out _) && energyResort.energy == 6,
                ref passed, ref failed);
            var zeroEnergyResort = ResortData.CreatePrototypeStart(3700, 0, 0);
            var zeroEnergy = new VIPService(zeroEnergyResort, catalog);
            Check("Zero Energy also permits incomplete preparation without quality boost",
                zeroEnergy.TryAccept("travel_blogger", 1, out _) &&
                zeroEnergy.TryStartRequest(welcome, 15f, false, out _) &&
                zeroEnergy.GetRequests().Single(r => r.requestId == welcome).qualityPercent == 75 &&
                zeroEnergyResort.energy == 0, ref passed, ref failed);

            // Visit lifecycle: voluntary bonus, frozen result, claim and reload.
            var resultResort = ResortData.CreatePrototypeStart(3700, 49, 0);
            resultResort.nextWaveNumber = 2;
            resultResort.materials = 2;
            resultResort.managers.Add(BuildingType.Reception);
            resultResort.managers.Add(BuildingType.Restaurant);
            resultResort.specialists.Add(SpecialistType.Captain);
            var results = new VIPService(resultResort, catalog);
            Check("Accept result scenario and reject early finalize/claim",
                results.TryAccept("travel_blogger", 1, out _) &&
                !results.TryFinalizeVisit("travel_blogger", out _) &&
                !results.TryClaimVisitRewards("travel_blogger", 50, out _),
                ref passed, ref failed);
            Check("Complete all regular requests at 100% without Energy",
                results.TryStartRequest(welcome, 15f, false, out _) &&
                results.TryStartRequest(cuisine, 15f, false, out _) &&
                results.TryStartRequest(island, 15f, false, out _) &&
                results.TickRequests(15f) && results.CanFinalizeVisit("travel_blogger"),
                ref passed, ref failed);
            Check("Finalize without optional bonus and without crediting rewards",
                results.TryFinalizeVisit("travel_blogger", out _) &&
                results.GetVisitResult("travel_blogger").stars == 5 &&
                results.GetVisitResult("travel_blogger").satisfactionPercent == 100 &&
                !results.GetVisitResult("travel_blogger").bonusCompleted &&
                resultResort.coins == 3700 && resultResort.reputation == 0 &&
                !results.TryFinalizeVisit("travel_blogger", out _) &&
                !results.TryFixMaterials(bonus, out _),
                ref passed, ref failed);
            repository.Save(new GameSaveData { resort = resultResort });
            SaveLoadResult pendingResult = repository.Load(rules, false);
            Check("Save/Load preserves pending reward snapshot without granting it",
                pendingResult.Status == SaveLoadStatus.Loaded && pendingResult.HasData &&
                pendingResult.Data.resort.reputation == 0 &&
                pendingResult.Data.resort.vip.offers.Single().visitFinalized &&
                !pendingResult.Data.resort.vip.offers.Single().rewardsClaimed,
                ref passed, ref failed);
            if (!pendingResult.HasData) throw new InvalidOperationException("Pending result save failed.");
            resultResort = pendingResult.Data.resort;
            results = new VIPService(resultResort, catalog);

            int originalCoins = resultResort.coins;
            resultResort.coins = int.MaxValue;
            Check("Overflow cannot partially credit a visit or mark it claimed",
                !results.TryClaimVisitRewards("travel_blogger", 50, out _) &&
                resultResort.coins == int.MaxValue && resultResort.reputation == 0 &&
                resultResort.energy == 49 && !results.AreVisitRewardsClaimed("travel_blogger"),
                ref passed, ref failed);
            resultResort.coins = originalCoins;
            VIPVisitResult reward = results.GetVisitResult("travel_blogger");
            Check("CLAIM credits all rewards once and respects Energy cap",
                results.TryClaimVisitRewards("travel_blogger", 50, out _) &&
                resultResort.coins == originalCoins + reward.coins &&
                resultResort.energy == 50 && resultResort.materials == reward.materials &&
                resultResort.gems == reward.gems && resultResort.resortValue == reward.resortValue &&
                resultResort.reputation == reward.reputation && results.AreVisitRewardsClaimed("travel_blogger"),
                ref passed, ref failed);
            Check("Repeated CLAIM cannot duplicate rewards",
                !results.TryClaimVisitRewards("travel_blogger", 50, out _) &&
                resultResort.reputation == reward.reputation, ref passed, ref failed);
            repository.Save(new GameSaveData { resort = resultResort });
            SaveLoadResult claimedResult = repository.Load(rules, false);
            Check("Claim status and resources survive reload",
                claimedResult.Status == SaveLoadStatus.Loaded && claimedResult.HasData &&
                claimedResult.Data.resort.reputation == reward.reputation &&
                !new VIPService(claimedResult.Data.resort, catalog).TryClaimVisitRewards("travel_blogger", 50, out _),
                ref passed, ref failed);

            Check("Rating boundaries and 3-star reward match tuning",
                VIPService.GetVisitStars(29) == 1 && VIPService.GetVisitStars(30) == 2 &&
                VIPService.GetVisitStars(49) == 2 && VIPService.GetVisitStars(50) == 3 &&
                VIPService.GetVisitStars(70) == 4 && VIPService.GetVisitStars(90) == 5 &&
                VIPService.CalculateVisitResult(195, 0, false).reputation == 15 &&
                VIPService.CalculateVisitResult(195, 0, false).coins == 120,
                ref passed, ref failed);
            Check("Optional bonus cannot lower satisfaction and adds bonus rewards",
                VIPService.CalculateVisitResult(300, 40, true).satisfactionPercent == 100 &&
                VIPService.CalculateVisitResult(300, 100, true).coins == 250 &&
                VIPService.CalculateVisitResult(300, 100, true).reputation == 35,
                ref passed, ref failed);
            // Reuse the completed stage-2 execution scenario including the bonus.
            Check("Completed bonus is recorded when finalizing",
                run.TryFinalizeVisit("travel_blogger", out _) &&
                run.GetVisitResult("travel_blogger").bonusCompleted,
                ref passed, ref failed);
            var bonusRunResort = ResortData.CreatePrototypeStart(3700, 0, 0);
            bonusRunResort.materials = 3;
            var bonusRun = new VIPService(bonusRunResort, catalog);
            Check("A running bonus must complete before finalization",
                bonusRun.TryAccept("travel_blogger", 1, out _) &&
                bonusRun.TryStartRequest(welcome, 15f, false, out _) &&
                bonusRun.TryStartRequest(cuisine, 15f, false, out _) &&
                bonusRun.TryStartRequest(island, 15f, false, out _) &&
                bonusRun.TickRequests(15f) && bonusRun.TryStartRequest(bonus, 15f, false, out _) &&
                !bonusRun.TryFinalizeVisit("travel_blogger", out _) && bonusRun.TickRequests(15f) &&
                bonusRun.TryFinalizeVisit("travel_blogger", out _),
                ref passed, ref failed);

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
