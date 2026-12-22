using System;
using System.Collections.Generic;

public sealed class VIPRequestReadiness
{
    public int RequiredMaterials { get; }
    public int AvailableMaterials { get; }
    public int MissingMaterials => Math.Max(0, RequiredMaterials - AvailableMaterials);
    public bool HasEnoughMaterials => MissingMaterials == 0;
    public long FixCoinCost { get; }
    public long MissingCoinsForFix { get; }
    public bool CanFixMaterials => MissingMaterials > 0 && MissingCoinsForFix == 0;
    public IReadOnlyList<BuildingType> MissingManagers { get; }
    public IReadOnlyList<SpecialistType> MissingSpecialists { get; }
    public IReadOnlyList<BuildingType> MissingBuildings { get; }
    public bool MissingSpa { get; }
    public bool HasMissingSoftRequirements => MissingManagers.Count > 0 ||
        MissingSpecialists.Count > 0 || MissingBuildings.Count > 0 || MissingSpa;

    public int QualityCapPercent
    {
        get
        {
            int missing = MissingManagers.Count + MissingSpecialists.Count + MissingBuildings.Count;
            int cap = Math.Max(40, 100 - 25 * missing);
            return MissingSpa ? Math.Min(cap, 60) : cap;
        }
    }

    public int QualityBoostEnergyCost { get; }
    public int BoostedQualityPercent { get; }
    public bool CanQualityBoost { get; }

    internal VIPRequestReadiness(int requiredMaterials, int availableMaterials,
        List<BuildingType> missingManagers, List<SpecialistType> missingSpecialists,
        List<BuildingType> missingBuildings, bool missingSpa, int materialCoinCost, int availableCoins,
        int qualityBoostEnergyCost, int qualityBoostPoints, int availableEnergy)
    {
        RequiredMaterials = requiredMaterials;
        AvailableMaterials = availableMaterials;
        FixCoinCost = (long)MissingMaterials * materialCoinCost;
        MissingCoinsForFix = Math.Max(0L, FixCoinCost - availableCoins);
        MissingManagers = missingManagers.AsReadOnly();
        MissingSpecialists = missingSpecialists.AsReadOnly();
        MissingBuildings = missingBuildings.AsReadOnly();
        MissingSpa = missingSpa;
        QualityBoostEnergyCost = qualityBoostEnergyCost;
        BoostedQualityPercent = Math.Min(100, QualityCapPercent + qualityBoostPoints);
        CanQualityBoost = HasEnoughMaterials && HasMissingSoftRequirements &&
            BoostedQualityPercent > QualityCapPercent && availableEnergy >= qualityBoostEnergyCost;
    }
}

public sealed class VIPService
{
    private readonly ResortData resort;
    private readonly VIPCatalog catalog;
    public const int DefaultMaterialCoinCost = 150;
    public const float DefaultRequestDurationSeconds = 15f;
    public const int DefaultQualityBoostEnergyCost = 3;
    public const int DefaultQualityBoostPoints = 15;
    public const int DefaultSpeedUpEnergyCost = 3;

    private readonly int materialCoinCost;
    private readonly int qualityBoostEnergyCost;
    private readonly int qualityBoostPoints;
    private readonly int speedUpEnergyCost;

    public int QualityBoostEnergyCost => qualityBoostEnergyCost;
    public int SpeedUpEnergyCost => speedUpEnergyCost;

    public VIPService(ResortData resort, VIPCatalog catalog, int materialCoinCost = DefaultMaterialCoinCost,
        int qualityBoostEnergyCost = DefaultQualityBoostEnergyCost,
        int qualityBoostPoints = DefaultQualityBoostPoints,
        int speedUpEnergyCost = DefaultSpeedUpEnergyCost)
    {
        this.resort = resort ?? throw new ArgumentNullException(nameof(resort));
        this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        this.materialCoinCost = Math.Max(1, materialCoinCost);
        this.qualityBoostEnergyCost = Math.Max(1, qualityBoostEnergyCost);
        this.qualityBoostPoints = Math.Min(24, Math.Max(1, qualityBoostPoints));
        this.speedUpEnergyCost = Math.Max(1, speedUpEnergyCost);
        NormalizeData(resort);
    }
    
