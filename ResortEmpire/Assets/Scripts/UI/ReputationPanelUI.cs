using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// The Reputation line: a horizontal line of milestones the player drags left and right.
// The milestones come from Resources/ReputationMilestones, so adding one needs no change here.
[DisallowMultipleComponent]
public sealed class ReputationPanelUI : MonoBehaviour, IPointerClickHandler
{
    [Header("Window")]
    [SerializeField] private GameObject root;
    [SerializeField] private Button closeButton;
    [SerializeField] private TMP_Text nextUnlockText;

    [Header("Line")]
    [SerializeField] private ScrollRect scrollRect;
    [SerializeField] private RectTransform line;
    [SerializeField] private RectTransform lineFill;
    [Tooltip("Star that shows the current Reputation.")]
    [SerializeField] private RectTransform marker;
    [SerializeField] private TMP_Text markerValue;
    [SerializeField] private ReputationMilestoneView milestonePrefab;

    [Header("Spacing")]
    [Tooltip("Distance between two milestones, whatever their Reputation is.")]
    [SerializeField, Min(200f)] private float milestoneSpacing = 410f;
    [SerializeField, Min(0f)] private float startPadding = 120f;
    [SerializeField, Min(0f)] private float endPadding = 240f;

    [Header("Unlock animation (seconds)")]
    [SerializeField, Min(0f)] private float delayBeforeFill = 0.5f;
    [SerializeField, Min(0.1f)] private float fillDuration = 1.6f;
    [Tooltip("How long the unlocked milestone is shown before the building's unlock screen opens.")]
    [SerializeField, Min(0f)] private float delayAfterFill = 1.1f;

    private readonly List<ReputationMilestoneView> views = new List<ReputationMilestoneView>();
    private List<ReputationMilestones.Milestone> milestones = new List<ReputationMilestones.Milestone>();
    private GameController game;

    // The unlock animation; null while the line is only browsed.
    private Coroutine unlockAnimation;
    private Action unlockFinished;
    private int animationStart;
    private float shownReputation;

    public bool IsOpen => root != null && root.activeSelf;

    private void Awake()
    {
        if (closeButton != null) closeButton.onClick.AddListener(HandleCloseClicked);
    }

    private void OnDestroy()
    {
        if (closeButton != null) closeButton.onClick.RemoveListener(HandleCloseClicked);
        Unsubscribe();
    }

    public void Open(GameController gameController)
    {
        StopUnlockAnimation();
        Show(gameController);
        Refresh();
        ScrollToMarker();
    }

    // Fills the line from the Reputation before the last reward to the current one, then closes and
    // calls `finished`. A tap or CLOSE skips the rest of the animation, never the call.
    public void PlayUnlock(GameController gameController, int unlockedAt, Action finished)
    {
        StopUnlockAnimation();
        Show(gameController);
        unlockFinished = finished;
        List<ReputationMilestones.Milestone> sorted = game.Milestones.GetSorted();
        animationStart = ReputationMilestones.GetUnlockStart(sorted, game.ReputationBeforeLastGain, unlockedAt);
        unlockAnimation = StartCoroutine(AnimateUnlock());
    }

    private void Show(GameController gameController)
    {
        Unsubscribe();
        game = gameController;
        game.PhaseChanged += HandlePhaseChanged;
        game.ReputationChanged += HandleReputationChanged;

        root.SetActive(true);
    }

    private IEnumerator AnimateUnlock()
    {
        int target = game.Data.reputation;
        shownReputation = animationStart;
        scrollRect.enabled = false; // The line follows the star instead of the finger.
        Refresh();
        // After loading a save the size of the last reward is not known.
        nextUnlockText.text = animationStart == game.ReputationBeforeLastGain
            ? $"+{target - animationStart:N0} Reputation"
            : "Your Reputation has grown!";
        ScrollToMarker();
        yield return new WaitForSecondsRealtime(delayBeforeFill);

        for (float time = 0f; time < fillDuration; time += Time.unscaledDeltaTime)
        {
            float progress = Mathf.SmoothStep(0f, 1f, time / fillDuration);
            ShowReputation(Mathf.Lerp(animationStart, target, progress));
            yield return null;
        }

        ShowReputation(target);
        yield return new WaitForSecondsRealtime(delayAfterFill);
        FinishUnlockAnimation();
    }

    private void ShowReputation(float reputation)
    {
        float previous = shownReputation;
        shownReputation = reputation;
        MoveMarker();
        ScrollToMarker();
        if (Mathf.FloorToInt(previous) == Mathf.FloorToInt(reputation)) return;

        for (int index = 0; index < milestones.Count; index++)
        {
            ShowMilestone(views[index], milestones[index]); // Counts down "x more needed".
            int required = milestones[index].requiredReputation;
            if (previous >= required || reputation < required) continue;
            views[index].PlayUnlocked();
            nextUnlockText.text = $"{milestones[index].title} unlocked!";
        }
    }

    private void FinishUnlockAnimation()
    {
        Action finished = unlockFinished;
        Close();
        finished?.Invoke();
    }

    private void StopUnlockAnimation()
    {
        if (unlockAnimation != null) StopCoroutine(unlockAnimation);
        unlockAnimation = null;
        unlockFinished = null;
        scrollRect.enabled = true;
    }

    // A tap anywhere on the window or the dark background.
    public void OnPointerClick(PointerEventData eventData)
    {
        if (unlockAnimation != null) FinishUnlockAnimation();
    }

