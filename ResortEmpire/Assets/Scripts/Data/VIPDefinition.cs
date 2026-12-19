using System;
using System.Collections.Generic;

// Static VIP content, loaded from Resources/VIPGuests.json.
// Stable IDs are used in saves. Display names can change without breaking saves.
[Serializable]
public sealed class VIPGuestDefinition
{
    public string id;
    public string displayName;
    public int unlockAfterWave;
    public VIPRequestDefinition[] requests;

    public bool IsUnlocked(int completedWaves) => completedWaves >= unlockAfterWave;
}

[Serializable]
public sealed class VIPRequestDefinition
{
    public string id;
    public string displayName;
    public int requiredMaterials;
    public bool isBonus;
    
    public string[] requiredManagers;
    public string[] requiredSpecialists;
    public string[] requiredBuildings;
    public bool requiresSpa;

    public BuildingType[] GetRequiredManagers() =>
        ParseRoles<BuildingType>(requiredManagers, "Manager");

    public SpecialistType[] GetRequiredSpecialists() =>
        ParseRoles<SpecialistType>(requiredSpecialists, "Specialist");

    public BuildingType[] GetRequiredBuildings() =>
        ParseRoles<BuildingType>(requiredBuildings, "building");

    internal void Validate()
    {
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(displayName))
            throw new ArgumentException("VIP requests need a stable ID and display name.");
        if (requiredMaterials < 0)
            throw new ArgumentException($"{id}: Materials cannot be negative.");

        // Also reject duplicate, numeric or unknown role names in the JSON.
        foreach (BuildingType manager in GetRequiredManagers())
            ValidateWaveBuilding(manager);
        foreach (BuildingType building in GetRequiredBuildings())
            ValidateWaveBuilding(building);
        GetRequiredSpecialists();
    }

    private static void ValidateWaveBuilding(BuildingType type)
    {
        switch (type)
        {
            case BuildingType.Reception:
            case BuildingType.Restaurant:
            case BuildingType.BeachBar:
            case BuildingType.Pool:
            case BuildingType.Bungalows:
                return;
            default:
                throw new ArgumentException($"{type} is not a supported VIP wave-building prerequisite.");
        }
    }

    private T[] ParseRoles<T>(string[] names, string kind) where T : struct, Enum
    {
        if (names == null)
            throw new ArgumentException($"{id}: missing {kind} list (use [] if none).");

        var values = new T[names.Length];
        var seen = new HashSet<T>();
        for (int i = 0; i < names.Length; i++)
        {
            string name = names[i];
            if (string.IsNullOrWhiteSpace(name) ||
                !Enum.TryParse(name, false, out T parsed) ||
                !string.Equals(Enum.GetName(typeof(T), parsed), name, StringComparison.Ordinal) ||
                !seen.Add(parsed))
                throw new ArgumentException($"{id}: invalid or duplicate {kind} '{name}'.");
            values[i] = parsed;
        }
        return values;
    }
}

[Serializable]
public sealed class VIPCatalog
{
    public VIPGuestDefinition[] guests;

    public void Validate()
    {
        if (guests == null || guests.Length != 4)
            throw new ArgumentException("Configure exactly four MVP VIP guests.");

        var guestIds = new HashSet<string>(StringComparer.Ordinal);
        var requestIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (VIPGuestDefinition guest in guests)
        {
            if (guest == null || string.IsNullOrWhiteSpace(guest.id) ||
                string.IsNullOrWhiteSpace(guest.displayName) || guest.unlockAfterWave < 1)
                throw new ArgumentException("Each VIP guest needs an ID, name and positive unlock wave.");
            if (!guestIds.Add(guest.id))
                throw new ArgumentException($"Duplicate VIP guest ID: {guest.id}.");
            if (guest.requests == null || guest.requests.Length != 4)
                throw new ArgumentException($"{guest.id}: configure three regular requests and one bonus.");

            int bonusCount = 0;
            foreach (VIPRequestDefinition request in guest.requests)
            {
                if (request == null)
                    throw new ArgumentException($"{guest.id}: missing VIP request.");
                request.Validate();
                if (!requestIds.Add(request.id))
                    throw new ArgumentException($"Duplicate VIP request ID: {request.id}.");
                if (request.isBonus) bonusCount++;
            }
            if (bonusCount != 1)
                throw new ArgumentException($"{guest.id}: exactly one bonus request is required.");
        }
    }

    public VIPGuestDefinition GetGuest(string guestId) =>
        Array.Find(guests, guest => guest.id == guestId);

    public VIPRequestDefinition GetRequest(string requestId)
    {
        foreach (VIPGuestDefinition guest in guests)
        {
            VIPRequestDefinition request = Array.Find(guest.requests, item => item.id == requestId);
            if (request != null) return request;
        }
        return null;
    }

    public VIPGuestDefinition GetGuestForRequest(string requestId)
    {
        foreach (VIPGuestDefinition guest in guests)
            if (Array.Exists(guest.requests, item => item.id == requestId))
                return guest;
        return null;
    }
}