    public static int GetClaimedWaveCount(int nextWaveNumber, ResortPhase phase, bool rewardClaimed)
    {
        if (nextWaveNumber < 1) return 0;
        bool currentClaimed = rewardClaimed &&
            (phase == ResortPhase.WAVE_COMPLETE || phase == ResortPhase.UPGRADE);
        return currentClaimed ? nextWaveNumber : nextWaveNumber - 1;
    }

    public VIPOfferState GetOfferState(string guestId)
    {
        VIPOfferData offer = resort.vip.offers.Find(item => item.guestId == guestId);
        return offer != null ? offer.state : VIPOfferState.UNDECIDED;
    }

    public bool IsVisitFinalized(string guestId) =>
        resort.vip.offers.Exists(o => o.guestId == guestId && o.visitFinalized);

    public bool AreVisitRewardsClaimed(string guestId) =>
        resort.vip.offers.Exists(o => o.guestId == guestId && o.rewardsClaimed);

    public VIPVisitResult GetVisitResult(string guestId)
    {
        VIPOfferData offer = resort.vip.offers.Find(o => o.guestId == guestId);
        return offer != null && offer.visitFinalized ? offer.result : null;
    }

    private bool IsRequestVisitFinalized(string requestId)
    {
        VIPGuestDefinition guest = catalog.GetGuestForRequest(requestId);
        return guest != null && IsVisitFinalized(guest.id);
    }

    public bool CanFinalizeVisit(string guestId)
    {
        VIPGuestDefinition guest = catalog.GetGuest(guestId);
        if (guest == null || GetOfferState(guestId) != VIPOfferState.ACCEPTED || IsVisitFinalized(guestId))
            return false;
        foreach (VIPRequestDefinition definition in guest.requests)
        {
            VIPRequest request = FindRequest(definition.id);
            if (!definition.isBonus && (request == null || request.state != VIPRequestState.COMPLETED))
                return false;
            if (definition.isBonus && request != null && request.state == VIPRequestState.IN_PROGRESS)
                return false;
        }
        return true;
    }

    public static int GetVisitStars(int satisfaction)
    {
        if (satisfaction >= 90) return 5;
        if (satisfaction >= 70) return 4;
        if (satisfaction >= 50) return 3;
        if (satisfaction >= 30) return 2;
        return 1;
    }

    public static VIPVisitResult CalculateVisitResult(int regularSum, int bonusQuality, bool bonusCompleted)
    {
        int quality = (int)Math.Round(regularSum / 3d, MidpointRounding.AwayFromZero);
        if (bonusCompleted)
            quality = Math.Max(quality, (int)Math.Round((regularSum + bonusQuality) / 4d, MidpointRounding.AwayFromZero));
        quality = Math.Max(0, Math.Min(100, quality));
        int stars = GetVisitStars(quality);
        int[] coins = { 40, 80, 120, 160, 200 };
        int[] energy = { 0, 1, 2, 3, 4 };
        int[] materials = { 0, 0, 0, 1, 1 };
        int[] gems = { 0, 0, 0, 0, 1 };
        int[] value = { 2, 3, 5, 10, 12 };
        int[] reputation = { 0, 5, 15, 25, 30 };
        int index = stars - 1;
        return new VIPVisitResult
        {
            satisfactionPercent = quality, stars = stars, bonusCompleted = bonusCompleted,
            coins = coins[index] + (bonusCompleted ? 50 : 0),
            energy = energy[index] + (bonusCompleted ? 1 : 0),
            materials = materials[index] + (bonusCompleted ? 1 : 0),
            gems = gems[index],
            resortValue = value[index] + (bonusCompleted ? 3 : 0),
            reputation = reputation[index] + (bonusCompleted ? 5 : 0)
        };
    }

    public bool TryFinalizeVisit(string guestId, out string error)
    {
        if (!CanFinalizeVisit(guestId))
        {
            error = "Complete all regular requests and wait for any running bonus first.";
            return false;
        }

        VIPGuestDefinition guest = catalog.GetGuest(guestId);
        int sum = 0, bonusQuality = 0;
        bool bonusCompleted = false;
        foreach (VIPRequestDefinition definition in guest.requests)
        {
            VIPRequest request = FindRequest(definition.id);
            if (!definition.isBonus) sum += request.qualityPercent;
            else if (request != null && request.state == VIPRequestState.COMPLETED)
            {
                bonusCompleted = true;
                bonusQuality = request.qualityPercent;
            }
        }

        VIPOfferData offer = resort.vip.offers.Find(o => o.guestId == guestId);
        offer.result = CalculateVisitResult(sum, bonusQuality, bonusCompleted);
        offer.visitFinalized = true;
        error = null;
        return true;
    }

