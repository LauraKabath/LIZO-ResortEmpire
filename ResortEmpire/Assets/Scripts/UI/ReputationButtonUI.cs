using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// REPUTATION button under the top bar (in the TopBar prefab). Opens the Reputation line.
// Greyed out while a wave runs, because Reputation only matters between waves.
[DisallowMultipleComponent]
public sealed class ReputationButtonUI : MonoBehaviour
{
    [Tooltip("Found automatically when empty.")]
    [SerializeField] private GameController gameController;
    [SerializeField] private Button button;
    [SerializeField] private ReputationPanelUI panelPrefab;
    [SerializeField] private TMP_Text reputationValue;

    private ReputationPanelUI panel;

    private void OnEnable()
    {
        if (gameController == null) gameController = FindFirstObjectByType<GameController>();
        if (gameController != null) gameController.PhaseChanged += HandlePhaseChanged;
        if (button != null) button.onClick.AddListener(Open);
        Refresh();
    }

    private void OnDisable()
    {
        if (gameController != null) gameController.PhaseChanged -= HandlePhaseChanged;
        if (button != null) button.onClick.RemoveListener(Open);
    }

    private void HandlePhaseChanged(ResortPhase phase) => Refresh();

    private void Refresh()
    {
        if (button != null)
            button.interactable = gameController != null && gameController.CanUpgradeBuildings;
    }

    public void Open()
    {
        if (PreparePanel()) panel.Open(gameController);
    }
    
    private void LateUpdate()
    {
        if (reputationValue == null ||
            gameController == null ||
            !gameController.IsInitialized ||
            gameController.Data == null)
            return;

        string value = gameController.Data.reputation.ToString();

        if (reputationValue.text != value)
            reputationValue.text = value;
    }

    // Opens the line, fills it up to the current Reputation and then calls `finished`.
    // False when the line cannot be shown now.
    public bool TryPlayUnlock(int unlockedAt, Action finished)
    {
        if (!PreparePanel()) return false;
        panel.PlayUnlock(gameController, unlockedAt, finished);
        return true;
    }

    private bool PreparePanel()
    {
        if (gameController == null || !gameController.CanUpgradeBuildings) return false;
        if (panel == null)
        {
            if (panelPrefab == null)
            {
                Debug.LogWarning("Assign the Reputation panel prefab on the Reputation button.", this);
                return false;
            }

            // Last in the safe area, so it is drawn over the rest of the HUD.
            SafeArea safeArea = GetComponentInParent<SafeArea>();
            Transform parent = safeArea != null ? safeArea.transform : GetComponentInParent<Canvas>().rootCanvas.transform;
            panel = Instantiate(panelPrefab, parent, false);
        }

        panel.transform.SetAsLastSibling();
        return true;
    }
}
