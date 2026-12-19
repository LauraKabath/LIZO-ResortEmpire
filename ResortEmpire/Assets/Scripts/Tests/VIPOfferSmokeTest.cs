using System;
using System.IO;
using System.Linq;
using UnityEngine;

public sealed class VIPOfferSmokeTest : MonoBehaviour
{
    private void Start() => RunTests();

    [ContextMenu("Run VIP Offer Tests")]
    public void RunTests()
    {
        int passed = 0, failed = 0;
        string folder = Path.Combine(Path.GetTempPath(), "ResortEmpire-VIP-" + Guid.NewGuid().ToString("N"));
        try
        {
            TextAsset asset = Resources.Load<TextAsset>("VIPGuests");
            if (asset == null) throw new InvalidOperationException("VIPGuests.json not found.");
            VIPCatalog catalog = JsonUtility.FromJson<VIPCatalog>(asset.text);
            catalog.Validate();

            ResortData resort = ResortData.CreatePrototypeStart(3700, 5, 0);
            resort.materials = 0;
            VIPService vip = new VIPService(resort, catalog);
            var rules = new SaveRules { VIPCatalog = catalog };
            const string blogger = "travel_blogger";
            const string wedding = "wedding_couple";
            const string investor = "investor";
            const string influencer = "influencer";

            Check("New game has no visible offers or requests",
                vip.GetAvailableOffers(0).Count == 0 && vip.GetRequests().Count == 0, ref passed, ref failed);
            Check("Wave 1 complete but unclaimed stays locked",
                VIPService.GetClaimedWaveCount(1, ResortPhase.WAVE_COMPLETE, false) == 0, ref passed, ref failed);
            Check("Claiming Wave 1 unlocks Travel Blogger",
                VIPService.GetClaimedWaveCount(1, ResortPhase.WAVE_COMPLETE, true) == 1 &&
                vip.GetAvailableOffers(1).Single().id == blogger, ref passed, ref failed);
            Check("Preparing Wave 2 does not double-count Wave 1",
                VIPService.GetClaimedWaveCount(2, ResortPhase.AWAITING_WAVE, true) == 1, ref passed, ref failed);
            Check("An active Wave 3 is not counted even with the previous reward flag",
                VIPService.GetClaimedWaveCount(3, ResortPhase.WAVE_ACTIVE, true) == 2, ref passed, ref failed);
            Check("Unlock counts at milestones 1, 3, 5, 7",
                new[] {1, 3, 5, 7}.Select(w => vip.GetAvailableOffers(w).Count)
                    .SequenceEqual(new[] {1, 2, 3, 4}), ref passed, ref failed);
            Check("Reject locked and unknown offers",
                !vip.TryAccept(wedding, 1, out _) && !vip.TryDefer("unknown", 7, out _) &&
                !vip.TryDecline(influencer, 5, out _) && resort.vip.offers.Count == 0,
                ref passed, ref failed);

            Check("Maybe Later preserves the offer and creates no requests",
                vip.TryDefer(blogger, 1, out _) && vip.GetOfferState(blogger) == VIPOfferState.DEFERRED &&
                vip.GetAvailableOffers(1).Single().id == blogger && vip.GetRequests().Count == 0,
                ref passed, ref failed);

            int coins = resort.coins, energy = resort.energy, workers = resort.workers.Count;
            Check("Accept creates exactly three regular requests",
                vip.TryAccept(blogger, 1, out _) && vip.GetOfferState(blogger) == VIPOfferState.ACCEPTED &&
                vip.GetRequests().Count == 3 && vip.GetRequests().All(r => !catalog.GetRequest(r.requestId).isBonus),
                ref passed, ref failed);
            Check("Initial request states depend on Materials only",
                vip.GetRequests().Single(r => r.requestId == "blogger_welcome_tour").state == VIPRequestState.READY &&
                vip.GetRequests().Count(r => r.state == VIPRequestState.MISSING) == 2,
                ref passed, ref failed);
            Check("Acceptance consumes no resources or Worker slots",
                resort.coins == coins && resort.energy == energy &&
                resort.materials == 0 && resort.workers.Count == workers && resort.managers.Count == 0,
                ref passed, ref failed);
            Check("Duplicate acceptance and changing accepted decisions are rejected",
                !vip.TryAccept(blogger, 1, out _) && !vip.TryDecline(blogger, 1, out _) &&
                !vip.TryDefer(blogger, 1, out _) && vip.GetRequests().Count == 3,
                ref passed, ref failed);
            Check("Accepted offer disappears from available offers",
                vip.GetAvailableOffers(1).Count == 0, ref passed, ref failed);
            Check("Decline is final, adds no requests and removes the offer",
                vip.TryDecline(wedding, 3, out _) && vip.GetOfferState(wedding) == VIPOfferState.DECLINED &&
                !vip.TryAccept(wedding, 3, out _) && !vip.TryDefer(wedding, 3, out _) &&
                vip.GetAvailableOffers(3).Count == 0 && vip.GetRequests().Count == 3,
                ref passed, ref failed);

            resort.nextWaveNumber = 6;
            resort.phase = ResortPhase.WAVE_ACTIVE;
            Check("VIP decisions can coexist with an active regular wave",
                vip.TryAccept(investor, 5, out _) && resort.phase == ResortPhase.WAVE_ACTIVE &&
                resort.nextWaveNumber == 6 && vip.GetRequests().Count == 6,
                ref passed, ref failed);
            resort.phase = ResortPhase.AWAITING_WAVE;
            resort.nextWaveNumber = 8;
            Check("A second accepted guest does not erase the first",
                vip.GetRequests().Count(r => catalog.GetGuestForRequest(r.requestId).id == blogger) == 3 &&
                vip.GetRequests().Count(r => catalog.GetGuestForRequest(r.requestId).id == investor) == 3,
                ref passed, ref failed);
            Check("Deferred fourth offer stays available",
                vip.TryDefer(influencer, 7, out _) && vip.GetAvailableOffers(7).Single().id == influencer,
                ref passed, ref failed);

            var save = new GameSaveData { resort = resort };
            Check("SaveValidator accepts valid VIP data",
                SaveValidator.Validate(save, rules) == null, ref passed, ref failed);

            var repository = new SaveRepository(new SaveFileStore(folder, "vip_test.json"),
                json => JsonUtility.FromJson<GameSaveData>(json),
                data => JsonUtility.ToJson(data));
            repository.Save(save);
            SaveLoadResult loaded = repository.Load(rules, false);
            Check("Real SaveRepository round-trip with catalog validation", loaded.HasData &&
                loaded.Status == SaveLoadStatus.Loaded, ref passed, ref failed);
            if (!loaded.HasData) throw new InvalidOperationException("Temporary save failed to load.");
            var restored = new VIPService(loaded.Data.resort, catalog);
            Check("Accepted, declined and deferred decisions survive load",
                restored.GetOfferState(blogger) == VIPOfferState.ACCEPTED &&
                restored.GetOfferState(wedding) == VIPOfferState.DECLINED &&
                restored.GetOfferState(investor) == VIPOfferState.ACCEPTED &&
                restored.GetOfferState(influencer) == VIPOfferState.DEFERRED,
                ref passed, ref failed);
            Check("Saved requests and offer availability survive load",
                restored.GetRequests().Count == 6 &&
                restored.GetAvailableOffers(7).Single().id == influencer,
                ref passed, ref failed);
            Check("Declining or accepting does not block the next regular wave",
                new ResortSession(loaded.Data.resort).TryStartWave(),
                ref passed, ref failed);

            ResortData legacy = ResortData.CreatePrototypeStart(100, 5, 0);
            legacy.vip = null;
            var oldSave = new GameSaveData { resort = legacy };
            Check("Old saves without VIP data still validate and migrate",
                SaveValidator.Validate(oldSave, rules) == null &&
                legacy.vip != null && legacy.vip.offers.Count == 0 && legacy.vip.requests.Count == 0,
                ref passed, ref failed);

            GameSaveData damaged = JsonUtility.FromJson<GameSaveData>(JsonUtility.ToJson(save));
            damaged.resort.vip.requests.Add(damaged.resort.vip.requests[0]);
            Check("Reject duplicate saved request", SaveValidator.Validate(damaged, rules) != null,
                ref passed, ref failed);
            damaged.resort.vip.requests.RemoveAt(damaged.resort.vip.requests.Count - 1);
            damaged.resort.vip.requests[0].requestId = "unknown_request";
            Check("Reject unknown saved request", SaveValidator.Validate(damaged, rules) != null,
                ref passed, ref failed);
            damaged = JsonUtility.FromJson<GameSaveData>(JsonUtility.ToJson(save));
            damaged.resort.vip.offers.Find(o => o.guestId == blogger).state = VIPOfferState.DECLINED;
            Check("Reject requests belonging to a declined offer",
                SaveValidator.Validate(damaged, rules) != null, ref passed, ref failed);
            damaged = JsonUtility.FromJson<GameSaveData>(JsonUtility.ToJson(save));
            damaged.resort.vip.requests.RemoveAt(0);
            Check("Reject accepted offer missing a regular request",
                SaveValidator.Validate(damaged, rules) != null, ref passed, ref failed);
        }
        catch (Exception exception)
        {
            failed++;
            Debug.LogException(exception, this);
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Debug.Log($"VIP Offer Results: {passed} PASSED, {failed} FAILED", this);
        }
    }

    private void Check(string name, bool condition, ref int passed, ref int failed)
    {
        if (condition) { passed++; Debug.Log("[PASS] " + name, this); }
        else { failed++; Debug.LogError("[FAIL] " + name, this); }
    }
}
