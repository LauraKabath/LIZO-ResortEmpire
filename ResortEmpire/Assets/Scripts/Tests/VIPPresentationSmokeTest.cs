using System;
using UnityEngine;

public sealed class VIPPresentationSmokeTest : MonoBehaviour
{
    private int passed, failed;
    private void Start() => RunTests();

    [ContextMenu("Run VIP Presentation Tests")]
    public void RunTests()
    {
        passed = failed = 0;
        try
        {
            TextAsset asset = Resources.Load<TextAsset>("VIPGuests");
            if (asset == null) throw new InvalidOperationException("VIPGuests.json not found.");
            VIPCatalog catalog = JsonUtility.FromJson<VIPCatalog>(asset.text);
            catalog.Validate();
            ResortData resort = ResortData.CreatePrototypeStart(3700, 5, 0);
            var service = new VIPService(resort, catalog);
            bool allCosts = true;
            foreach (VIPGuestDefinition guest in catalog.guests)
                foreach (VIPRequestDefinition definition in guest.requests)
                    allCosts &= VIPPanelUI.FormatRequirements(definition).Contains("Materials: " + definition.requiredMaterials);
            Check("All 16 preview requests show their Materials cost", allCosts);

            const string cuisine = "blogger_local_cuisine";
            const string spa = "wedding_couples_spa";
            const string island = "blogger_island_experience";
            const string pool = "investor_pool_experience";
            Check("Offer preview shows Manager by actual staff name",
                VIPPanelUI.FormatRequirements(catalog.GetRequest(cuisine)).Contains("Chef"));
            Check("Offer preview shows specialist and Spa requirements",
                VIPPanelUI.FormatRequirements(catalog.GetRequest(island)).Contains("Captain") &&
                VIPPanelUI.FormatRequirements(catalog.GetRequest(spa)).Contains("Spa"));
            Check("Offer preview shows both required building and Manager",
                VIPPanelUI.FormatRequirements(catalog.GetRequest(pool)).Contains("Pool") &&
                VIPPanelUI.FormatRequirements(catalog.GetRequest(pool)).Contains("Lifeguard"));

            service.TryAccept("travel_blogger", 1, out _);
            VIPRequestDefinition def = catalog.GetRequest(cuisine);
            string missing = VIPPanelUI.FormatBoardConditions(VIPRequestState.MISSING, def, service.GetReadiness(cuisine));
            Check("MISSING row displays hard shortage and independent missing Manager",
                missing.Contains("missing 1") && missing.Contains("Chef: missing") &&
                missing.Contains($"Fix: {VIPService.DefaultMaterialCoinCost} Coins"));
            resort.coins = VIPService.DefaultMaterialCoinCost - 1;
            string unaffordable = VIPPanelUI.FormatBoardConditions(VIPRequestState.MISSING, def, service.GetReadiness(cuisine));
            Check("MISSING row displays the missing Coins for FIX", unaffordable.Contains("need 1 more"));
            resort.materials = 1;
            service.RefreshRequests();
            string ready = VIPPanelUI.FormatBoardConditions(VIPRequestState.READY, def, service.GetReadiness(cuisine));
            Check("READY row still displays missing soft role",
                !ready.Contains("missing 1") && ready.Contains("Chef: missing"));
            resort.managers.Add(BuildingType.Restaurant);
            string hired = VIPPanelUI.FormatBoardConditions(VIPRequestState.READY, def, service.GetReadiness(cuisine));
            Check("Hired role remains visible as a fulfilled requirement", hired.Contains("Chef: hired"));
            Check("READY row shows quality cap when a Manager is missing", ready.Contains("Max: 75%"));
            Check("READY row previews the optional boosted quality",
                ready.Contains("BOOST: 90%") && !hired.Contains("BOOST:"));
            Check("MISSING row does not offer a quality boost", !missing.Contains("BOOST:"));
            Check("Running row shows countdown and captured quality",
                VIPPanelUI.FormatExecutionConditions(new VIPRequest
                {
                    state = VIPRequestState.IN_PROGRESS, remainingSeconds = 4.2f, qualityPercent = 75
                }) == "Time left: 5s | Quality: 75%");
            Check("Completed row shows its final quality",
                VIPPanelUI.FormatExecutionConditions(new VIPRequest
                {
                    state = VIPRequestState.COMPLETED, qualityPercent = 100
                }) == "Quality: 100%");
            VIPVisitResult result = VIPService.CalculateVisitResult(195, 0, false);
            VIPResultPresentation presentation = VIPResultPresentation.FromVisit(
                catalog.GetGuest("travel_blogger"), result, 49, 50, 29,
                Resources.Load<ReputationMilestones>("ReputationMilestones"));
            Check("VIP result uses finalized guest, rating and completed regular requests",
                presentation.GuestId == "travel_blogger" && presentation.GuestName == "Travel Blogger" &&
                presentation.Stars == result.stars && presentation.SatisfactionPercent == result.satisfactionPercent &&
                presentation.CompletedRequests == 3 && presentation.TotalRequests == 3 &&
                presentation.BonusCompleted == result.bonusCompleted);
            Check("VIP result presents all rewards and caps Energy to actual available space",
                presentation.Coins == result.coins && presentation.Energy == 1 &&
                presentation.Materials == result.materials && presentation.Gems == result.gems &&
                presentation.ResortValue == result.resortValue && presentation.Reputation == result.reputation &&
                presentation.CurrentReputation == 29);
            Check("VIP result points to the next milestone after the projected Reputation",
                presentation.NextUnlockName == "Spa" && presentation.NextUnlockReputation == 45);
            VIPResultPresentation fullEnergy = VIPResultPresentation.FromVisit(
                catalog.GetGuest("travel_blogger"), result, 50, 50, 100, null);
            Check("VIP result displays zero Energy at cap and supports missing milestones",
                fullEnergy.Energy == 0 && string.IsNullOrEmpty(fullEnergy.NextUnlockName));
            Check("Completed request does not suggest paying Materials again",
                VIPPanelUI.FormatBoardConditions(VIPRequestState.COMPLETED, def, null) == "Request completed");
            Check("In-progress request does not suggest paying Materials again",
                VIPPanelUI.FormatBoardConditions(VIPRequestState.IN_PROGRESS, def, null) == "Service in progress");
        }
        catch (Exception exception)
        {
            failed++;
            Debug.LogException(exception, this);
        }
        Debug.Log($"VIP Presentation Results: {passed} PASSED, {failed} FAILED", this);
    }

    private void Check(string name, bool condition)
    {
        if (condition) { passed++; Debug.Log("[PASS] " + name, this); }
        else { failed++; Debug.LogError("[FAIL] " + name, this); }
    }
}
