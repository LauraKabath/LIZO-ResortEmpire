using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[Serializable]
public sealed class VIPResultPresentation
{
    public string GuestId;
    public string GuestName;
    public int Stars;
    public int CompletedRequests;
    public int TotalRequests = 3;
    public bool BonusCompleted;
    public float SatisfactionPercent;
    public int Coins, Energy, Materials, Gems, ResortValue, Reputation;
    public int CurrentReputation;
    public string NextUnlockName;
    public int NextUnlockReputation;

    // Finalization guarantees that every regular request has been completed.
    public static VIPResultPresentation FromVisit(VIPGuestDefinition guest, VIPVisitResult result,
        int currentEnergy, int maxEnergy, int currentReputation, ReputationMilestones milestones)
    {
        if (guest == null) throw new ArgumentNullException(nameof(guest));
        if (result == null) throw new ArgumentNullException(nameof(result));
        int regularCount = guest.requests.Count(request => !request.isBonus);
        var next = milestones == null ? null : milestones.GetSorted().FirstOrDefault(
            milestone => milestone.unlocksBuilding &&
                milestone.requiredReputation > (long)currentReputation + result.reputation);
        return new VIPResultPresentation
        {
            GuestId = guest.id, GuestName = guest.displayName,
            Stars = result.stars, CompletedRequests = regularCount, TotalRequests = regularCount,
            BonusCompleted = result.bonusCompleted, SatisfactionPercent = result.satisfactionPercent,
            Coins = result.coins, Energy = Math.Min(result.energy, Math.Max(0, maxEnergy - currentEnergy)),
            Materials = result.materials, Gems = result.gems, ResortValue = result.resortValue,
            Reputation = result.reputation, CurrentReputation = currentReputation,
            NextUnlockName = next?.title, NextUnlockReputation = next?.requiredReputation ?? 0
        };
    }
}

[DisallowMultipleComponent]
public sealed class VIPResultPanelUI : MonoBehaviour
{
    [SerializeField] private RectTransform panelRoot;
    [SerializeField] private Image portrait, starsImage;
    [SerializeField] private Texture2D portraitSheet;
    [SerializeField] private Sprite[] ratingSprites;
    [SerializeField] private TMP_Text titleText, guestName, requestsText, bonusText, satisfactionText;
    [SerializeField] private TMP_Text coinsText, energyText, materialsText, gemsText, resortValueText, reputationText;
    [SerializeField] private TMP_Text progressText, feedbackText;
    [SerializeField] private Button claimButton;
    private Func<bool> claim;
    private Sprite currentPortrait;
    private bool claiming;
    public bool IsOpen => gameObject.activeInHierarchy;

    private void Awake()
    {
        claimButton.onClick.AddListener(Claim);
        claimButton.interactable = false;
    }

    private void OnEnable() => FitPanel();
    private void OnRectTransformDimensionsChange() => FitPanel();

    private void FitPanel()
    {
        RectTransform container = transform as RectTransform;
        if (panelRoot == null || container == null) return;
        Vector2 available = container.rect.size - new Vector2(32f, 32f);
        Vector2 size = panelRoot.rect.size;
        if (available.x <= 0 || available.y <= 0 || size.x <= 0 || size.y <= 0) return;
        panelRoot.localScale = Vector3.one * Mathf.Min(1f, available.x / size.x, available.y / size.y);
    }

