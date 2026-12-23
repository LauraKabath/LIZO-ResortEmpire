
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Displays upgrade information and allows upgrading an owned building.
// The actual upgrade logic is handled by GameController.
[DisallowMultipleComponent]
public sealed class BuildingUpgradePanelUI : MonoBehaviour
{
    
    [Serializable]
    private class BuildingVisual
    {
        public BuildingType type;
        public BuildingLevelVisuals levelVisuals;
    }


    [Header("Scene references")]
    [SerializeField] private GameController gameController;

    [Header("Panel")]
    [SerializeField] private GameObject panelRoot;

    [Header("Header")]
    [SerializeField] private TMP_Text buildingNameText;
    [SerializeField] private TMP_Text currentLevelText;

    [Header("Building information")]
    [SerializeField] private Image buildingImage;
    [SerializeField] private TMP_Text nextLevelText;
    [SerializeField] private TMP_Text capacityText;
    [SerializeField] private TMP_Text workerSlotsText;
    [SerializeField] private TMP_Text qualityText;
    [SerializeField] private TMP_Text costText;
    [SerializeField] private TMP_Text missingResourcesText;
    [SerializeField] private TMP_Text resortValueGainText;

    [Header("Buttons")]
    [SerializeField] private Button upgradeButton;
    [SerializeField] private Button closeButton;

    [Header("Building visuals")]
    [SerializeField] private BuildingVisual[] buildingVisuals;

    private BuildingType selectedBuilding;
    private bool hasSelection;

    private void Awake()
    {
        if (panelRoot != null)
            panelRoot.SetActive(false);

        if (upgradeButton != null)
            upgradeButton.onClick.AddListener(Upgrade);

        if (closeButton != null)
            closeButton.onClick.AddListener(Close);
    }

    private void OnEnable()
    {
        if (gameController != null)
            gameController.PhaseChanged += HandlePhaseChanged;
    }

    private void OnDisable()
    {
        if (gameController != null)
            gameController.PhaseChanged -= HandlePhaseChanged;
    }

    private void OnDestroy()
    {
        if (upgradeButton != null)
            upgradeButton.onClick.RemoveListener(Upgrade);

        if (closeButton != null)
            closeButton.onClick.RemoveListener(Close);
    }

    private void HandlePhaseChanged(ResortPhase phase)
    {
        if (gameController == null ||
            !gameController.IsInitialized)
            return;

        if (!gameController.CanUpgradeBuildings)
        {
            Close();
            return;
        }

        if (hasSelection)
            Refresh();
    }

    // Called when the player selects UPGRADE in Building Popup.
    public void Open(BuildingType type)
    {
        if (gameController == null ||
            !gameController.IsInitialized ||
            !gameController.CanUpgradeBuildings)
            return;

        BuildingData building =
            gameController.Data.GetBuilding(type);

        if (building == null || !building.owned)
            return;

        selectedBuilding = type;
        hasSelection = true;

        Refresh();

        if (panelRoot != null)
            panelRoot.SetActive(true);
    }

    public void Close()
    {
        hasSelection = false;

        if (panelRoot != null)
            panelRoot.SetActive(false);
    }

    private void Refresh()
    {
        if (!hasSelection ||
            gameController == null ||
            !gameController.IsInitialized)
            return;

        BuildingData building =
            gameController.Data.GetBuilding(selectedBuilding);

        if (building == null || !building.owned)
        {
            Close();
            return;
        }

        BuildingDefinition definition =
            gameController.GetBuildingDefinition(selectedBuilding);

        if (definition == null)
        {
            Close();
            return;
        }

        int currentLevel = building.level;
        int currentCapacity =
            definition.GetCapacity(currentLevel);

        bool isMaxLevel = currentLevel >= definition.MaxLevel;

        // Header
        if (buildingNameText != null)
            buildingNameText.text = definition.DisplayName;

        if (currentLevelText != null)
            currentLevelText.text = $"(Level {currentLevel})";

        // Display the current building sprite.
        RefreshBuildingImage(isMaxLevel ? currentLevel : currentLevel + 1);

        if (isMaxLevel)
        {
            if (nextLevelText != null)
                nextLevelText.text = "MAX LEVEL";

            if (capacityText != null)
                capacityText.text =
                    $"Capacity: {currentCapacity}";

            ShowOptionalText(workerSlotsText, FormatWorkerSlots(definition, currentLevel, currentLevel));
            ShowOptionalText(qualityText, FormatQuality(definition, currentLevel, currentLevel));

            if (costText != null)
                costText.text = "Fully upgraded";

            ShowOptionalText(missingResourcesText, "");

            if (upgradeButton != null)
                upgradeButton.interactable = false;
            
            if (resortValueGainText != null)
                resortValueGainText.gameObject.SetActive(false);

            return;
        }

        int nextLevel = currentLevel + 1;
        int nextCapacity = definition.GetCapacity(nextLevel);
        int upgradeCost = definition.GetCostCoins(nextLevel);
        int materialsCost = definition.GetCostMaterials(nextLevel);
        int resortValueGain =
            gameController.GetResortValueGainForInvestment(upgradeCost);

        if (resortValueGainText != null)
        {
            resortValueGainText.text =
                $"+{resortValueGain:N0} Resort Value";

            resortValueGainText.gameObject.SetActive(true);
        }


        // Upgrade details
        if (nextLevelText != null)
            nextLevelText.text =
                $"Upgrade to Level {nextLevel}";

        if (capacityText != null)
            capacityText.text = FormatCapacity(currentCapacity, nextCapacity);

        ShowOptionalText(workerSlotsText, FormatWorkerSlots(definition, currentLevel, nextLevel));
        ShowOptionalText(qualityText, FormatQuality(definition, currentLevel, nextLevel));

        if (costText != null)
            costText.text = FormatPrice(upgradeCost, materialsCost);

        ShowOptionalText(missingResourcesText, FormatMissing(
            upgradeCost - gameController.Data.coins,
            gameController.GetMissingMaterials(materialsCost)));

        // The same check GameController.TryUpgradeBuilding() makes: phase, Coins and Materials.
        if (upgradeButton != null)
        {
            upgradeButton.interactable =
                gameController.GetBuildingUpgradeBlockReason(selectedBuilding) == null;
        }
    }

