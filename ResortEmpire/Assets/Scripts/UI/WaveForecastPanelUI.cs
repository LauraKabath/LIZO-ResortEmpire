using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class WaveForecastPanelUI : MonoBehaviour
{
    [System.Serializable]
    public class Row
    {
        public NeedType need;
        public GameObject root;
        public TMP_Text valueText;
        public bool requiresUnlock;
    }

    [Header("Panel Visibility")]
    [SerializeField] private GameObject panelRoot;

    [Header("Collapse / Expand")]
    [SerializeField] private GameObject expandedPanel;
    [SerializeField] private GameObject collapsedTab;

    [Header("Small Screens")]
    [Tooltip("The Hire and Manager buttons below the panel. Found automatically when empty.")]
    [SerializeField] private RectTransform buttonsBelow;
    [Tooltip("Free space kept between the open forecast and the buttons.")]
    [SerializeField, Min(0f)] private float gapAboveButtons = 12f;
    [Tooltip("The forecast never gets smaller than this part of its size, so it stays readable.")]
    [SerializeField, Range(0.3f, 1f)] private float minScale = 0.6f;

    [Header("Forecast Needs")]
    [SerializeField] private Row[] rows;

    [Header("Wave Data (Waves.json)")]
    [Tooltip("Fill the forecast with the next wave's demand from Waves.json. Off keeps the authored placeholder texts.")]
    [SerializeField] private TMP_Text waveNumberText;

    private GameController game;
    private bool isExpanded = true;
    private string[] rowLabels;
    private WorkerRoster subscribedRoster;
    private readonly Vector3[] buttonCorners = new Vector3[4];

    private void Awake()
    {
        game = FindFirstObjectByType<GameController>();
        if (buttonsBelow == null)
        {
            var staffButtons = FindFirstObjectByType<HireButtonVisibility>();
            if (staffButtons != null) buttonsBelow = (RectTransform)staffButtons.transform;
        }
        CaptureRowLabels();
        SetExpanded(false);
    }

    private void OnEnable()
    {
        if (game == null)
            game = FindFirstObjectByType<GameController>();

        if (game != null)
            game.PhaseChanged += HandlePhaseChanged;
    }

    private void Start()
    {
        HandlePhaseChanged(
            game != null
                ? game.Phase
                : ResortPhase.AWAITING_WAVE
        );
    }

    private void OnDisable()
    {
        if (game != null)
            game.PhaseChanged -= HandlePhaseChanged;

        UnsubscribeRoster();
    }

    
    private void HandlePhaseChanged(ResortPhase phase)
    {
        bool visible = phase == ResortPhase.AWAITING_WAVE;

        panelRoot.SetActive(visible);

        if (visible)
        {
            SetExpanded(false);
            RefreshNeeds();
        }
    }

    public void SetExpanded(bool expanded)
    {
        isExpanded = expanded;

        expandedPanel.SetActive(isExpanded);
        collapsedTab.SetActive(!isExpanded);

        // The height is needed right away, otherwise the first frame would show the full size.
        if (isExpanded) LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)transform);
        FitAboveButtons();
    }

    // LateUpdate, because the number of needs, the screen and its safe area can all change while open.
    private void LateUpdate() => FitAboveButtons();

    // Every owned building adds a row, and wide phones are low: shrinks the open forecast just enough
    // to end above the buttons. The pivot is the top-left corner, so the panel stays where it is.
    private void FitAboveButtons()
    {
        var panel = (RectTransform)transform;
        float scale = 1f;
        if (isExpanded && buttonsBelow != null && panel.parent != null && panel.rect.height > 0f)
        {
            buttonsBelow.GetWorldCorners(buttonCorners); // 1 = top-left
            float buttonsTop = panel.parent.InverseTransformPoint(buttonCorners[1]).y;
            float freeHeight = panel.localPosition.y - buttonsTop - gapAboveButtons;
            scale = Mathf.Clamp(freeHeight / panel.rect.height, minScale, 1f);
        }

        if (!Mathf.Approximately(panel.localScale.x, scale))
            panel.localScale = new Vector3(scale, scale, 1f);
    }

    public void ToggleExpanded()
    {
        SetExpanded(!isExpanded);
    }

        // Checks whether the player owns a building
    // that services the specified need.
    private bool IsNeedUnlocked(NeedType need)
    {
        if (game == null || game.Data == null)
            return false;

        foreach (BuildingData building in game.Data.buildings)
        {
            if (!building.owned || !building.type.HasStaff()) // SPA
                continue;

            if (game.GetBuildingDefinition(building.type).ServicedNeed == need)
                return true;
        }

        return false;
    }

    // A building's first wave is calmer than the forecast shown before the purchase, so the panel
    // says why: ": Pool opening!" after the wave number and NEW next to the new need.
    private const string NewTag = " <size=65%><color=#1F8A2E><b>NEW</b></color></size>";

    private bool IsNewNeed(NeedType need) => game.Data.buildings.Exists(building =>
        building.owned && building.firstWavePending && building.type.HasStaff() && // SPA
        game.GetBuildingDefinition(building.type).ServicedNeed == need);

    private string GetOpeningText()
    {
        List<BuildingData> opening = game.Data.buildings.FindAll(building =>
            building.owned && building.firstWavePending && building.type.HasStaff()); // SPA
        if (opening.Count == 0) return string.Empty;
        string what = opening.Count == 1
            ? game.GetBuildingDefinition(opening[0].type).DisplayName
            : $"{opening.Count} buildings";
        return $": <size=80%>{what} opening!</size>";
    }

    // Updates the visibility of forecast needs
    // based on currently owned buildings.
    public void RefreshNeeds()
    {
        if (game == null || game.Data == null)
            return;

        RefreshWaveData();
        return;
    }

    // Shows the wave that Start Wave will launch next (Data.nextWaveNumber),
    // so the last configured wave is forecast like any other.
    private void RefreshWaveData()
    {
        // GameController raises PhaseChanged once Waves.json is loaded; refresh then.
        if (!game.IsInitialized)
            return;

        EnsureRosterSubscribed();

        WaveDefinition wave = game.GetUpcomingWave();
        if (wave == null)
        {
            // No upcoming wave is configured: hide the panel instead of showing empty values.
            panelRoot.SetActive(false);
            return;
        }

        if (waveNumberText != null)
            waveNumberText.text = $"Wave {wave.waveNumber}{GetOpeningText()}";

        for (int index = 0; index < rows.Length; index++)
        {
            Row row = rows[index];
            if (row.root == null)
                continue;

            int demand = wave.GetDemand(row.need);

            // Needs of buildings that are not owned yet never spawn, so they are not forecast.
            // Optional needs are also hidden in waves that do not request them.
            bool visible = !row.requiresUnlock ||
                           (IsNeedUnlocked(row.need) && demand > 0);

            row.root.SetActive(visible);

            if (visible && row.valueText != null)
                row.valueText.text = $"{rowLabels[index]} x{demand}{(IsNewNeed(row.need) ? NewTag : string.Empty)}";
        }
    }

    // Keeps the authored label of each row ("Rooms" from "Rooms x8"),
    // so only the number is replaced with wave data.
    private void CaptureRowLabels()
    {
        if (rows == null)
            rows = new Row[0];

        rowLabels = new string[rows.Length];
        for (int index = 0; index < rows.Length; index++)
        {
            Row row = rows[index];
            string text = row.valueText != null ? row.valueText.text.Trim() : string.Empty;
            int separator = text.LastIndexOf(" x", System.StringComparison.Ordinal);
            rowLabels[index] = separator > 0 ? text.Substring(0, separator) : row.need.ToString();
        }
    }

    // A building purchase while awaiting the wave adds its need to the forecast.
    private void EnsureRosterSubscribed()
    {
        WorkerRoster roster = game != null ? game.Workers : null;
        if (roster == subscribedRoster)
            return;

        UnsubscribeRoster();
        subscribedRoster = roster;

        if (subscribedRoster != null)
            subscribedRoster.Changed += HandleWorkersChanged;
    }

    private void UnsubscribeRoster()
    {
        if (subscribedRoster != null)
            subscribedRoster.Changed -= HandleWorkersChanged;

        subscribedRoster = null;
    }

    private void HandleWorkersChanged()
    {
        if (panelRoot.activeSelf)
            RefreshNeeds();
    }
}