    public bool TryClaimVisitRewards(string guestId, int maxEnergy, out string error)
    {
        VIPOfferData offer = resort.vip.offers.Find(o => o.guestId == guestId);
        if (offer == null || !offer.visitFinalized || offer.rewardsClaimed || offer.result == null)
        {
            error = "No unclaimed VIP rewards.";
            return false;
        }
        VIPVisitResult result = offer.result;
        if (!IsValidResult(result) || maxEnergy < 0)
        {
            error = "Invalid VIP rewards.";
            return false;
        }

        try
        {
            int coins = checked(resort.coins + result.coins);
            int materials = checked(resort.materials + result.materials);
            int gems = checked(resort.gems + result.gems);
            int value = checked(resort.resortValue + result.resortValue);
            int reputation = checked(resort.reputation + result.reputation);
            int energy = (int)Math.Min(int.MaxValue, Math.Min((long)resort.energy + result.energy,
                Math.Max(maxEnergy, resort.energy)));
            resort.coins = coins;
            resort.materials = materials;
            resort.gems = gems;
            resort.resortValue = value;
            resort.reputation = reputation;
            resort.energy = energy;
            offer.rewardsClaimed = true;
        }
        catch (OverflowException)
        {
            error = "VIP reward exceeds the resource limit.";
            return false;
        }
        RefreshRequests();
        error = null;
        return true;
    }

    private static bool IsValidResult(VIPVisitResult result) =>
        result != null && result.satisfactionPercent >= 0 && result.satisfactionPercent <= 100 &&
        result.stars == GetVisitStars(result.satisfactionPercent) &&
        result.coins >= 0 && result.energy >= 0 && result.materials >= 0 && result.gems >= 0 &&
        result.resortValue >= 0 && result.reputation >= 0;

    public List<VIPGuestDefinition> GetAvailableOffers(int claimedWaves)
    {
        var available = new List<VIPGuestDefinition>();
        foreach (VIPGuestDefinition guest in catalog.guests)
        {
            VIPOfferState state = GetOfferState(guest.id);
            if (guest.IsUnlocked(claimedWaves) &&
                (state == VIPOfferState.UNDECIDED || state == VIPOfferState.DEFERRED))
                available.Add(guest);
        }
        return available;
    }

    public IReadOnlyList<VIPRequest> GetRequests() => resort.vip.requests.AsReadOnly();
    public bool HasRunningRequests => resort.vip.requests.Exists(r => r.state == VIPRequestState.IN_PROGRESS);

    public bool TryStartRequest(string requestId, float durationSeconds, bool hasSpa, out string error) =>
        TryStartRequest(requestId, durationSeconds, hasSpa, useEnergy: false, out error);

    // Energy Mode B is chosen in READY, immediately before START. Charge and transition
    // are atomic: a failed START never spends Energy or Materials.
    public bool TryStartRequest(string requestId, float durationSeconds, bool hasSpa, bool useEnergy, out string error)
    {
        VIPRequest request = FindRequest(requestId);
        VIPGuestDefinition guest = catalog.GetGuestForRequest(requestId);
        if (request == null || guest == null || GetOfferState(guest.id) != VIPOfferState.ACCEPTED ||
            IsVisitFinalized(guest.id))
        {
            error = "VIP request is unavailable.";
            return false;
        }
        if (request.state != VIPRequestState.READY)
        {
            error = "This request is not ready.";
            return false;
        }
        if (float.IsNaN(durationSeconds) || float.IsInfinity(durationSeconds) || durationSeconds <= 0f)
        {
            error = "Invalid VIP request duration.";
            return false;
        }
        VIPRequestReadiness readiness = GetReadiness(requestId, hasSpa);
        if (readiness == null || !readiness.HasEnoughMaterials)
        {
            error = "Not enough Materials.";
            return false;
        }

        if (useEnergy)
        {
            if (!readiness.HasMissingSoftRequirements || readiness.BoostedQualityPercent <= readiness.QualityCapPercent)
            {
                error = "This request does not need a quality boost.";
                return false;
            }
            if (!readiness.CanQualityBoost)
            {
                error = $"Not enough Energy. BOOST costs {qualityBoostEnergyCost} Energy.";
                return false;
            }
        }

        resort.materials -= readiness.RequiredMaterials;
        if (useEnergy) resort.energy -= qualityBoostEnergyCost;
        request.remainingSeconds = durationSeconds;
        request.qualityPercent = useEnergy ? readiness.BoostedQualityPercent : readiness.QualityCapPercent;
        request.qualityBoostUsed = useEnergy;
        request.speedUpUsed = false;
        request.state = VIPRequestState.IN_PROGRESS;
        RefreshRequests();
        error = null;
        return true;
    }

