using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Displays the evaluation of a completed wave.
[DisallowMultipleComponent]
public sealed class WaveCompletePanelUI : MonoBehaviour
{
    [Header("Scene references")]
    [SerializeField] private GameController gameController;
    [SerializeField] private GameObject panelRoot;

    [Header("Evaluation UI")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private Image starsImage;
    [Tooltip("Index 0 = 1 star, index 4 = 5 stars.")]
    [SerializeField] private Sprite[] ratingSprites = new Sprite[5];
    [SerializeField] private TMP_Text needsServedText;
    [SerializeField] private TMP_Text satisfactionText;
    [SerializeField] private TMP_Text successText;
    [SerializeField] private TMP_Text improvementText;
    
    [Header("Reward preview")]
    [SerializeField] private TMP_Text coinsRewardText;
    [SerializeField] private TMP_Text energyRewardText;
    [SerializeField] private TMP_Text resortValueRewardText;
    [Tooltip("Shown only when the wave gives Materials (4 stars or better). Found by name if left empty.")]
    [SerializeField] private TMP_Text materialsRewardText;
    [SerializeField] private GameObject materialsRewardIcon;
    [Tooltip("Found by name if left empty.")]
    [SerializeField] private TMP_Text reputationRewardText;

    private void Awake()
    {
        FindRewardRows();

        if (panelRoot != null)
            panelRoot.SetActive(false);
    }

    // The Materials and Reputation rows live in the WaveCompletePanel prefab, so they can be found
    // by name when the fields are not assigned in the scene.
    private void FindRewardRows()
    {
        if (panelRoot == null)
            return;

        if (materialsRewardText == null)
        {
            Transform text = FindChild(panelRoot.transform, "MaterialsRewardText");
            if (text != null)
                materialsRewardText = text.GetComponent<TMP_Text>();
        }

        if (materialsRewardIcon == null)
        {
            Transform icon = FindChild(panelRoot.transform, "MaterialsIcon");
            if (icon != null)
                materialsRewardIcon = icon.gameObject;
        }

        if (reputationRewardText == null)
        {
            Transform text = FindChild(panelRoot.transform, "ReputationRewardText");
            if (text != null)
                reputationRewardText = text.GetComponent<TMP_Text>();
        }
    }

    private static Transform FindChild(Transform parent, string childName)
    {
        foreach (Transform child in parent)
        {
            if (child.name == childName)
                return child;

            Transform found = FindChild(child, childName);
            if (found != null)
                return found;
        }
        return null;
    }

    private void OnEnable()
    {
        if (gameController != null)
        {
            gameController.PhaseChanged += HandlePhaseChanged;
            gameController.FinalVIPRewardsPending +=
                HideForFinalVIPRewards;
        }
    }

    private void Start()
    {
        // Handles script execution order and scenes loaded into an existing game phase.
        if (gameController != null && gameController.IsInitialized)
            HandlePhaseChanged(gameController.Phase);
    }

    private void OnDisable()
    {
        if (gameController != null)
        {
            gameController.PhaseChanged -= HandlePhaseChanged;
            gameController.FinalVIPRewardsPending -=
                HideForFinalVIPRewards;
        }
    }

    private void HandlePhaseChanged(ResortPhase phase)
    {
        if (panelRoot == null)
            return;

        if (phase != ResortPhase.WAVE_COMPLETE || (gameController != null && gameController.FinalWaveRewardsAreClaimed))
        {
            panelRoot.SetActive(false);
            return;
        }

        if (gameController == null || gameController.LastWaveEvaluation == null ||
            gameController.ActiveWave == null)
        {
            Debug.LogWarning("Cannot show wave results: evaluation or completed wave data is missing.", this);
            panelRoot.SetActive(false);
            return;
        }

        WaveEvaluationResult result = gameController.LastWaveEvaluation;
        WaveData wave = gameController.ActiveWave;
        WaveRewardResult reward = gameController.LastWaveReward;

        if (titleText != null)
            titleText.text = $"WAVE {result.WaveNumber} COMPLETE!";

        if (starsImage != null)
        {
            int index = result.Stars - 1;
            if (ratingSprites != null && index >= 0 && index < ratingSprites.Length &&
                ratingSprites[index] != null)
            {
                starsImage.sprite = ratingSprites[index];
                starsImage.enabled = true;
            }
            else
            {
                starsImage.enabled = false;
                Debug.LogWarning($"Missing star sprite for rating {result.Stars}.", this);
            }
        }

        int servedNeeds = 0;
        int totalNeeds = 0;
        if (wave.needs != null)
        {
            foreach (WaveNeedData need in wave.needs)
            {
                if (need == null) continue;
                servedNeeds += need.filled;
                totalNeeds += need.demandTotal;
            }
        }

        // WaveData tracks serviced need units, not unique guests.
        if (needsServedText != null)
            needsServedText.text = $"Needs Served: {servedNeeds}/{totalNeeds}";
        if (satisfactionText != null)
            satisfactionText.text = $"Avg. Satisfaction: {result.SatisfactionPercent:F0}%";
        if (successText != null)
            successText.text = result.Success;
        
        if (improvementText != null)
        {
            string improvement = result.AreaToImprove;

            UpgradeSuggestion suggestion =
                gameController.LastUpgradeSuggestion;

            // Add a concrete recommendation only when it belongs to the completed wave.
            if (suggestion != null &&
                suggestion.WaveNumber == result.WaveNumber)
            {
                BuildingDefinition definition =
                    gameController.GetBuildingDefinition(
                        suggestion.Building);

                if (definition != null)
                {
                    improvement +=
                        $"\nSuggested next step: Upgrade " +
                        $"{definition.DisplayName} to increase capacity.";
                }
            }

            improvementText.text = improvement;
        }
        
        if (coinsRewardText != null)
            coinsRewardText.text = reward != null ? $"+{reward.Coins} Coins" : "Coins: unavailable";
        if (energyRewardText != null)
            energyRewardText.text = reward != null ? $"+{reward.Energy} Energy" : "Energy: unavailable";
        if (resortValueRewardText != null)
            resortValueRewardText.text = reward != null ? $"+{reward.ResortValue} Resort Value" : "Resort Value: unavailable";

        if (reputationRewardText != null)
            reputationRewardText.text = reward != null ? $"+{reward.Reputation} Reputation" : "Reputation: unavailable";

        // Below 4 stars there are no Materials, so the row stays hidden.
        bool showMaterials = reward != null && reward.Materials > 0;
        if (materialsRewardText != null)
        {
            materialsRewardText.gameObject.SetActive(showMaterials);
            if (showMaterials)
                materialsRewardText.text = $"+{reward.Materials} Materials";
        }
        if (materialsRewardIcon != null)
            materialsRewardIcon.SetActive(showMaterials);

        panelRoot.SetActive(true);
    }
    
    private void HideForFinalVIPRewards(string guestId)
    {
        if (panelRoot != null)
            panelRoot.SetActive(false);
    }
}
