using System;
using UnityEngine;

/// Run from component context menu outside Play Mode.
/// Rewarded video: the reward comes right after the whole video, only once. Leaving early, or an ad
/// that does not load or display, changes nothing. The reward itself can be any resource.
public sealed class RewardedVideoSmokeTest : MonoBehaviour
{
    private const int MaxEnergy = 50;

    [ContextMenu("Rewarded Video/Run Rewarded Video Tests")]
    public void RunTests()
    {
        int passed = 0, failed = 0;

        Check("Energy reward adds only Energy", () => GivesOnly(RewardType.Energy, 5, 0, 0, 0, 0, 0), ref passed, ref failed);
        Check("Coins reward adds only Coins", () => GivesOnly(RewardType.Coins, 0, 5, 0, 0, 0, 0), ref passed, ref failed);
        Check("Materials reward adds only Materials", () => GivesOnly(RewardType.Materials, 0, 0, 5, 0, 0, 0), ref passed, ref failed);
        Check("Gems reward adds only Gems", () => GivesOnly(RewardType.Gems, 0, 0, 0, 5, 0, 0), ref passed, ref failed);
        Check("Resort Value reward adds only Resort Value", () => GivesOnly(RewardType.ResortValue, 0, 0, 0, 0, 5, 0), ref passed, ref failed);
        Check("Reputation reward adds only Reputation", () => GivesOnly(RewardType.Reputation, 0, 0, 0, 0, 0, 5), ref passed, ref failed);

        Check("Energy stops at its maximum", () =>
        {
            var data = new ResortData { energy = 48 };
            bool given = new ResourceReward(RewardType.Energy, 5).TryAddTo(data, MaxEnergy, out int added, out _);
            return given && data.energy == 50 && added == 2;
        }, ref passed, ref failed);

        Check("Energy above the maximum is never lowered", () =>
        {
            var data = new ResortData { energy = 60 };
            bool given = new ResourceReward(RewardType.Energy, 5).TryAddTo(data, MaxEnergy, out int added, out _);
            return given && data.energy == 60 && added == 0;
        }, ref passed, ref failed);

        Check("A reward of 0 fails and changes nothing", () =>
        {
            var data = new ResortData { coins = 10 };
            bool given = new ResourceReward(RewardType.Coins, 0).TryAddTo(data, MaxEnergy, out _, out string error);
            return !given && error == "Invalid reward." && data.coins == 10;
        }, ref passed, ref failed);

        Check("A reward over the resource limit fails and changes nothing", () =>
        {
            var data = new ResortData { coins = int.MaxValue - 1 };
            bool given = new ResourceReward(RewardType.Coins, 5).TryAddTo(data, MaxEnergy, out _, out string error);
            return !given && error == "Reward exceeds the resource limit." && data.coins == int.MaxValue - 1;
        }, ref passed, ref failed);

        Check("The ad loads, plays and gives the reward before it is confirmed", () =>
        {
            var run = new AdRun(DemoAdResult.Works);
            run.Manager.Advance(1f);
            run.Manager.Advance(2.5f);
            run.Manager.Advance(2.5f);
            bool granted = run.Manager.State == RewardedAdState.REWARD_GRANTED && run.Data.energy == 7;
            run.Manager.CloseRewardDetails();
            return granted && run.Data.energy == 7 && run.States == "LOADING PLAYING REWARD_GRANTED COMPLETED ";
        }, ref passed, ref failed);

        Check("No reward before the video ends", () =>
        {
            var run = new AdRun(DemoAdResult.Works);
            run.Manager.Advance(1f);
            run.Manager.Advance(4.9f);
            return run.Manager.State == RewardedAdState.PLAYING && run.Manager.Progress > 0.9f &&
                   run.Manager.Progress < 1f && run.Data.energy == 2;
        }, ref passed, ref failed);

        Check("The reward is given only once", () =>
        {
            var run = new AdRun(DemoAdResult.Works);
            run.Manager.Advance(1f);
            run.Manager.Advance(5f);
            run.Manager.Advance(5f);
            run.Manager.RequestAd();
            run.Manager.Advance(10f);
            run.Manager.CloseAd();
            return run.Manager.State == RewardedAdState.REWARD_GRANTED && run.Data.energy == 7;
        }, ref passed, ref failed);

        Check("Leaving early fails and gives nothing, also later", () =>
        {
            var run = new AdRun(DemoAdResult.Works);
            run.Manager.Advance(1f);
            run.Manager.Advance(3f);
            run.Manager.CloseAd();
            run.Manager.Advance(10f);
            return run.Data.energy == 2 && run.States == "LOADING PLAYING FAILED " &&
                   run.Manager.Error == "The video was not finished.";
        }, ref passed, ref failed);

        Check("An ad that does not load fails and gives nothing", () =>
        {
            var run = new AdRun(DemoAdResult.LoadFails);
            run.Manager.Advance(1f);
            run.Manager.Advance(10f);
            return run.Data.energy == 2 && run.States == "LOADING FAILED " && !string.IsNullOrEmpty(run.Manager.Error);
        }, ref passed, ref failed);

        Check("An ad that cannot be displayed fails and gives nothing", () =>
        {
            var run = new AdRun(DemoAdResult.DisplayFails);
            run.Manager.Advance(1f);
            run.Manager.Advance(10f);
            return run.Data.energy == 2 && run.States == "LOADING FAILED " && !string.IsNullOrEmpty(run.Manager.Error);
        }, ref passed, ref failed);

        Check("A reward that cannot be added ends as an error", () =>
        {
            var run = new AdRun(DemoAdResult.Works, new ResourceReward(RewardType.Coins, 5));
            run.Data.coins = int.MaxValue;
            run.Manager.Advance(1f);
            run.Manager.Advance(5f);
            return run.Manager.State == RewardedAdState.FAILED && run.Data.coins == int.MaxValue;
        }, ref passed, ref failed);

        Check("The wave waits for the video and continues after it", () =>
        {
            var session = new ResortSession(ResortData.CreatePrototypeStart(0, 2, 0));
            session.TryStartWave();
            session.TryBeginWave();
            bool paused = session.TryPauseWave() && session.Phase == ResortPhase.WAVE_PAUSED;
            return paused && session.TryResumeWave() && session.Phase == ResortPhase.WAVE_ACTIVE;
        }, ref passed, ref failed);

        Check("The settings are complete", SettingsAreComplete, ref passed, ref failed);

        if (failed == 0) Debug.Log($"Rewarded video tests: {passed} passed, {failed} failed.", this);
        else Debug.LogError($"Rewarded video tests: {passed} passed, {failed} failed.", this);
    }