    // Energy Mode A shortens remaining time without changing captured quality.
    public string GetSpeedUpBlockReason(string requestId)
    {
        VIPRequest request = FindRequest(requestId);
        VIPGuestDefinition guest = catalog.GetGuestForRequest(requestId);
        if (request == null || guest == null || GetOfferState(guest.id) != VIPOfferState.ACCEPTED ||
            IsVisitFinalized(guest.id) || request.state != VIPRequestState.IN_PROGRESS || request.remainingSeconds <= 0f)
            return "This request is not in progress.";
        if (request.speedUpUsed) return "SPEED UP has already been used.";
        if (resort.energy < speedUpEnergyCost)
            return $"Not enough Energy. SPEED UP costs {speedUpEnergyCost} Energy.";
        return null;
    }

    public bool TrySpeedUpRequest(string requestId, out string error)
    {
        error = GetSpeedUpBlockReason(requestId);
        if (error != null) return false;

        VIPRequest request = FindRequest(requestId);
        resort.energy -= speedUpEnergyCost;
        request.remainingSeconds = Math.Max(float.Epsilon, request.remainingSeconds * 0.5f);
        request.speedUpUsed = true;
        return true;
    }

    public bool TickRequests(float deltaSeconds)
    {
        if (float.IsNaN(deltaSeconds) || float.IsInfinity(deltaSeconds) || deltaSeconds <= 0f)
            return false;
        bool completed = false;
        foreach (VIPRequest request in resort.vip.requests)
        {
            if (request.state != VIPRequestState.IN_PROGRESS) continue;
            request.remainingSeconds = Math.Max(0f, request.remainingSeconds - deltaSeconds);
            if (request.remainingSeconds > 0f) continue;
            request.state = VIPRequestState.COMPLETED;
            completed = true;
        }
        if (completed) RefreshRequests();
        return completed;
    }
    
    public VIPRequestReadiness GetReadiness(string requestId, bool hasSpa = false)
    {
        if (FindRequest(requestId) == null) return null;
        VIPRequestDefinition definition = catalog.GetRequest(requestId);
        if (definition == null) return null;

        var missingManagers = new List<BuildingType>();
        var missingSpecialists = new List<SpecialistType>();
        var missingBuildings = new List<BuildingType>();
        foreach (BuildingType manager in definition.GetRequiredManagers())
            if (!resort.HasManager(manager)) missingManagers.Add(manager);
        foreach (SpecialistType specialist in definition.GetRequiredSpecialists())
            if (!resort.HasSpecialist(specialist)) missingSpecialists.Add(specialist);
        foreach (BuildingType type in definition.GetRequiredBuildings())
        {
            BuildingData building = resort.GetBuilding(type);
            if (building == null || !building.owned) missingBuildings.Add(type);
        }
        return new VIPRequestReadiness(definition.requiredMaterials, resort.materials,
            missingManagers, missingSpecialists, missingBuildings, definition.requiresSpa && !hasSpa,
            materialCoinCost, resort.coins, qualityBoostEnergyCost, qualityBoostPoints, resort.energy);
    }

    public bool TryFixMaterials(string requestId, out string error)
    {
        VIPRequest request = FindRequest(requestId);
        VIPGuestDefinition guest = catalog.GetGuestForRequest(requestId);
        if (request == null || guest == null || GetOfferState(guest.id) != VIPOfferState.ACCEPTED ||
            IsVisitFinalized(guest.id))
        {
            error = "VIP request is unavailable.";
            return false;
        }
        if (request.state != VIPRequestState.MISSING)
        {
            error = "This request does not need a fix.";
            return false;
        }

        VIPRequestReadiness readiness = GetReadiness(requestId);
        if (readiness == null || readiness.HasEnoughMaterials)
        {
            error = "No Materials are missing.";
            return false;
        }
        if (!readiness.CanFixMaterials)
        {
            error = $"Not enough Coins. Fix costs {readiness.FixCoinCost} Coins.";
            return false;
        }

        resort.coins -= (int)readiness.FixCoinCost;
        resort.materials = readiness.RequiredMaterials;
        RefreshRequests();
        error = null;
        return true;
    }

