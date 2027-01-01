using System;

// How the simulated ad behaves, so every path can be tried without a real ad.
public enum DemoAdResult
{
    Works,
    LoadFails,
    DisplayFails
}

// Stands in for a real rewarded ad and reports the same events as LevelPlayRewardedAd, so that class
// can take its place later. Nothing is downloaded or played; time alone moves it forward.
public sealed class DemoRewardedAd
{
    private enum Step
    {
        Idle,
        Loading,
        Ready,
        Playing,
        Ended
    }

    private readonly float loadingSeconds;
    private readonly float videoSeconds;
    private readonly DemoAdResult result;
    private Step step = Step.Idle;
    private float elapsedSeconds;

    public event Action OnAdLoaded;
    public event Action<string> OnAdLoadFailed;
    public event Action OnAdDisplayed;
    public event Action<string> OnAdDisplayFailed;
    public event Action OnAdRewarded;
    public event Action OnAdClosed;

    // How much of the video has been watched: 0 = nothing yet, 1 = all of it.
    public float Progress { get; private set; }

    public DemoRewardedAd(float loadingSeconds, float videoSeconds, DemoAdResult result)
    {
        this.loadingSeconds = Math.Max(0f, loadingSeconds);
        this.videoSeconds = Math.Max(0.1f, videoSeconds);
        this.result = result;
    }

    public void LoadAd()
    {
        if (step != Step.Idle) return;
        step = Step.Loading;
        elapsedSeconds = 0f;
    }

    public void ShowAd()
    {
        if (step != Step.Ready) return;
        if (result == DemoAdResult.DisplayFails)
        {
            step = Step.Ended;
            OnAdDisplayFailed?.Invoke("The video could not be played.");
            return;
        }

        step = Step.Playing;
        elapsedSeconds = 0f;
        OnAdDisplayed?.Invoke();
    }

    // The player leaves before the end.
    public void CloseAd()
    {
        if (step != Step.Playing) return;
        step = Step.Ended;
        OnAdClosed?.Invoke();
    }

    public void Advance(float seconds)
    {
        if (seconds <= 0f) return;
        elapsedSeconds += seconds;

        if (step == Step.Loading && elapsedSeconds >= loadingSeconds)
        {
            FinishLoading();
        }
        else if (step == Step.Playing)
        {
            Progress = Math.Min(1f, elapsedSeconds / videoSeconds);
            if (elapsedSeconds < videoSeconds) return;
            step = Step.Ended;
            OnAdRewarded?.Invoke();
        }
    }

    private void FinishLoading()
    {
        if (result == DemoAdResult.LoadFails)
        {
            step = Step.Ended;
            OnAdLoadFailed?.Invoke("No video is available right now.");
            return;
        }

        step = Step.Ready;
        OnAdLoaded?.Invoke();
    }
}
