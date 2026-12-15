using UnityEngine;
using UnityEngine.UI;
using TMPro;

public sealed class WorkerHirePanelUI : MonoBehaviour
{
    [SerializeField] private GameController game;
    [SerializeField] private Button hireButton;
    [SerializeField] private TMP_Text priceText;
    [SerializeField] private TMP_Text limitText;
    [SerializeField] private TMP_Text blockReasonText;

    private bool subscribed; // NEW

    // NEW: Subscribe here instead of Start(), so it also works when the panel starts disabled.
    // GameController runs at order -100, so game.Workers exists by the time this panel is first enabled.
    private void OnEnable()
    {
        if (game == null || !game.IsInitialized) return;
        Subscribe();
        Refresh();
    }

    private void Start()
    {
        // Covers the case when the panel is enabled from the start and GameController
        // was not initialized yet in OnEnable.
        if (game == null || !game.IsInitialized) return;
        Subscribe();
        Refresh();
    }

    private void OnDisable() => Unsubscribe(); // NEW

    private void OnDestroy() => Unsubscribe();

    // NEW
    private void Subscribe()
    {
        if (subscribed) return;
        hireButton.onClick.AddListener(OnHireClicked);
        game.Workers.Changed += Refresh;
        game.PhaseChanged += OnPhaseChanged;
        game.BuildingUpgraded += OnBuildingUpgraded;
        subscribed = true;
    }

    // NEW
    private void Unsubscribe()
    {
        if (!subscribed) return;
        if (hireButton != null) hireButton.onClick.RemoveListener(OnHireClicked);
        if (game != null)
        {
            if (game.Workers != null) game.Workers.Changed -= Refresh;
            game.PhaseChanged -= OnPhaseChanged;
            game.BuildingUpgraded -= OnBuildingUpgraded;
        }
        subscribed = false;
    }

    // NEW: called by the button that opens the panel.
    public void Open()
    {
        gameObject.SetActive(true);
        if (game != null && game.IsInitialized) Refresh();
    }

    // NEW: called by the X button and when a wave starts.
    public void Close() => gameObject.SetActive(false);

    private void OnPhaseChanged(ResortPhase _)
    {
        // NEW: close the panel when hiring is no longer allowed (wave started).
        if (!game.CanUpgradeBuildings)
        {
            Close();
            return;
        }
        Refresh();
    }

    private void OnBuildingUpgraded(BuildingType _) => Refresh();

    // First owned building with an empty slot, otherwise any owned building (for the status text).
    private bool TryFindTarget(out BuildingType target)
    {
        target = default;
        bool found = false;
        foreach (BuildingData b in game.Data.buildings)
        {
            if (!b.owned) continue;
            if (!found) { target = b.type; found = true; }
            if (b.assignedWorkerId == -1 && game.Workers.GetFreeSlots(b.type) > 0)
            {
                target = b.type;
                return true;
            }
        }
        return found;
    }

    private void OnHireClicked()
    {
        if (TryFindTarget(out BuildingType target) &&
            !game.TryHireWorker(target, out string error))
            blockReasonText.text = error;
        else
            Refresh();
    }

    private void Refresh()
    {
        int count = game.Workers.Workers.Count;
        int cap = game.Workers.WorkerCap;

        priceText.text = $"{game.WorkerHireCost} Coins";
        limitText.text = $"Workers: {count} / {cap}";

        if (!TryFindTarget(out BuildingType target))
        {
            hireButton.interactable = false;
            blockReasonText.text = "No building to hire into.";
            return;
        }

        string reason = game.GetWorkerHireBlockReason(target);
        hireButton.interactable = reason == null;
        blockReasonText.text = reason ?? string.Empty;
    }
}