    private VIPRequest FindRequest(string requestId) =>
        resort.vip.requests.Find(item => item.requestId == requestId);

    private VIPRequestState GetPreparationState(VIPRequestDefinition definition) =>
        resort.materials >= definition.requiredMaterials ? VIPRequestState.READY : VIPRequestState.MISSING;

    public bool RefreshRequests()
    {
        bool changed = false;
        foreach (VIPRequest request in resort.vip.requests)
        {
            if (IsRequestVisitFinalized(request.requestId) ||
                (request.state != VIPRequestState.MISSING && request.state != VIPRequestState.READY))
                continue;
            VIPRequestDefinition definition = catalog.GetRequest(request.requestId);
            if (definition == null) continue;
            VIPRequestState next = GetPreparationState(definition);
            if (request.state == next) continue;
            request.state = next;
            changed = true;
        }

        foreach (VIPGuestDefinition guest in catalog.guests)
        {
            if (GetOfferState(guest.id) != VIPOfferState.ACCEPTED || IsVisitFinalized(guest.id)) continue;
            VIPRequestDefinition bonus = null;
            bool allRegularCompleted = true;
            foreach (VIPRequestDefinition definition in guest.requests)
            {
                if (definition.isBonus) { bonus = definition; continue; }
                VIPRequest request = FindRequest(definition.id);
                if (request == null || request.state != VIPRequestState.COMPLETED)
                    allRegularCompleted = false;
            }
            if (!allRegularCompleted || bonus == null || FindRequest(bonus.id) != null)
                continue;

            resort.vip.requests.Add(new VIPRequest
            {
                requestId = bonus.id,
                state = GetPreparationState(bonus)
            });
            changed = true;
        }
        return changed;
    }

    public bool TryAccept(string guestId, int claimedWaves, out string error) =>
        TryDecide(guestId, claimedWaves, VIPOfferState.ACCEPTED, out error);

    public bool TryDefer(string guestId, int claimedWaves, out string error) =>
        TryDecide(guestId, claimedWaves, VIPOfferState.DEFERRED, out error);

    public bool TryDecline(string guestId, int claimedWaves, out string error) =>
        TryDecide(guestId, claimedWaves, VIPOfferState.DECLINED, out error);

    private bool TryDecide(string guestId, int claimedWaves, VIPOfferState decision, out string error)
    {
        VIPGuestDefinition guest = catalog.GetGuest(guestId);
        if (guest == null) { error = "Unknown VIP guest."; return false; }
        if (!guest.IsUnlocked(claimedWaves)) { error = "VIP offer is not unlocked."; return false; }

        VIPOfferData offer = resort.vip.offers.Find(item => item.guestId == guestId);
        if (offer != null && (offer.state == VIPOfferState.ACCEPTED || offer.state == VIPOfferState.DECLINED))
        {
            error = "This VIP offer has already been decided.";
            return false;
        }

        // Accepting creates exactly the three regular requests. No resources are consumed.
        // The bonus request is unlocked by RefreshRequests after all regular requests complete.
        var newRequests = new List<VIPRequest>();
        if (decision == VIPOfferState.ACCEPTED)
        {
            foreach (VIPRequestDefinition definition in guest.requests)
            {
                if (definition.isBonus) continue;
                if (resort.vip.requests.Exists(item => item.requestId == definition.id))
                {
                    error = "VIP request already exists.";
                    return false;
                }

                newRequests.Add(new VIPRequest
                {
                    requestId = definition.id,
                    state = GetPreparationState(definition)
                });
            }
        }

        if (offer == null)
        {
            offer = new VIPOfferData { guestId = guestId };
            resort.vip.offers.Add(offer);
        }

        offer.state = decision;
        resort.vip.requests.AddRange(newRequests);
        error = null;
        return true;
    }

    internal static void NormalizeData(ResortData resort)
    {
        if (resort.vip == null) resort.vip = new VIPData();
        if (resort.vip.offers == null) resort.vip.offers = new List<VIPOfferData>();
        if (resort.vip.requests == null) resort.vip.requests = new List<VIPRequest>();
    }
    
