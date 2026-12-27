using System;
using System.Collections;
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

    // The Reputation line fills up first; the unlock screen opens when it is done.
    private Coroutine announcement;

    // Also true during the Reputation animation, so other windows wait for the whole sequence.
    public bool IsOpen => announcement != null || IsScreenVisible;
    private bool IsScreenVisible => panelRoot != null && panelRoot.activeInHierarchy;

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
        if (gameController == null) return;
        gameController.PhaseChanged += HandlePhaseChanged;
        gameController.BuildingsUnlocked += HandleBuildingsUnlocked;
    }

    private void Start()
    {
        // Handles initialization order.
        if (gameController != null && gameController.IsInitialized)
            HandlePhaseChanged(gameController.Phase);
    }

    private void OnDisable()
    {
        if (gameController == null) return;
        gameController.PhaseChanged -= HandlePhaseChanged;
        gameController.BuildingsUnlocked -= HandleBuildingsUnlocked;
        StopAnnouncement();
    }

    private void OnDestroy()
    {
        if (viewBuildingButton != null)
            viewBuildingButton.onClick.RemoveListener(ViewBuilding);

        if (closeButton != null)
            closeButton.onClick.RemoveListener(Close);
    }

    // A VIP reward can unlock a building without a phase change.
    private void HandleBuildingsUnlocked()
    {
        if (gameController.Phase == ResortPhase.AWAITING_WAVE)
            Announce();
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
            StopAnnouncement();
            panelRoot.SetActive(false);
            unlockedBuilding = null;
            return;
        }

        Announce();
    }

    // Plays the Reputation line up to the new unlock, then opens the unlock screen.
    private void Announce()
    {
        // The phase can be announced twice on load.
        if (IsOpen || FindUnannounced() == null) return;
        announcement = StartCoroutine(AnnounceAfterReputation());
    }

    private IEnumerator AnnounceAfterReputation()
    {
        // The first frame lets the other windows react to the new phase. A VIP reward is claimed
        // inside the VIP window, so the player closes that one first.
        var vipPanel = FindFirstObjectByType<VIPPanelUI>();
        do yield return null;
        while (vipPanel != null && vipPanel.IsOpen);

        BuildingData building = FindUnannounced();
        var reputation = FindFirstObjectByType<ReputationButtonUI>();
        bool finished = false;
        if (building != null && reputation != null && gameController.Milestones != null &&
            gameController.Milestones.TryGetRequiredReputation(building.type, out int unlockedAt) &&
            gameController.Data.reputation >= unlockedAt &&
            reputation.TryPlayUnlock(unlockedAt, () => finished = true))
        {
            while (!finished) yield return null;
        }

        announcement = null;
        if (!TryShowNext()) Closed?.Invoke(); // Nothing left to show: let the waiting windows continue.
    }

    private void StopAnnouncement()
    {
        if (announcement != null) StopCoroutine(announcement);
        announcement = null;
    }

    private BuildingData FindUnannounced() =>
        gameController.Data.buildings.Find(data => data.availableToPurchase && !data.owned && !data.unlockNoticeSeen);

    // Shows a building that Reputation unlocked and the player was not told about yet. The answer
    // is kept in the save file, so it is not shown again after loading.
    private bool TryShowNext()
    {
        if (panelRoot == null)
            return false;

        BuildingData data = FindUnannounced();
        if (data == null)
            return false;

        BuildingDefinition definition = gameController.GetBuildingDefinition(data.type);
        unlockedBuilding = data.type;
        UpdateNotification(definition, data.type);
        panelRoot.SetActive(true);
        Debug.Log($"[SCRUM-231] {definition.DisplayName} unlocked at " +
                  $"{gameController.Data.reputation} Reputation.", this);
        return true;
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
            Sprite sprite = null;

            if (gameController.Milestones != null)
            {
                var milestone = gameController.Milestones
                    .GetSorted()
                    .Find(item => item.unlocksBuilding &&
                                  item.building == building);

                if (milestone != null)
                    sprite = milestone.icon;
            }

            // Fallback for existing building sprite references.
            if (sprite == null)
            {
                sprite = building switch
                {
                    BuildingType.Pool => poolLevel1Sprite,
                    BuildingType.Bungalows => bungalowsLevel1Sprite,
                    _ => null
                };
            }

            buildingImage.sprite = sprite;
            buildingImage.enabled = sprite != null;

            if (sprite == null)
                Debug.LogWarning(
                    $"Missing unlock sprite for {building}.", this);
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
        MarkSeen();
        Finish();
    }
    
    public void Close()
    {
        if (panelRoot == null || !panelRoot.activeSelf)
            return;

        MarkSeen();

        // One big reward can unlock two buildings; the second one is announced right after.
        if (gameController == null || !TryShowNext())
            Finish();
    }

    private void MarkSeen()
    {
        // View Building and Later both answer the notification; remember it in the save.
        if (gameController != null && unlockedBuilding.HasValue)
            gameController.MarkUnlockNoticeSeen(unlockedBuilding.Value);
    }

    private void Finish()
    {
        panelRoot.SetActive(false);

        // Notify other panels that the unlock decision is finished.
        Closed?.Invoke();
    }

}
