using System;
using System.Linq;
using UnityEngine;

public sealed class VIPDataModelsSmokeTest : MonoBehaviour
{
    private void Start() => RunTests();

    [ContextMenu("Run VIP Data Models Tests")]
    public void RunTests()
    {
        int passed = 0;
        int failed = 0;
        TextAsset asset = Resources.Load<TextAsset>("VIPGuests");
        Check("VIPGuests.json found", asset != null, ref passed, ref failed);
        if (asset == null) return;

        try
        {
            VIPCatalog catalog = JsonUtility.FromJson<VIPCatalog>(asset.text);
            catalog.Validate();
            Check("Valid VIP catalog", true, ref passed, ref failed);
            Check("Four VIP guests", catalog.guests.Length == 4, ref passed, ref failed);
            Check("16 unique requests", catalog.guests.SelectMany(g => g.requests)
                .Select(r => r.id).Distinct().Count() == 16, ref passed, ref failed);
            Check("Three regular and one bonus per guest", catalog.guests.All(g =>
                g.requests.Count(r => !r.isBonus) == 3 && g.requests.Count(r => r.isBonus) == 1),
                ref passed, ref failed);
            Check("Unlock waves 1, 3, 5, 7", catalog.guests.Select(g => g.unlockAfterWave)
                .SequenceEqual(new[] { 1, 3, 5, 7 }), ref passed, ref failed);
            Check("Unlock boundaries", catalog.guests.All(g =>
                !g.IsUnlocked(g.unlockAfterWave - 1) && g.IsUnlocked(g.unlockAfterWave)),
                ref passed, ref failed);
            Check("Regular Materials total = 14", catalog.guests.SelectMany(g => g.requests)
                .Where(r => !r.isBonus).Sum(r => r.requiredMaterials) == 14, ref passed, ref failed);
            Check("Bonus Materials total = 4", catalog.guests.SelectMany(g => g.requests)
                .Where(r => r.isBonus).Sum(r => r.requiredMaterials) == 4, ref passed, ref failed);
            Check("First request costs no Materials",
                catalog.GetRequest("blogger_welcome_tour").requiredMaterials == 0, ref passed, ref failed);
            Check("Spa requested by two guest types", catalog.guests.Count(g =>
                g.requests.Any(r => r.requiresSpa)) == 2, ref passed, ref failed);
            Check("Manager roles use BuildingType", catalog.GetRequest("blogger_local_cuisine")
                .GetRequiredManagers().SequenceEqual(new[] { BuildingType.Restaurant }), ref passed, ref failed);
            Check("Specialist roles use SpecialistType", catalog.GetRequest("blogger_island_experience")
                .GetRequiredSpecialists().SequenceEqual(new[] { SpecialistType.Captain }), ref passed, ref failed);
            Check("Building prerequisites are separate", catalog.GetRequest("influencer_ocean_view_shoot")
                .GetRequiredBuildings().SequenceEqual(new[] { BuildingType.Bungalows }), ref passed, ref failed);
            Check("Request lookup and ownership", catalog.GetGuestForRequest("wedding_couples_spa")?.id
                == "wedding_couple" && catalog.GetRequest("unknown") == null, ref passed, ref failed);
            
            VIPData data = new VIPData();
            data.offers.Add(new VIPOfferData { guestId = "travel_blogger", state = VIPOfferState.ACCEPTED });
            data.requests.Add(new VIPRequest { requestId = "blogger_welcome_tour", state = VIPRequestState.READY });
            VIPData restored = JsonUtility.FromJson<VIPData>(JsonUtility.ToJson(data));
            Check("Runtime data JSON round-trip", restored != null &&
                restored.offers.Count == 1 && restored.requests.Count == 1 &&
                restored.offers[0].guestId == "travel_blogger" &&
                restored.offers[0].state == VIPOfferState.ACCEPTED &&
                restored.requests[0].requestId == "blogger_welcome_tour" &&
                restored.requests[0].state == VIPRequestState.READY, ref passed, ref failed);

            VIPCatalog duplicate = JsonUtility.FromJson<VIPCatalog>(asset.text);
            duplicate.guests[1].requests[0].id = duplicate.guests[0].requests[0].id;
            Check("Reject duplicate request ID", Rejected(duplicate), ref passed, ref failed);

            VIPCatalog invalidRole = JsonUtility.FromJson<VIPCatalog>(asset.text);
            invalidRole.guests[0].requests[0].requiredManagers = new[] { "UnknownRole" };
            Check("Reject invalid Manager", Rejected(invalidRole), ref passed, ref failed);

            VIPCatalog negativeCost = JsonUtility.FromJson<VIPCatalog>(asset.text);
            negativeCost.guests[0].requests[0].requiredMaterials = -1;
            Check("Reject negative Materials cost", Rejected(negativeCost), ref passed, ref failed);

            VIPCatalog invalidBonus = JsonUtility.FromJson<VIPCatalog>(asset.text);
            invalidBonus.guests[0].requests[0].isBonus = true;
            Check("Reject multiple bonus requests", Rejected(invalidBonus), ref passed, ref failed);
        }
        catch (Exception exception)
        {
            failed++;
            Debug.LogException(exception, this);
        }
        Debug.Log($"VIP Data Models Results: {passed} PASSED, {failed} FAILED", this);
    }

    private static bool Rejected(VIPCatalog catalog)
    {
        try { catalog.Validate(); return false; }
        catch (ArgumentException) { return true; }
    }

    private void Check(string name, bool condition, ref int passed, ref int failed)
    {
        if (condition)
        {
            passed++;
            Debug.Log($"[PASS] {name}", this);
        }
        else
        {
            failed++;
            Debug.LogError($"[FAIL] {name}", this);
        }
    }
}
