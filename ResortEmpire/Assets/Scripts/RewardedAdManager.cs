using System;

// The states of one rewarded ad, from the moment the player agreed to watch it.
public enum RewardedAdState
{
    LOADING,
    PLAYING,
    REWARD_GRANTED, // Watched to the end: the player already has the reward and sees what it was.
    FAILED,         // Did not load, did not play, or the player left before the end. No reward.
    COMPLETED       // The player closed the reward details.
}

// Runs one rewarded ad: loads it, shows it and gives the reward as soon as it was watched to the end.
// RewardedAdUI follows StateChanged, GameController adds the resources.
public sealed class RewardedAdManager
{
    // Returns false and the reason when the resources could not be added.
    public delegate bool AddResources(RewardType type, int amount, out string error);

    private readonly DemoRewardedAd ad;
    private readonly AddResources addResources;
    private bool requested;

    public event Action<RewardedAdState> StateChanged;

    public ResourceReward Reward { get; }
    public RewardedAdState State { get; private set; } = RewardedAdState.LOADING;
    public string Error { get; private set; } // Why there is no reward. Only in FAILED.
    public float Progress => ad.Progress;

    public RewardedAdManager(DemoRewardedAd ad, ResourceReward reward, AddResources addResources)
    {
        this.ad = ad ?? throw new ArgumentNullException(nameof(ad));
        Reward = reward ?? throw new ArgumentNullException(nameof(reward));
        this.addResources = addResources ?? throw new ArgumentNullException(nameof(addResources));

        ad.OnAdLoaded += HandleAdLoaded;
        ad.OnAdLoadFailed += Fail;
        ad.OnAdDisplayed += HandleAdDisplayed;
        ad.OnAdDisplayFailed += Fail;
        ad.OnAdRewarded += HandleAdRewarded;
        ad.OnAdClosed += HandleAdClosed;
    }

    public void RequestAd()
    {
        if (requested) return;
        requested = true;
        SetState(RewardedAdState.LOADING);
        ad.LoadAd();
    }

    // Moves the simulated ad forward. A real ad runs on its own.
    public void Advance(float seconds) => ad.Advance(seconds);

    public void CloseAd() => ad.CloseAd();

    public void CloseRewardDetails()
    {
        if (State == RewardedAdState.REWARD_GRANTED) SetState(RewardedAdState.COMPLETED);
    }

    private void HandleAdLoaded() => ad.ShowAd();

    private void HandleAdDisplayed() => SetState(RewardedAdState.PLAYING);

    private void HandleAdClosed()
    {
        // Closing after the reward was given must not take anything back.
        if (State == RewardedAdState.PLAYING) Fail("The video was not finished.");
    }

    private void HandleAdRewarded()
    {
        // The reward is given once, even if the ad reported it again.
        if (State != RewardedAdState.PLAYING) return;
        if (addResources(Reward.Type, Reward.Amount, out string error))
            SetState(RewardedAdState.REWARD_GRANTED);
        else
            Fail(error);
    }

    private void Fail(string error)
    {
        Error = error;
        SetState(RewardedAdState.FAILED);
    }

    private void SetState(RewardedAdState state)
    {
        State = state;
        StateChanged?.Invoke(state);
    }
}
