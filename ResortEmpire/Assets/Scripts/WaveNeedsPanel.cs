using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class WaveNeedsPanel : MonoBehaviour
{
    private const float ViewportPadding = 12f;

    [System.Serializable]
    public class Row
    {
        public NeedType need;
        public string label;
        public GameObject root;
        public TMP_Text valueText;
        [Tooltip("Line between the count and the bar: why the need struggles. Hidden while it is fine.")]
        public TMP_Text causeText;
        public Button button; // tlačidlo Manage otvorí prideľovanie Workerov
        [Tooltip("Speed Up for a building that has a Worker but is too small (Low capacity).")]
        public Button boostButton;
        public TMP_Text boostLabel;
        [Tooltip("Fill of the progress bar under the value. Its width follows served / total.")]
        public Image progressFill;
        [Tooltip("Riadok sa zobrazí až keď je budova pre túto potrebu kúpená.")]
        public bool requiresUnlock;

        // What the row shows now, so the UI is only touched when something changes.
        [System.NonSerialized] public bool visible;
        [System.NonSerialized] public int shownFilled = -1;
        [System.NonSerialized] public int shownTotal = -1;
        [System.NonSerialized] public ServiceLoadState shownState;
        [System.NonSerialized] public BottleneckCause shownCause;
        [System.NonSerialized] public BottleneckCause shownRecoveringFrom;
        [System.NonSerialized] public BoostView shownBoost = BoostView.Unknown;
    }

    // What the row's Speed Up button shows.
    public enum BoostView
    {
        Unknown,
        Hidden,
        Ready,     // can be used now
        Blocked,   // relevant, but not now (not enough Energy, wave paused)
        WatchVideo, // too little Energy: the button offers the rewarded video instead
        Active     // running on this building
    }

    [SerializeField] private GameObject panelRoot;
    [SerializeField] private Row[] rows;

    [Header("Service load colors")]
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color bottleneckColor = Color.red;
    [SerializeField] private Color recoveringColor = new Color(1f, 0.7f, 0.2f);

    [Header("Bottleneck cause labels")]
    [Tooltip("Shown on the row while the building has no Worker. Keep it short for mobile.")]
    [SerializeField] private string missingWorkerLabel = "No Worker";
    [Tooltip("Shown on the row while the building has a Worker but is still too small.")]
    [SerializeField] private string insufficientCapacityLabel = "Low capacity";
    [Tooltip("Shown on the row while its queue is shrinking after a bottleneck.")]
    [SerializeField] private string recoveringLabel = "Catching up";

    [Header("Progress bar")]
    [Tooltip("Fill colour while the need is fine. Bottleneck and recovering use the colours above.")]
    [SerializeField] private Color progressNormalColor = new Color(0.42f, 0.76f, 0.27f);

    [Header("Speed Up")]
    [Tooltip("{0} is the Energy cost.")]
    [SerializeField] private string boostReadyFormat = "BOOST {0}";
    [SerializeField] private string boostActiveLabel = "BOOSTED";
    [Tooltip("Shown instead of BOOST while the player has too little Energy. {0} is the reward amount.")]
    [SerializeField] private string watchVideoFormat = "WATCH AD +{0}";

    [Header("Worker allocation")]
    [SerializeField] private WorkerAllocationPanelUI workerAllocationPanel;

    [Header("Alert")]
    [SerializeField] private GameObject alertRoot;
    [SerializeField] private TMP_Text alertText;
    [SerializeField] private float alertSeconds = 4f;

    private GameController game;
    private RectTransform layoutRect;
    private Vector3 layoutScale;
    private ServiceLoadMonitor subscribedMonitor;
    private WorkerRoster subscribedRoster;
    private Coroutine alertRoutine;

    private void Awake()
    {
        game = FindFirstObjectByType<GameController>();
        layoutRect = transform as RectTransform;
        layoutScale = transform.localScale;

        foreach (Row row in rows)
        {
            NeedType need = row.need;
            if (row.button != null) row.button.onClick.AddListener(() => OnRowClicked(need));
            if (row.boostButton != null) row.boostButton.onClick.AddListener(() => OnBoostClicked(need));
        }

        if (alertRoot != null) alertRoot.SetActive(false);
    }

    private void OnEnable()
    {
        if (game == null) game = FindFirstObjectByType<GameController>();
        if (game != null) game.PhaseChanged += HandlePhaseChanged;
    }

    private void OnDisable()
    {
        if (game != null) game.PhaseChanged -= HandlePhaseChanged;
        Unsubscribe();
        UnsubscribeRoster();
    }

    private void Start()
    {
        HandlePhaseChanged(game != null ? game.Phase : ResortPhase.AWAITING_WAVE);
    }

    private void HandlePhaseChanged(ResortPhase phase)
    {
        Debug.Log($"Needs panel heard: {phase}");
        bool visible = phase == ResortPhase.WAVE_ACTIVE || phase == ResortPhase.WAVE_PAUSED;
        panelRoot.SetActive(visible);
        if (visible)
        {
            Refresh();
            FitInsideViewport();
        }
        else HideAlert();
    }

    private void OnRectTransformDimensionsChange() => FitInsideViewport();

    private void FitInsideViewport()
    {
        if (layoutRect == null || layoutRect.parent is not RectTransform viewport) return;

        Rect bounds = layoutRect.rect;
        if (bounds.width <= 0f || bounds.height <= 0f) return;

        // The panel's top-left pivot stays anchored so the selector above it keeps its space.
        Vector3 origin = layoutRect.localPosition;
        float availableWidth = viewport.rect.xMax - origin.x - ViewportPadding;
        float availableHeight = origin.y - viewport.rect.yMin - ViewportPadding;
        float scale = Mathf.Clamp01(Mathf.Min(
            availableWidth / (bounds.width * layoutScale.x),
            availableHeight / (bounds.height * layoutScale.y)));
        Vector3 fittedScale = new Vector3(layoutScale.x * scale, layoutScale.y * scale, layoutScale.z);
        if (layoutRect.localScale != fittedScale) layoutRect.localScale = fittedScale;
    }

    private void Update()
    {
        if (panelRoot.activeSelf) Refresh();
    }

    // Monitor vzniká s každou vlnou, preto sa naň prihlasujeme znova, keď sa zmení.
    private void EnsureSubscribed(ServiceLoadMonitor monitor)
    {
        if (monitor == subscribedMonitor) return;
        Unsubscribe();
        subscribedMonitor = monitor;
        if (subscribedMonitor != null) subscribedMonitor.StateChanged += HandleLoadChanged;
    }

    private void Unsubscribe()
    {
        if (subscribedMonitor != null) subscribedMonitor.StateChanged -= HandleLoadChanged;
        subscribedMonitor = null;
    }

    // Po zmene workerov hneď prepočítame stav, aj keď je vlna pozastavená.
    private void EnsureRosterSubscribed()
    {
        WorkerRoster roster = game != null ? game.Workers : null;
        if (roster == subscribedRoster) return;
        UnsubscribeRoster();
        subscribedRoster = roster;
        if (subscribedRoster != null) subscribedRoster.Changed += HandleWorkersChanged;
    }

    private void UnsubscribeRoster()
    {
        if (subscribedRoster != null) subscribedRoster.Changed -= HandleWorkersChanged;
        subscribedRoster = null;
    }

    private void HandleWorkersChanged()
    {
        game?.RefreshServiceLoad();
        if (panelRoot.activeSelf) Refresh();
    }

    private void HandleLoadChanged(ServiceLoad load)
    {
        if (load.State != ServiceLoadState.BOTTLENECK) return;
        ShowAlert(GetLabel(load.Need), load.Cause, HasFreeWorkerSlot(load.Building));
    }

    private bool HasFreeWorkerSlot(BuildingType building) =>
        game != null && game.Workers != null && game.Workers.GetFreeSlots(building) > 0;

    private void ShowAlert(string label, BottleneckCause cause, bool hasFreeWorkerSlot)
    {
        if (alertRoot == null || alertText == null) return;

        alertText.text = cause switch
        {
            BottleneckCause.MISSING_WORKER =>
                $"{label}: no Worker assigned. Assign a Worker to the building's slot.",
            BottleneckCause.INSUFFICIENT_CAPACITY when hasFreeWorkerSlot =>
                $"{label}: not enough Workers to keep up. Add another Worker to the building.",
            BottleneckCause.INSUFFICIENT_CAPACITY =>
                $"{label}: building capacity is too low even when fully staffed. Upgrade the building.",
            _ => $"{label}: guests are waiting too long."
        };
        alertRoot.SetActive(true);

        if (alertRoutine != null) StopCoroutine(alertRoutine);
        alertRoutine = StartCoroutine(HideAlertAfterDelay());
    }

    private IEnumerator HideAlertAfterDelay()
    {
        yield return new WaitForSeconds(alertSeconds);
        HideAlert();
    }

    private void HideAlert()
    {
        if (alertRoutine != null)
        {
            StopCoroutine(alertRoutine);
            alertRoutine = null;
        }
        if (alertRoot != null) alertRoot.SetActive(false);
    }

    private void OnRowClicked(NeedType need)
    {
        ServiceLoadMonitor monitor = game != null ? game.ServiceLoad : null;
        ServiceLoad load = monitor?.Get(need);
        if (load == null || load.State != ServiceLoadState.BOTTLENECK) return;

        if (workerAllocationPanel != null)
            workerAllocationPanel.Open(load.Building);
    }

    // Speed Up from the row: the same Energy boost as the building popup's button.
    private void OnBoostClicked(NeedType need)
    {
        ServiceLoad load = game != null && game.ServiceLoad != null ? game.ServiceLoad.Get(need) : null;
        if (load == null) return;

        bool success;
        string error;
        if (game.CanOfferBoostVideo(load.Building))
            success = game.TryOpenBoostVideo(load.Building, out error);
        else
            success = game.TryActivateEnergyBoost(load.Building, out error);
        if (!success) Debug.LogWarning(error, this);

        foreach (Row row in rows)
            if (row.need == need) row.shownBoost = BoostView.Unknown; // redraw the button now
    }

    // Speed Up is offered only where it is the fix: a building that has a Worker but is too small,
    // while it is a bottleneck or still catching up from one. Hidden once used, as on the building.
    private BoostView GetBoostView(ServiceLoad load)
    {
        if (load == null || game == null) return BoostView.Hidden;

        bool lowCapacity =
            (load.State == ServiceLoadState.BOTTLENECK && load.Cause == BottleneckCause.INSUFFICIENT_CAPACITY) ||
            (load.State == ServiceLoadState.RECOVERING && load.RecoveringFrom == BottleneckCause.INSUFFICIENT_CAPACITY);
        if (!lowCapacity) return BoostView.Hidden;

        if (game.IsEnergyBoostActive(load.Building)) return BoostView.Active;
        if (game.HasUsedEnergyBoost(load.Building)) return BoostView.Hidden;

        // Energy is checked first: the block reason builds a new string when Energy is short,
        // and this runs every frame.
        if (game.Data == null) return BoostView.Blocked;
        if (game.CanOfferBoostVideo(load.Building)) return BoostView.WatchVideo;
        if (game.Data.energy < game.EnergyBoostCost) return BoostView.Blocked;
        return game.GetEnergyBoostBlockReason(load.Building) == null ? BoostView.Ready : BoostView.Blocked;
    }

    private void ApplyBoostView(Row row, BoostView view)
    {
        if (row.boostButton == null) return;

        bool show = view == BoostView.Ready || view == BoostView.Blocked || view == BoostView.Active ||
                    view == BoostView.WatchVideo;
        if (row.boostButton.gameObject.activeSelf != show) row.boostButton.gameObject.SetActive(show);
        if (!show) return;

        row.boostButton.interactable = view == BoostView.Ready || view == BoostView.WatchVideo;
        if (row.boostLabel == null) return;

        if (view == BoostView.WatchVideo)
            row.boostLabel.text = string.Format(watchVideoFormat, game.BoostVideoReward.Amount);
        else
            row.boostLabel.text = view == BoostView.Active
                ? boostActiveLabel
                : string.Format(boostReadyFormat, game.EnergyBoostCost);
    }

    // The fill is stretched from the left edge to served / total, so its rounded ends keep their shape.
    private void ApplyProgress(Row row, WaveNeedData need, ServiceLoadState state)
    {
        if (row.progressFill == null) return;

        float progress = need.demandTotal > 0 ? Mathf.Clamp01((float)need.filled / need.demandTotal) : 0f;
        RectTransform fill = row.progressFill.rectTransform;
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = new Vector2(progress, 1f);
        fill.offsetMin = Vector2.zero;
        fill.offsetMax = Vector2.zero;
        row.progressFill.enabled = progress > 0f;

        row.progressFill.color = state switch
        {
            ServiceLoadState.BOTTLENECK => bottleneckColor,
            ServiceLoadState.RECOVERING => recoveringColor,
            _ => progressNormalColor
        };
    }

    // Used by the Sudden Rush prompt to sit beside the rushed need's row.
    public RectTransform GetVisibleRowRect(NeedType need)
    {
        foreach (Row row in rows)
        {
            if (row.need == need && row.root != null && row.root.activeInHierarchy)
                return row.root.transform as RectTransform;
        }
        return null;
    }

    // Opens the Worker panel with the building preselected (as the target when it has no Worker).
    public bool TryOpenWorkerAllocation(BuildingType building)
    {
        if (workerAllocationPanel == null)
        {
            Debug.LogWarning("Assign the Worker Allocation panel on the Wave Needs Panel.", this);
            return false;
        }

        workerAllocationPanel.Open(building);
        return true;
    }

    private string GetLabel(NeedType need)
    {
        foreach (Row row in rows)
            if (row.need == need) return row.label;
        return need.ToString();
    }

    private string GetCauseLabel(BottleneckCause cause) => cause switch
    {
        BottleneckCause.MISSING_WORKER => missingWorkerLabel,
        BottleneckCause.INSUFFICIENT_CAPACITY => insufficientCapacityLabel,
        _ => null
    };

    // The cause has its own line between the count and the bar. The line is hidden while the need
    // is fine, and the row's layout centres what is left, so other rows never move.
    private static void ApplyCause(Row row, string label, Color color)
    {
        bool show = !string.IsNullOrEmpty(label);
        if (row.causeText == null)
        {
            // Not wired in the prefab: fall back to the count line, so the cause is never lost.
            if (show) row.valueText.text += $" - {label}";
            return;
        }

        if (row.causeText.gameObject.activeSelf != show) row.causeText.gameObject.SetActive(show);
        if (!show) return;
        row.causeText.text = label;
        row.causeText.color = color;
    }

    // Potreba je odomknutá, ak je kúpená aspoň jedna budova, ktorá ju obsluhuje.
    private bool IsNeedUnlocked(NeedType need)
    {
        if (game == null || game.Data == null) return false;

        foreach (BuildingData building in game.Data.buildings)
        {
            if (!building.owned) continue;
            if (game.GetBuildingDefinition(building.type).ServicedNeed == need)
                return true;
        }
        return false;
    }

    private void Refresh()
    {
        if (game == null) return;
        WaveData wave = game.ActiveWave;
        if (wave == null) return;

        ServiceLoadMonitor monitor = game.ServiceLoad;
        EnsureSubscribed(monitor);
        EnsureRosterSubscribed();

        foreach (Row row in rows)
            row.visible = false;

        foreach (WaveNeedData need in wave.needs)
        {
            foreach (Row row in rows)
            {
                if (row.need != need.need) continue;

                // Optional needs are shown only in waves that request them from an owned building.
                if (row.requiresUnlock && (need.demandTotal == 0 || !IsNeedUnlocked(need.need))) continue;

                row.visible = true;

                ServiceLoad load = monitor?.Get(need.need);
                ServiceLoadState state = load != null ? load.State : ServiceLoadState.NORMAL;
                BottleneckCause cause = load != null ? load.Cause : BottleneckCause.NONE;
                BottleneckCause recoveringFrom = load != null ? load.RecoveringFrom : BottleneckCause.NONE;
                BoostView boost = GetBoostView(load);

                // This runs every frame. Rewriting the text and re-enabling the row each time made the
                // whole panel rebuild its layout, so the row is only updated when its content changes.
                // The cause is compared too: it can change while the row stays a bottleneck
                // (a Worker is assigned, but the building is still too slow).
                if (row.shownFilled == need.filled && row.shownTotal == need.demandTotal &&
                    row.shownState == state && row.shownCause == cause &&
                    row.shownRecoveringFrom == recoveringFrom && row.shownBoost == boost)
                    continue;
                row.shownFilled = need.filled;
                row.shownTotal = need.demandTotal;
                row.shownState = state;
                row.shownCause = cause;
                row.shownRecoveringFrom = recoveringFrom;
                row.shownBoost = boost;

                Color color = normalColor;
                string causeLine = null;
                bool showManage = false;

                switch (state)
                {
                    case ServiceLoadState.BOTTLENECK:
                        color = bottleneckColor;
                        // Manage moves a Worker, so it is offered only when the Worker is missing.
                        // A building that is too small gets Speed Up instead (see GetBoostView).
                        showManage = cause == BottleneckCause.MISSING_WORKER;
                        // The cause stays on the row for as long as the bottleneck lasts,
                        // so the player can read it after the alert has hidden.
                        causeLine = GetCauseLabel(cause);
                        break;
                    case ServiceLoadState.RECOVERING:
                        color = recoveringColor;
                        causeLine = recoveringLabel;
                        break;
                }

                row.valueText.text = $"{row.label} {need.filled}/{need.demandTotal}";
                row.valueText.color = color;
                ApplyCause(row, causeLine, color);
                if (row.button != null)
                    row.button.gameObject.SetActive(showManage);
                ApplyBoostView(row, boost);
                ApplyProgress(row, need, state);
            }
        }

        foreach (Row row in rows)
            if (row.root.activeSelf != row.visible) row.root.SetActive(row.visible);
    }
}
