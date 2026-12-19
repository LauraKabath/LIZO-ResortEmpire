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
}

[Serializable]
public sealed class VIPRequest
{
    public string requestId;
    public VIPRequestState state = VIPRequestState.MISSING;
}

[Serializable]
public sealed class VIPData
{
    public List<VIPOfferData> offers = new List<VIPOfferData>();
    public List<VIPRequest> requests = new List<VIPRequest>();
}