    public void Show(VIPResultPresentation result, Func<bool> claimRewards)
    {
        if (result == null) throw new ArgumentNullException(nameof(result));
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        claim = claimRewards;
        claiming = false;
        int stars = Mathf.Clamp(result.Stars, 1, 5);
        titleText.text = "VIP VISIT COMPLETE!";
        guestName.text = result.GuestName ?? "";
        starsImage.sprite = ratingSprites != null && ratingSprites.Length >= stars ? ratingSprites[stars - 1] : null;
        starsImage.enabled = starsImage.sprite != null;
        int total = Mathf.Max(0, result.TotalRequests);
        requestsText.text = $"Requests: {Mathf.Clamp(result.CompletedRequests, 0, total)} / {total}";
        bonusText.text = result.BonusCompleted ? "Bonus: Completed" : "Bonus: Not completed";
        satisfactionText.text = $"Satisfaction: {Mathf.Clamp(result.SatisfactionPercent, 0, 100):0}%";
        coinsText.text = $"+{result.Coins} Coins";
        energyText.text = $"+{result.Energy} Energy";
        materialsText.text = $"+{result.Materials} Materials";
        gemsText.text = $"+{result.Gems} Gems";
        resortValueText.text = $"+{result.ResortValue} Resort Value";
        reputationText.text = $"+{result.Reputation} Reputation";
        long projected = (long)result.CurrentReputation + result.Reputation;
        progressText.text = string.IsNullOrEmpty(result.NextUnlockName)
            ? $"Reputation after claim: {projected}"
            : $"Reputation after claim: {projected} / {result.NextUnlockReputation} - {result.NextUnlockName}";
        feedbackText.text = claim == null ? "Rewards are unavailable." : "";
        claimButton.interactable = claim != null;
        SetPortrait(result.GuestId);
        FitPanel();
    }

    public void Close()
    {
        claim = null;
        gameObject.SetActive(false);
    }

    private void Claim()
    {
        if (claiming || claim == null) return;
        claiming = true;
        claimButton.interactable = false;
        try
        {
            if (claim()) { Close(); return; }
            feedbackText.text = "Rewards could not be claimed. Try again.";
        }
        catch (Exception ex)
        {
            Debug.LogException(ex, this);
            feedbackText.text = "Rewards could not be claimed. Try again.";
        }
        finally
        {
            claiming = false;
            if (isActiveAndEnabled) claimButton.interactable = claim != null;
        }
    }

    private void SetPortrait(string id)
    {
        portrait.sprite = null;
        if (currentPortrait != null) Destroy(currentPortrait);
        currentPortrait = null;
        string[] ids = { "travel_blogger", "wedding_couple", "investor", "influencer" };
        int i = Array.IndexOf(ids, id);
        if (i >= 0 && portraitSheet != null)
        {
            float[] cuts = { 0f, 505f / 1983f, 1010f / 1983f, 1480f / 1983f, 1f };
            int w = portraitSheet.width, h = portraitSheet.height;
            float left = Mathf.Round(w * cuts[i]), right = Mathf.Round(w * cuts[i + 1]);
            float bottom = Mathf.Round(h * 105f / 793f), top = Mathf.Round(h * 731f / 793f);
            currentPortrait = Sprite.Create(portraitSheet, new Rect(left, bottom, right-left, top-bottom),
                new Vector2(.5f,.5f), 100f, 0, SpriteMeshType.FullRect);
            portrait.sprite = currentPortrait;
        }
        portrait.enabled = currentPortrait != null;
    }

    private void OnDestroy()
    {
        if (currentPortrait != null) Destroy(currentPortrait);
    }

    [ContextMenu("Preview VIP result (Play Mode only)")]
    private void Preview()
    {
        if (!Application.isPlaying) return;
        Show(new VIPResultPresentation
        {
            GuestId = "travel_blogger", GuestName = "Travel Blogger", Stars = 5,
            CompletedRequests = 3, BonusCompleted = true, SatisfactionPercent = 100,
            Coins = 250, Energy = 5, Materials = 2, Gems = 1, ResortValue = 15,
            Reputation = 35, CurrentReputation = 10, NextUnlockName = "Spa",
            NextUnlockReputation = 45
        }, () => true);
    }
    [ContextMenu("Preview 3-star result (Play Mode only)")]
    private void PreviewThreeStars()
    {
        if (!Application.isPlaying) return;
        Show(new VIPResultPresentation
        {
            GuestId = "wedding_couple", GuestName = "Wedding Couple", Stars = 3,
            CompletedRequests = 3, BonusCompleted = false, SatisfactionPercent = 65,
            Coins = 120, Energy = 2, ResortValue = 5, Reputation = 15,
            CurrentReputation = 45
        }, () => true);
    }

}
