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
        public Button button; // tlačidlo Manage otvorí prideľovanie Workerov
        [Tooltip("Riadok sa zobrazí až keď je budova pre túto potrebu kúpená.")]
        public bool requiresUnlock;

        // What the row shows now, so the UI is only touched when something changes.
        [System.NonSerialized] public bool visible;
        [System.NonSerialized] public int shownFilled = -1;
        [System.NonSerialized] public int shownTotal = -1;
        [System.NonSerialized] public ServiceLoadState shownState;
    }

    [SerializeField] private GameObject panelRoot;
    [SerializeField] private Row[] rows;

    [Header("Service load colors")]
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color bottleneckColor = Color.red;
    [SerializeField] private Color recoveringColor = new Color(1f, 0.7f, 0.2f);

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
            if (row.button == null) continue;
            NeedType need = row.need;
            row.button.onClick.AddListener(() => OnRowClicked(need));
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
        game?.ServiceLoad?.Update();
        if (panelRoot.activeSelf) Refresh();
    }

    private void HandleLoadChanged(ServiceLoad load)
    {
        if (load.State != ServiceLoadState.BOTTLENECK) return;
        ShowAlert(GetLabel(load.Need), load.Cause);
    }

    private void ShowAlert(string label, BottleneckCause cause)
    {
        if (alertRoot == null || alertText == null) return;

        alertText.text = cause switch
        {
            BottleneckCause.MISSING_WORKER =>
                $"{label}: no Worker assigned. Assign a Worker to the building's slot.",
            BottleneckCause.INSUFFICIENT_CAPACITY =>
                $"{label}: building capacity is too low even with a Worker. Upgrade the building.",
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

                // This runs every frame. Rewriting the text and re-enabling the row each time made the
                // whole panel rebuild its layout, so the row is only updated when its content changes.
                if (row.shownFilled == need.filled && row.shownTotal == need.demandTotal && row.shownState == state)
                    continue;
                row.shownFilled = need.filled;
                row.shownTotal = need.demandTotal;
                row.shownState = state;

                string text = $"{row.label} {need.filled}/{need.demandTotal}";
                Color color = normalColor;
                bool showManage = false;

                switch (state)
                {
                    case ServiceLoadState.BOTTLENECK:
                        color = bottleneckColor;
                        showManage = true;        // len tlačidlo Manage
                        break;
                    case ServiceLoadState.RECOVERING:
                        color = recoveringColor;
                        text += " (recovering)";  // tlačidlo zmizne
                        break;
                }

                row.valueText.text = text;
                row.valueText.color = color;
                if (row.button != null)
                    row.button.gameObject.SetActive(showManage);
            }
        }

        foreach (Row row in rows)
            if (row.root.activeSelf != row.visible) row.root.SetActive(row.visible);
    }
}