    // --- Texts shared with the Upgrade Suggestion panel ---

    // Hides the row when there is nothing to show, so the layout closes the gap.
    public static void ShowOptionalText(TMP_Text label, string value)
    {
        if (label == null) return;
        bool visible = !string.IsNullOrEmpty(value);
        if (visible) label.text = value;
        label.gameObject.SetActive(visible);
    }

    // Lv4 adds no seats, so it shows one number instead of "7 to 7".
    public static string FormatCapacity(int current, int next)
    {
        if (current == next)
            return $"Capacity: {current}";
        else
            return $"Capacity: {current} \u2192 {next}";
    }

    // Empty while neither level has a second Worker slot (Lv1 to Lv3).
    public static string FormatWorkerSlots(BuildingDefinition definition, int fromLevel, int toLevel)
    {
        int from = definition.GetWorkerSlots(fromLevel);
        int to = definition.GetWorkerSlots(toLevel);
        if (from <= 1 && to <= 1)
            return "";
        else if (from == to)
            return $"Worker slots: {to}";
        else
            return $"Worker slots: {from} \u2192 {to}";
    }

    public static string FormatPrice(int coins, int materials)
    {
        if (materials > 0)
            return $"{coins:N0} Coins + {materials:N0} Materials";
        else
            return $"{coins:N0} Coins";
    }

    // Empty when nothing is missing.
    public static string FormatMissing(int coins, int materials)
    {
        if (coins > 0 && materials > 0)
            return $"Missing: {coins:N0} Coins, {materials:N0} Materials";
        else if (coins > 0)
            return $"Missing: {coins:N0} Coins";
        else if (materials > 0)
            return $"Missing: {materials:N0} Materials";
        else
            return "";
    }

    // Empty while neither level has a quality bonus (Lv1 to Lv3).
    public static string FormatQuality(BuildingDefinition definition, int fromLevel, int toLevel)
    {
        float from = definition.GetQualityBonus(fromLevel);
        float to = definition.GetQualityBonus(toLevel);
        if (from <= 0f && to <= 0f)
            return "";
        else if (fromLevel == toLevel)
            return $"Quality: +{to:0.#}%";
        else
            return $"Quality: +{from:0.#}% \u2192 +{to:0.#}%";
    }

    
    private void RefreshBuildingImage(int previewLevel)
    {
        if (buildingImage == null)
            return;

        if (buildingVisuals == null)
            return;

        foreach (BuildingVisual visual in buildingVisuals)
        {
            if (visual == null ||
                visual.type != selectedBuilding ||
                visual.levelVisuals == null)
                continue;

            Sprite sprite =
                visual.levelVisuals.GetSpriteForLevel(previewLevel);

            buildingImage.sprite = sprite;
            buildingImage.enabled = sprite != null;
            buildingImage.preserveAspect = true;

            if (sprite == null)
            {
                Debug.LogWarning(
                    $"Missing preview sprite for {selectedBuilding} " +
                    $"Level {previewLevel}.",
                    this);
            }

            return;
        }

        buildingImage.sprite = null;
        buildingImage.enabled = false;

        Debug.LogWarning(
            $"Missing BuildingLevelVisuals reference for {selectedBuilding}.",
            this);
    }


    public void Upgrade()
    {
        if (!hasSelection ||
            gameController == null ||
            !gameController.IsInitialized)
            return;

        if (gameController.TryUpgradeBuilding(
                selectedBuilding, out string error))
        {
            Debug.Log(
                $"[SCRUM-196] {selectedBuilding} upgraded.",
                this);

            // Refresh level, capacity, cost and image.
            Refresh();
        }
        else
        {
            Debug.LogWarning(
                $"[SCRUM-196] Upgrade failed: {error}",
                this);

            Refresh();
        }
    }
}
