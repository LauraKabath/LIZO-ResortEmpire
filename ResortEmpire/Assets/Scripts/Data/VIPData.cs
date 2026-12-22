using System;
using System.Collections.Generic;

// Persisted states: do not reorder or rename these enums after saves exist.
public enum VIPOfferState
{
    UNDECIDED = 0,
    DEFERRED = 1,
    ACCEPTED = 2,
    DECLINED = 3
}

public enum VIPRequestState
{
    MISSING = 0,
    READY = 1,
    IN_PROGRESS = 2,
    COMPLETED = 3
}

[Serializable]
public sealed class VIPOfferData
{
    public string guestId;
    public VIPOfferState state = VIPOfferState.UNDECIDED;
    public bool visitFinalized;
    public bool rewardsClaimed;
    public VIPVisitResult result;
}

[Serializable]
public sealed class VIPVisitResult
{
    public int satisfactionPercent;
    public int stars;
    public bool bonusCompleted;
    public int coins, energy, materials, gems, resortValue, reputation;
}

[Serializable]
public sealed class VIPRequest
{
    public string requestId;
    public VIPRequestState state = VIPRequestState.MISSING;
    public float remainingSeconds;
    public int qualityPercent;
    public bool qualityBoostUsed;
    public bool speedUpUsed;
}

[Serializable]
public sealed class VIPData
{
    public List<VIPOfferData> offers = new List<VIPOfferData>();
    public List<VIPRequest> requests = new List<VIPRequest>();
}