    // One requested ad (1 s of loading, 5 s of video) for a resort with 2 Energy.
    private sealed class AdRun
    {
        public readonly ResortData Data = new ResortData { energy = 2 };
        public readonly RewardedAdManager Manager;
        public string States = "";

        public AdRun(DemoAdResult result, ResourceReward reward = null)
        {
            if (reward == null) reward = new ResourceReward(RewardType.Energy, 5);
            Manager = new RewardedAdManager(new DemoRewardedAd(1f, 5f, result), reward, Add);
            Manager.StateChanged += state => States += state + " ";
            Manager.RequestAd();
        }

        private bool Add(RewardType type, int amount, out string error) =>
            new ResourceReward(type, amount).TryAddTo(Data, MaxEnergy, out _, out error);
    }

    private static bool GivesOnly(RewardType type, int energy, int coins, int materials, int gems,
        int resortValue, int reputation)
    {
        var data = new ResortData();
        bool given = new ResourceReward(type, 5).TryAddTo(data, MaxEnergy, out int added, out string error);
        return given && error == null && added == 5 && data.energy == energy && data.coins == coins &&
               data.materials == materials && data.gems == gems && data.resortValue == resortValue &&
               data.reputation == reputation;
    }

    private static bool SettingsAreComplete()
    {
        RewardedVideoSettings settings = Resources.Load<RewardedVideoSettings>("RewardedVideoSettings");
        if (settings == null || settings.ScreenPrefab == null || settings.BoostReward.Amount < 1) return false;
        foreach (RewardType type in Enum.GetValues(typeof(RewardType)))
        {
            RewardedVideoSettings.RewardLook look = settings.GetLook(type);
            if (look == null || look.icon == null || string.IsNullOrEmpty(look.displayName)) return false;
        }
        return true;
    }

    private static void Check(string name, Func<bool> test, ref int passed, ref int failed)
    {
        bool ok;
        try
        {
            ok = test();
        }
        catch (Exception exception)
        {
            Debug.LogError($"[FAIL] {name}: {exception}");
            failed++;
            return;
        }

        if (ok)
        {
            passed++;
            Debug.Log("[PASS] " + name);
        }
        else
        {
            failed++;
            Debug.LogError("[FAIL] " + name);
        }
    }
}