    private void HandleCloseClicked()
    {
        if (unlockAnimation != null) FinishUnlockAnimation();
        else Close();
    }

    public void Close()
    {
        StopUnlockAnimation();
        Unsubscribe();
        root.SetActive(false);
    }

    private void Unsubscribe()
    {
        if (game == null) return;
        game.PhaseChanged -= HandlePhaseChanged;
        game.ReputationChanged -= HandleReputationChanged;
    }

    private void HandlePhaseChanged(ResortPhase phase)
    {
        if (!game.CanUpgradeBuildings) Close();
        else if (unlockAnimation == null) Refresh();
    }

    private void HandleReputationChanged(int reputation)
    {
        if (unlockAnimation == null) Refresh();
    }

    private void Refresh()
    {
        if (unlockFinished == null) shownReputation = game.Data.reputation;
        ReputationMilestones source = game.Milestones;
        milestones = source != null ? source.GetSorted() : new List<ReputationMilestones.Milestone>();
        bool teaser = source != null && source.ShowTeaser;
        int count = milestones.Count + (teaser ? 1 : 0);

        while (views.Count < count)
        {
            ReputationMilestoneView view = Instantiate(milestonePrefab, scrollRect.content, false);
            view.Tapped += HandleMilestoneTapped;
            views.Add(view);
        }

        for (int index = 0; index < views.Count; index++)
        {
            ReputationMilestoneView view = views[index];
            view.gameObject.SetActive(index < count);
            if (index >= count) continue;

            view.SetPosition(GetX(index + 1));
            if (index < milestones.Count) ShowMilestone(view, milestones[index]);
            else view.ShowTeaser();
        }

        // Never narrower than the window, so a short line still fills it.
        float width = Mathf.Max(scrollRect.viewport.rect.width, GetX(count) + endPadding);
        scrollRect.content.sizeDelta = new Vector2(width, scrollRect.content.sizeDelta.y);

        MoveMarker();
        nextUnlockText.text = GetNextUnlockText(teaser);
    }

    private void MoveMarker()
    {
        float x = GetX(ReputationMilestones.GetLinePosition(milestones, shownReputation));
        marker.anchoredPosition = new Vector2(x, marker.anchoredPosition.y);
        markerValue.text = $"{Mathf.FloorToInt(shownReputation):N0}";
        lineFill.sizeDelta = new Vector2(x - line.offsetMin.x, lineFill.sizeDelta.y);
    }

    private float GetX(float linePosition) => startPadding + linePosition * milestoneSpacing;

    private void ShowMilestone(ReputationMilestoneView view, ReputationMilestones.Milestone milestone)
    {
        int reputation = Mathf.FloorToInt(shownReputation);
        if (!milestone.unlocksBuilding)
        {
            view.Show(milestone, reputation >= milestone.requiredReputation
                ? BuildingPurchaseState.Owned : BuildingPurchaseState.Locked, reputation, 0, 0);
            return;
        }

        int price = game.GetBuildingDefinition(milestone.building).GetCostCoins(ResortSession.PurchaseLevel);
        BuildingPurchaseState state = game.GetBuildingPurchaseState(milestone.building);
        // The building is already unlocked, but the animation has not reached it yet.
        bool stillAhead = unlockFinished != null && animationStart < milestone.requiredReputation &&
                          reputation < milestone.requiredReputation;
        if (stillAhead && state != BuildingPurchaseState.Owned) state = BuildingPurchaseState.Locked;
        view.Show(milestone, state, reputation, price, game.Data.coins);
    }

    private string GetNextUnlockText(bool teaser)
    {
        foreach (ReputationMilestones.Milestone milestone in milestones)
        {
            int missing = milestone.requiredReputation - game.Data.reputation;
            if (missing > 0) return $"{missing:N0} more to unlock {milestone.title}";
        }
        return teaser ? "More unlocks are coming!" : "Everything is unlocked!";
    }

    // ZMENA: the buy window opens only for buildings that can be bought.
    // A locked building shows its requirement directly on the line.
    private void HandleMilestoneTapped(ReputationMilestones.Milestone milestone)
    {
        if (unlockAnimation != null)
        {
            FinishUnlockAnimation();
            return;
        }

        if (milestone == null || !milestone.unlocksBuilding) return;

        BuildingPurchaseState state = game.GetBuildingPurchaseState(milestone.building);
        if (state != BuildingPurchaseState.Available && state != BuildingPurchaseState.NotAffordable) return;

        var popup = FindFirstObjectByType<BuildingPurchasePopup>(FindObjectsInactive.Include);
        if (popup == null)
        {
            Debug.LogWarning("The building purchase popup was not found.", this);
            return;
        }

        Close();
        popup.Show(game.GetBuildingDefinition(milestone.building), game);
    }

    // Opens with the player's current Reputation in the middle.
    private void ScrollToMarker()
    {
        scrollRect.StopMovement();
        RectTransform content = scrollRect.content;
        float viewportWidth = scrollRect.viewport.rect.width;
        float hidden = Mathf.Max(0f, content.sizeDelta.x - viewportWidth);
        float offset = Mathf.Clamp(marker.anchoredPosition.x - viewportWidth * 0.5f, 0f, hidden);
        content.anchoredPosition = new Vector2(-offset, content.anchoredPosition.y);
    }
}