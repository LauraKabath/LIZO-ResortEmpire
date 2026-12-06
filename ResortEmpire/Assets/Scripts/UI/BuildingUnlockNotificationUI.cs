using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Displays a notification when a new service building becomes available.
[DisallowMultipleComponent]
public sealed class BuildingUnlockNotificationUI : MonoBehaviour
{
    [Header("Scene references")]
    [SerializeField] private GameController gameController;
    [SerializeField] private BuildingPurchasePopup buildingPurchasePopup;

    [Header("Notification UI")]
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text descriptionText;
    [SerializeField] private TMP_Text priceText;
    [SerializeField] private Image buildingImage;

    [Header("Level 1 building sprites")]
    [SerializeField] private Sprite poolLevel1Sprite;
    [SerializeField] private Sprite bungalowsLevel1Sprite;

    [Header("Buttons")]
    [SerializeField] private Button viewBuildingButton;
    [SerializeField] private Button closeButton;

    private BuildingType? unlockedBuilding;
    public event Action Closed;

    public bool IsOpen =>
        panelRoot != null && panelRoot.activeInHierarchy;

    private void Awake()
    {
        if (panelRoot != null)
            panelRoot.SetActive(false);

        if (viewBuildingButton != null)
            viewBuildingButton.onClick.AddListener(ViewBuilding);

        if (closeButton != null)
            closeButton.onClick.AddListener(Close);
    }

    private void OnEnable()
    {
        if (gameController != null)
            gameController.PhaseChanged += HandlePhaseChanged;
    }

    private void Start()
    {
        // Handles initialization order.
        if (gameController != null && gameController.IsInitialized)
            HandlePhaseChanged(gameController.Phase);
    }

    private void OnDisable()
    {
        if (gameController != null)
            gameController.PhaseChanged -= HandlePhaseChanged;
    }

    private void OnDestroy()
    {
        if (viewBuildingButton != null)
            viewBuildingButton.onClick.RemoveListener(ViewBuilding);

        if (closeButton != null)
            closeButton.onClick.RemoveListener(Close);
    }

    private void HandlePhaseChanged(ResortPhase phase)
    {
        if (panelRoot == null ||
            gameController == null ||
            !gameController.IsInitialized)
            return;

        // Display notifications after claiming rewards,
        // when the next wave is ready.
        if (phase != ResortPhase.AWAITING_WAVE)
        {
            panelRoot.SetActive(false);
            unlockedBuilding = null;
            return;
        }

        int completedWave = gameController.Data.nextWaveNumber - 1;

        BuildingType building;

        if (completedWave == 3)
            building = BuildingType.Pool;
        else if (completedWave == 6)
            building = BuildingType.Bungalows;
        else
            return;

        // Check whether the building is available, not owned, and the notification
        // was not answered yet. The answer is kept in the save file, so it is not shown
        // again after loading; an unanswered notification is shown again.
        bool available = false;

        foreach (BuildingData data in gameController.Data.buildings)
        {
            if (data.type != building)
                continue;

            available = data.availableToPurchase && !data.owned && !data.unlockNoticeSeen;
            break;
        }

        if (!available)
            return;

        // Already showing this building (e.g. the phase was announced twice on load).
        if (IsOpen && unlockedBuilding == building)
            return;

        BuildingDefinition definition =
            gameController.GetBuildingDefinition(building);

        if (definition == null)
        {
            Debug.LogWarning(
                $"Missing building definition for {building}.",
                this);
            return;
        }

        unlockedBuilding = building;

        UpdateNotification(definition, building);

        panelRoot.SetActive(true);

        Debug.Log(
            $"[SCRUM-231] {definition.DisplayName} unlocked after Wave {completedWave}.",
            this);
    }

    private void UpdateNotification(
        BuildingDefinition definition,
        BuildingType building)
    {
        if (titleText != null)
            titleText.text = $"{definition.DisplayName} Unlocked!";

        if (descriptionText != null)
            descriptionText.text = "Now available to purchase.";

        if (priceText != null)
            priceText.text = $"{definition.GetCostCoins(1):N0} Coins";

        if (buildingImage != null)
        {
            Sprite sprite = building == BuildingType.Pool
                ? poolLevel1Sprite
                : bungalowsLevel1Sprite;

            buildingImage.sprite = sprite;
            buildingImage.enabled = sprite != null;

            if (sprite == null)
                Debug.LogWarning(
                    $"Missing Level 1 sprite for {building}.",
                    this);
        }
    }

    public void ViewBuilding()
    {
        if (gameController == null ||
            buildingPurchasePopup == null ||
            !unlockedBuilding.HasValue)
        {
            Debug.LogWarning(
                "Cannot open the building purchase popup. Check references.",
                this);
            return;
        }

        BuildingDefinition definition =
            gameController.GetBuildingDefinition(unlockedBuilding.Value);

        if (definition == null)
        {
            Debug.LogWarning(
                "Building definition was not found.",
                this);
            return;
        }

        buildingPurchasePopup.Show(definition, gameController);
        Close();
    }
    
    public void Close()
    {
        if (panelRoot == null || !panelRoot.activeSelf)
            return;

        // View Building and Later both answer the notification; remember it in the save.
        if (gameController != null && unlockedBuilding.HasValue)
            gameController.MarkUnlockNoticeSeen(unlockedBuilding.Value);

        panelRoot.SetActive(false);

        // Notify other panels that the unlock decision is finished.
        Closed?.Invoke();
    }

}
