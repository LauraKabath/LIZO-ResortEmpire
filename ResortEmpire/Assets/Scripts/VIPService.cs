using System;
using System.Collections.Generic;

public sealed class VIPRequestReadiness
{
    public int RequiredMaterials { get; }
    public int AvailableMaterials { get; }
    public int MissingMaterials => Math.Max(0, RequiredMaterials - AvailableMaterials);
    public bool HasEnoughMaterials => MissingMaterials == 0;
    public IReadOnlyList<BuildingType> MissingManagers { get; }
    public IReadOnlyList<SpecialistType> MissingSpecialists { get; }
    public IReadOnlyList<BuildingType> MissingBuildings { get; }
    public bool MissingSpa { get; }
    public bool HasMissingSoftRequirements => MissingManagers.Count > 0 ||
        MissingSpecialists.Count > 0 || MissingBuildings.Count > 0 || MissingSpa;

    internal VIPRequestReadiness(int requiredMaterials, int availableMaterials,
        List<BuildingType> missingManagers, List<SpecialistType> missingSpecialists,
        List<BuildingType> missingBuildings, bool missingSpa)
    {
        RequiredMaterials = requiredMaterials;
        AvailableMaterials = availableMaterials;
        MissingManagers = missingManagers.AsReadOnly();
        MissingSpecialists = missingSpecialists.AsReadOnly();
        MissingBuildings = missingBuildings.AsReadOnly();
        MissingSpa = missingSpa;
    }
}

// VIP decisions are independent of the regular wave state and Worker assignments.
// The caller owns persistence and UI events (GameController).
public sealed class VIPService
{
    private readonly ResortData resort;
    private readonly VIPCatalog catalog;

    public VIPService(ResortData resort, VIPCatalog catalog)
    {
        this.resort = resort ?? throw new ArgumentNullException(nameof(resort));
        this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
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
            missingManagers, missingSpecialists, missingBuildings, definition.requiresSpa && !hasSpa);
    }

    private VIPRequest FindRequest(string requestId) =>
        resort.vip.requests.Find(item => item.requestId == requestId);

    private VIPRequestState GetPreparationState(VIPRequestDefinition definition) =>
        resort.materials >= definition.requiredMaterials ? VIPRequestState.READY : VIPRequestState.MISSING;

    // Refresh only preparation states. Running and completed requests are never reset.
    // Bonus unlock is idempotent and can also recover an older save missing its unlocked bonus.
    // Returns true only if persistent data actually changed.
    public bool RefreshRequests()
    {
        bool changed = false;
        foreach (VIPRequest request in resort.vip.requests)
        {
            if (request.state != VIPRequestState.MISSING && request.state != VIPRequestState.READY)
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
            if (GetOfferState(guest.id) != VIPOfferState.ACCEPTED) continue;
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

    // Older saves do not have a VIP section. Initialize it without changing their progress.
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
            offers.Add(offer.guestId, offer.state);
        }

        foreach (VIPRequest request in resort.vip.requests)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.requestId) ||
                !Enum.IsDefined(typeof(VIPRequestState), request.state) ||
                !requestIds.Add(request.requestId))
                return "Invalid or duplicate VIP request.";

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
            }
        }
        return null;
    }
}
