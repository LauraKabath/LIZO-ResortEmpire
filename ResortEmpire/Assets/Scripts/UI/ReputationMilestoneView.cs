using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// One milestone on the Reputation line: locked, too expensive, ready to buy, or done.
[DisallowMultipleComponent]
public sealed class ReputationMilestoneView : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private Image icon;
    [SerializeField] private GameObject questionMark;
    [SerializeField] private GameObject lockBadge;
    [SerializeField] private GameObject doneBadge;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private Image pill;
    [SerializeField] private TMP_Text pillText;
    [SerializeField] private TMP_Text statusText;

    [Header("Colors")]
    [Tooltip("Locked pictures are shown as a dark shape.")]
    [SerializeField] private Color lockedIconColor = new Color(0.27f, 0.2f, 0.13f, 0.6f);
    [SerializeField] private Color lockedPillColor = new Color(0.62f, 0.54f, 0.41f);
    [SerializeField] private Color availablePillColor = new Color(1f, 0.6f, 0.04f);
    [SerializeField] private Color notAffordablePillColor = new Color(0.8f, 0.25f, 0.2f);
    [SerializeField] private Color donePillColor = new Color(0.21f, 0.71f, 0.23f);

    private const float PopSeconds = 0.45f;
    private const float PopScale = 0.3f;

    private ReputationMilestones.Milestone milestone;

    public event Action<ReputationMilestones.Milestone> Tapped;

    private void Awake() => button.onClick.AddListener(() => Tapped?.Invoke(milestone));

    public void SetPosition(float x)
    {
        var rect = (RectTransform)transform;
        rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
    }

    // `price` and `coins` are only used for buildings.
    public void Show(ReputationMilestones.Milestone shown, BuildingPurchaseState state, int reputation, int price, int coins)
    {
        milestone = shown;
        bool locked = state == BuildingPurchaseState.Locked;

        titleText.text = shown.title;
        icon.sprite = shown.icon;
        icon.enabled = shown.icon != null;
        icon.color = locked ? lockedIconColor : Color.white;
        questionMark.SetActive(shown.icon == null);
        lockBadge.SetActive(locked);
        doneBadge.SetActive(state == BuildingPurchaseState.Owned);

        switch (state)
        {
            case BuildingPurchaseState.Locked:
                SetPill(lockedPillColor, $"{shown.requiredReputation:N0} Reputation",
                    $"{Math.Max(0, shown.requiredReputation - reputation):N0} more needed");
                break;
            case BuildingPurchaseState.NotAffordable:
                SetPill(notAffordablePillColor, $"{price:N0} Coins", $"Missing {price - coins:N0} Coins");
                break;
            case BuildingPurchaseState.Available:
                SetPill(availablePillColor, $"{price:N0} Coins", "Ready to buy");
                break;
            default:
                SetPill(donePillColor, shown.unlocksBuilding ? "Owned" : "Reached", string.Empty);
                break;
        }
    }

    // A short bounce when the milestone has just been reached.
    public void PlayUnlocked() => StartCoroutine(Pop());

    private IEnumerator Pop()
    {
        Transform ring = button.transform;
        for (float time = 0f; time < PopSeconds; time += Time.unscaledDeltaTime)
        {
            ring.localScale = Vector3.one * (1f + PopScale * Mathf.Sin(Mathf.PI * time / PopSeconds));
            yield return null;
        }
        ring.localScale = Vector3.one;
    }

    private void OnDisable() => button.transform.localScale = Vector3.one;

    // The ? after the last milestone.
    public void ShowTeaser()
    {
        milestone = null;
        titleText.text = "Coming soon";
        icon.enabled = false;
        questionMark.SetActive(true);
        lockBadge.SetActive(true);
        doneBadge.SetActive(false);
        pill.gameObject.SetActive(false);
        statusText.text = string.Empty;
    }

    private void SetPill(Color color, string text, string status)
    {
        pill.gameObject.SetActive(true);
        pill.color = color;
        pillText.text = text;
        statusText.text = status;
    }
}