    internal static string ValidateSavedData(ResortData resort, VIPCatalog catalog)
    {
        NormalizeData(resort);
        var offers = new Dictionary<string, VIPOfferState>(StringComparer.Ordinal);
        var requestIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (VIPOfferData offer in resort.vip.offers)
        {
            if (offer == null || string.IsNullOrWhiteSpace(offer.guestId) ||
                !Enum.IsDefined(typeof(VIPOfferState), offer.state) ||
                offers.ContainsKey(offer.guestId))
                return "Invalid or duplicate VIP offer.";
            if (catalog != null && catalog.GetGuest(offer.guestId) == null)
                return "Unknown VIP guest in save.";
            if (offer.rewardsClaimed && !offer.visitFinalized)
                return "VIP rewards claimed before finalization.";
            if (offer.visitFinalized && (offer.state != VIPOfferState.ACCEPTED || !IsValidResult(offer.result)))
                return "Invalid finalized VIP visit.";
            offers.Add(offer.guestId, offer.state);
        }

        foreach (VIPRequest request in resort.vip.requests)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.requestId) ||
                !Enum.IsDefined(typeof(VIPRequestState), request.state) ||
                !requestIds.Add(request.requestId))
                return "Invalid or duplicate VIP request.";

            if (float.IsNaN(request.remainingSeconds) || float.IsInfinity(request.remainingSeconds) ||
                request.remainingSeconds < 0f || request.qualityPercent < 0 || request.qualityPercent > 100)
                return "Invalid VIP request progress.";
            if (request.state == VIPRequestState.IN_PROGRESS)
            {
                if (request.remainingSeconds <= 0f || request.qualityPercent == 0)
                    return "Running VIP request lacks time or quality.";
            }
            else if (request.remainingSeconds != 0f)
                return "Non-running VIP request has remaining time.";
            if (request.state == VIPRequestState.COMPLETED && request.qualityPercent == 0)
                return "Completed VIP request lacks quality.";
            if ((request.state == VIPRequestState.READY || request.state == VIPRequestState.MISSING) &&
                (request.qualityPercent != 0 || request.qualityBoostUsed || request.speedUpUsed))
                return "Unstarted VIP request has a result or boost.";

            if (catalog != null)
            {
                VIPGuestDefinition guest = catalog.GetGuestForRequest(request.requestId);
                if (guest == null || !offers.TryGetValue(guest.id, out VIPOfferState state) ||
                    state != VIPOfferState.ACCEPTED)
                    return "VIP request does not belong to an accepted offer.";
            }
        }

        if (catalog != null)
        {
            foreach (VIPGuestDefinition guest in catalog.guests)
            {
                if (!offers.TryGetValue(guest.id, out VIPOfferState state) || state != VIPOfferState.ACCEPTED)
                    continue;
                bool bonusPresent = false;
                bool allRegularCompleted = true;
                foreach (VIPRequestDefinition definition in guest.requests)
                {
                    if (definition.isBonus)
                    {
                        bonusPresent = requestIds.Contains(definition.id);
                        continue;
                    }
                    VIPRequest request = resort.vip.requests.Find(item => item.requestId == definition.id);
                    if (request == null)
                        return "Accepted VIP offer is missing regular requests.";
                    if (request.state != VIPRequestState.COMPLETED)
                        allRegularCompleted = false;
                }
                if (bonusPresent && !allRegularCompleted)
                    return "VIP bonus exists before all regular requests are completed.";
                VIPOfferData offer = resort.vip.offers.Find(o => o.guestId == guest.id);
                if (offer.visitFinalized)
                {
                    if (!allRegularCompleted) return "Finalized VIP visit has unfinished regular requests.";
                    VIPRequestDefinition bonusDefinition = Array.Find(guest.requests, r => r.isBonus);
                    VIPRequest bonusRequest = resort.vip.requests.Find(r => r.requestId == bonusDefinition.id);
                    if (bonusRequest != null && bonusRequest.state == VIPRequestState.IN_PROGRESS)
                        return "Finalized VIP visit has a running bonus.";
                    if (offer.result.bonusCompleted != (bonusRequest != null && bonusRequest.state == VIPRequestState.COMPLETED))
                        return "VIP bonus result does not match request state.";
                }
            }
        }
        return null;
    }
}
