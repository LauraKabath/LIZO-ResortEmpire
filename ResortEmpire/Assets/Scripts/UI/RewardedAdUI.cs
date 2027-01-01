using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Full-screen window of a rewarded ad: loading, the simulated video, then the reward or an error.
// Created by GameController; it removes itself when it closes. The prefab owns the look, and the
// reward's icon, name and colour come from RewardedVideoSettings.
[DisallowMultipleComponent]
public sealed class RewardedAdUI : MonoBehaviour
{
    // After the app was in the background one frame can be very long. It must not skip the video.
    private const float MaximumFrameSeconds = 0.1f;

    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text messageText;

    [Header("Reward")]
    [SerializeField] private GameObject rewardRoot;
    [SerializeField] private Image rewardIcon;
    [SerializeField] private TMP_Text rewardText;
    [Tooltip("Shown only together with the reward the player has just received.")]
    [SerializeField] private GameObject celebrationRoot;

    [Header("Video")]
    [Tooltip("Shown in place of the reward while the video loads and when it fails.")]
    [SerializeField] private GameObject videoIcon;
    [SerializeField] private GameObject progressRoot;
    [Tooltip("Its width follows how much of the video has been watched.")]
    [SerializeField] private RectTransform progressFill;

    [Header("Buttons")]
    [Tooltip("Closes the reward details or the error.")]
    [SerializeField] private Button okButton;
    [Tooltip("Leaves the video early, without the reward.")]
    [SerializeField] private Button closeButton;

    [Header("Texts")]
    [SerializeField] private string loadingTitle = "DEMO VIDEO";
    [SerializeField] private string loadingMessage = "Loading...";
    [SerializeField] private string playingTitle = "DEMO VIDEO";
    [SerializeField] private string playingMessage = "Watch to the end to get your reward.";
    [SerializeField] private string rewardTitle = "YOU RECEIVED";
    [SerializeField] private string rewardMessage = "Thanks for watching!";
    [SerializeField] private string errorTitle = "NO REWARD THIS TIME";
    [Tooltip("{0} is the reason.")]
    [SerializeField] private string errorFormat = "{0} You can keep playing.";
    [Tooltip("{0} is the amount, {1} the reward's name.")]
    [SerializeField] private string rewardFormat = "+{0} {1}";

    private GameController game;
    private RewardedAdManager manager;

    private void Awake()
    {
        if (okButton != null) okButton.onClick.AddListener(OnOkClicked);
        if (closeButton != null) closeButton.onClick.AddListener(OnCloseClicked);
    }

    private void OnDestroy()
    {
        if (okButton != null) okButton.onClick.RemoveListener(OnOkClicked);
        if (closeButton != null) closeButton.onClick.RemoveListener(OnCloseClicked);
        if (manager != null) manager.StateChanged -= HandleStateChanged;
    }

    // The player has accepted the offer on a BOOST button.
    public void Open(GameController controller, RewardedAdManager adManager, RewardedVideoSettings settings)
    {
        game = controller;
        manager = adManager;
        SetReward(adManager.Reward, settings.GetLook(adManager.Reward.Type));
        manager.StateChanged += HandleStateChanged;
        manager.RequestAd();
    }

    private void Update()
    {
        if (manager == null) return;
        manager.Advance(Mathf.Min(Time.unscaledDeltaTime, MaximumFrameSeconds));
        ShowProgress();
    }

    private void HandleStateChanged(RewardedAdState state)
    {
        switch (state)
        {
            case RewardedAdState.LOADING:
                ShowLoading();
                break;
            case RewardedAdState.PLAYING:
                DisplayAd();
                break;
            case RewardedAdState.REWARD_GRANTED:
                ShowRewardDetails();
                break;
            case RewardedAdState.FAILED:
                ShowAdError(manager.Error);
                break;
            case RewardedAdState.COMPLETED:
                CloseWindow();
                break;
        }
    }

    // There is nothing to leave yet, and loading always ends by itself, so no button is shown.
    private void ShowLoading()
    {
        SetTexts(loadingTitle, loadingMessage);
        ShowParts(reward: false, progress: false, ok: false, close: false);
    }

    private void DisplayAd()
    {
        SetTexts(playingTitle, playingMessage);
        ShowParts(reward: true, progress: true, ok: false, close: true);
        ShowProgress();
    }

    private void ShowRewardDetails()
    {
        SetTexts(rewardTitle, rewardMessage);
        ShowParts(reward: true, progress: false, ok: true, close: false);
        SetActive(celebrationRoot, true);
    }

    private void ShowAdError(string error)
    {
        SetTexts(errorTitle, string.Format(errorFormat, error));
        ShowParts(reward: false, progress: false, ok: true, close: false);
    }

    private void ShowParts(bool reward, bool progress, bool ok, bool close)
    {
        SetActive(rewardRoot, reward);
        SetActive(videoIcon, !reward);
        SetActive(progressRoot, progress);
        SetActive(celebrationRoot, false);
        if (okButton != null) SetActive(okButton.gameObject, ok);
        if (closeButton != null) SetActive(closeButton.gameObject, close);
    }

    private void SetReward(ResourceReward reward, RewardedVideoSettings.RewardLook look)
    {
        string displayName = reward.Type.ToString();
        if (look != null && !string.IsNullOrEmpty(look.displayName)) displayName = look.displayName;

        if (rewardText != null)
        {
            rewardText.text = string.Format(rewardFormat, reward.Amount, displayName);
            if (look != null) rewardText.color = look.color;
        }

        if (rewardIcon != null)
        {
            bool hasIcon = look != null && look.icon != null;
            rewardIcon.gameObject.SetActive(hasIcon);
            if (hasIcon) rewardIcon.sprite = look.icon;
        }
    }

    private void ShowProgress()
    {
        if (progressFill == null || manager == null) return;
        progressFill.anchorMin = Vector2.zero;
        progressFill.anchorMax = new Vector2(manager.Progress, 1f);
        progressFill.offsetMin = Vector2.zero;
        progressFill.offsetMax = Vector2.zero;
    }

    private void SetTexts(string title, string message)
    {
        if (titleText != null) titleText.text = title;
        if (messageText != null) messageText.text = message;
    }

    private static void SetActive(GameObject target, bool active)
    {
        if (target != null && target.activeSelf != active) target.SetActive(active);
    }

    private void OnCloseClicked()
    {
        if (manager != null) manager.CloseAd();
    }

    private void OnOkClicked()
    {
        if (manager == null) return;
        if (manager.State == RewardedAdState.FAILED)
            CloseWindow(); // The error was read.
        else
            manager.CloseRewardDetails();
    }

    private void CloseWindow()
    {
        if (manager == null) return;
        manager.StateChanged -= HandleStateChanged;
        manager = null;
        game.CloseRewardedVideo();
        Destroy(gameObject);
    }
}
