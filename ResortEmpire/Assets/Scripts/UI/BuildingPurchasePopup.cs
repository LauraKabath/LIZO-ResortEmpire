using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class BuildingPurchasePopup : MonoBehaviour
{
    [Header("Texty")]
    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text needText;
    [SerializeField] private TMP_Text guestSlotsText;
    [SerializeField] private TMP_Text workerSlotsText;
    [SerializeField] private TMP_Text requirementText;
    [SerializeField] private TMP_Text priceText;
    [SerializeField] private TMP_Text balanceText;
    [SerializeField] private TMP_Text feedback;
    [SerializeField] private TMP_Text resortValueGainText;
    [SerializeField] private GameObject priceRow;

    [Header("Tlačidlá")]
    [SerializeField] private Button purchaseButton;
    [SerializeField] private TMP_Text purchaseButtonLabel;
    [SerializeField] private Button closeButton;

    [Header("Farby")]
    [SerializeField] private Color detailTextColor = Color.black;
    [SerializeField] private Color normalPriceColor = new Color(0.25f, 0.17f, 0.08f);
    [SerializeField] private Color notAffordableColor = new Color(0.75f, 0.15f, 0.15f);

    private GameController gameController;

    public event Action<BuildingType> Purchased;
    public event Action Closed;
    public bool IsOpen => gameObject.activeInHierarchy;

    public RectTransform PopupRect => (RectTransform)transform;
    public BuildingDefinition Definition { get; private set; }
    public int Level => ResortSession.PurchaseLevel;
    public int PriceCoins => Definition.GetCostCoins(Level);
    public int AvailableCoins => gameController.Data.coins;
    public bool CanAfford => AvailableCoins >= PriceCoins;

    private void OnEnable()
    {
        if (purchaseButton != null) purchaseButton.onClick.AddListener(Purchase);
        if (closeButton != null) closeButton.onClick.AddListener(Hide);
    }

    private void OnDisable()
    {
        if (purchaseButton != null) purchaseButton.onClick.RemoveListener(Purchase);
        if (closeButton != null) closeButton.onClick.RemoveListener(Hide);
    }

        public void Show(BuildingDefinition definition, GameController controller)
    {
        // Only buildings that can be bought open the popup.
        BuildingPurchaseState state = controller.GetBuildingPurchaseState(definition.Type);
        if (state != BuildingPurchaseState.Available && state != BuildingPurchaseState.NotAffordable)
        {
            Hide();
            return;
        }

        Definition = definition;
        gameController = controller;
        gameObject.SetActive(true);
        Refresh(gameController.GetBuildingPurchaseBlockReason(definition.Type));
    }

    public void Purchase()
    {
        if (gameController == null || Definition == null) return;

        if (gameController.TryPurchaseBuilding(Definition.Type, out string error))
        {
            Purchased?.Invoke(Definition.Type);
            Hide();
        }
        else Refresh(error);
    }

    public void Hide()
    {
        if (!gameObject.activeSelf)
            return;

        gameObject.SetActive(false);
        // Notify other UI controllers that the purchase popup has finished, whether through BUY or CLOSE.
        Closed?.Invoke();
    }

    private void Refresh(string blockReason)
    {
        bool spa = Definition.IsSpa;
        string need = Definition.ServicedNeed == NeedType.OceanView
            ? "Ocean View" : Definition.ServicedNeed.ToString();

        SetDetail(title, Definition.DisplayName);
        SetDetail(needText, spa ? "Prepares your resort\nfor VIP requests" : $"Serves: {need}");
        SetDetail(guestSlotsText, spa ? string.Empty : $"{Definition.GetCapacity(Level)} guest slots");
        SetDetail(workerSlotsText, spa ? string.Empty : "Includes: 1 Worker");
        SetDetail(balanceText, $"You have: {AvailableCoins:N0}");
        SetDetail(feedback, blockReason ?? string.Empty);

        if (resortValueGainText != null)
        {
            int valueGain = gameController.GetResortValueGainForInvestment(PriceCoins);
            resortValueGainText.text = $"+{valueGain:N0} Resort Value";
        }

        if (priceText != null)
        {
            priceText.text = $"{PriceCoins:N0}";
            priceText.color = CanAfford ? normalPriceColor : notAffordableColor;
        }

        if (purchaseButton != null) purchaseButton.interactable = blockReason == null;
        if (purchaseButtonLabel != null) purchaseButtonLabel.text = blockReason == null ? "Buy" : "Can't buy";

        ShowState(gameController.GetBuildingPurchaseState(Definition.Type));
    }

    // SCRUM-170: unlock conditions
    private void ShowState(BuildingPurchaseState state)
    {
        bool locked = state == BuildingPurchaseState.Locked;

        if (priceRow != null) priceRow.SetActive(!locked);
        if (purchaseButton != null) purchaseButton.gameObject.SetActive(!locked);
        SetDetail(requirementText, string.Empty);
        if (!locked || gameController.Milestones == null) return;

        SetDetail(feedback, string.Empty);
        foreach (var milestone in gameController.Milestones.GetSorted())
        {
            if (milestone.unlocksBuilding && milestone.building == Definition.Type)
                SetDetail(requirementText,
                    $"Requires {milestone.requiredReputation:N0} Reputation (you have {gameController.Data.reputation:N0})");
        }
    }

    private void SetDetail(TMP_Text text, string value)
    {
        if (text == null) return;
        text.text = value;
        text.color = detailTextColor;
    }
}