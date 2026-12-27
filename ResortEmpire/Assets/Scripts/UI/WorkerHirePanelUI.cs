using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public sealed class WorkerHirePanelUI : MonoBehaviour
{
    [SerializeField] private GameController game;
    [SerializeField] private Button hireButton;
    [SerializeField] private Button closeButton;
    [SerializeField] private TMP_Text priceText;
    [SerializeField] private TMP_Text limitText;
    [SerializeField] private TMP_Text blockReasonText;

    [Header("Building selection")]
    [SerializeField] private Button previousButton;
    [SerializeField] private Button nextButton;
    [Tooltip("Shows the name of the selected building, between the arrows.")]
    [SerializeField] private TMP_Text targetText;

    private readonly List<BuildingType> ownedBuildings = new List<BuildingType>();
    private int selectedIndex;
    private bool subscribed;

    private void Awake()
    {
        // A prefab cannot reference scene objects, so fall back to the scene's GameController.
        if (game == null) game = FindFirstObjectByType<GameController>();
    }

    private void OnEnable()
    {
        if (game == null || !game.IsInitialized) return;
        Subscribe();
        RebuildOwnedList();
        Refresh();
    }

    private void Start()
    {
        if (game == null || !game.IsInitialized) return;
        Subscribe();
        RebuildOwnedList();
        Refresh();
    }

    private void OnDisable() => Unsubscribe();
    private void OnDestroy() => Unsubscribe();

    private void Subscribe()
    {
        if (subscribed) return;
        hireButton.onClick.AddListener(OnHireClicked);
        if (closeButton != null) closeButton.onClick.AddListener(Close);
        if (previousButton != null) previousButton.onClick.AddListener(SelectPrevious);
        if (nextButton != null) nextButton.onClick.AddListener(SelectNext);
        game.Workers.Changed += Refresh;
        game.PhaseChanged += OnPhaseChanged;
        game.BuildingUpgraded += OnBuildingUpgraded;
        subscribed = true;
    }

    private void Unsubscribe()
    {
        if (!subscribed) return;
        if (hireButton != null) hireButton.onClick.RemoveListener(OnHireClicked);
        if (closeButton != null) closeButton.onClick.RemoveListener(Close);
        if (previousButton != null) previousButton.onClick.RemoveListener(SelectPrevious);
        if (nextButton != null) nextButton.onClick.RemoveListener(SelectNext);
        if (game != null)
        {
            if (game.Workers != null) game.Workers.Changed -= Refresh;
            game.PhaseChanged -= OnPhaseChanged;
            game.BuildingUpgraded -= OnBuildingUpgraded;
        }
        subscribed = false;
    }

    // Called by the HUD button that opens the panel.
    public void Open()
    {
        gameObject.SetActive(true);
        if (game != null && game.IsInitialized)
        {
            RebuildOwnedList();
            Refresh();
        }
    }

    // Optional: open with a building already selected (e.g. from a future building popup).
    public void Open(BuildingType target)
    {
        Open();
        int index = ownedBuildings.IndexOf(target);
        if (index >= 0)
        {
            selectedIndex = index;
            Refresh();
        }
    }

    public void Close() => gameObject.SetActive(false);

    private void OnPhaseChanged(ResortPhase _)
    {
        // Hiring is only allowed between waves, so close the panel when a wave starts.
        if (!game.CanUpgradeBuildings)
        {
            Close();
            return;
        }
        RebuildOwnedList();
        Refresh();
    }

    private void OnBuildingUpgraded(BuildingType _) => Refresh();

    // Owned buildings only. Keeps the current selection if the building is still owned.
    private void RebuildOwnedList()
    {
        BuildingType? previous = ownedBuildings.Count > 0 && selectedIndex < ownedBuildings.Count
            ? ownedBuildings[selectedIndex]
            : (BuildingType?)null;

        ownedBuildings.Clear();
        foreach (BuildingData b in game.Data.buildings)
            if (b.owned && b.type.HasStaff()) ownedBuildings.Add(b.type); // Spa has no Workers.

        selectedIndex = previous.HasValue ? Mathf.Max(0, ownedBuildings.IndexOf(previous.Value)) : 0;
    }

    private void SelectPrevious()
    {
        if (ownedBuildings.Count == 0) return;
        selectedIndex = (selectedIndex - 1 + ownedBuildings.Count) % ownedBuildings.Count;
        Refresh();
    }

    private void SelectNext()
    {
        if (ownedBuildings.Count == 0) return;
        selectedIndex = (selectedIndex + 1) % ownedBuildings.Count;
        Refresh();
    }

    private void OnHireClicked()
    {
        if (ownedBuildings.Count == 0) return;

        if (!game.TryHireWorker(ownedBuildings[selectedIndex], out string error))
            blockReasonText.text = error;
        else
            Refresh();
    }

    private void Refresh()
    {
        priceText.text = $"{game.WorkerHireCost} Coins";
        limitText.text = $"Workers: {game.Workers.Workers.Count} / {game.Workers.WorkerCap}";

        bool hasBuildings = ownedBuildings.Count > 0;
        bool canBrowse = ownedBuildings.Count > 1;
        if (previousButton != null) previousButton.interactable = canBrowse;
        if (nextButton != null) nextButton.interactable = canBrowse;

        if (!hasBuildings)
        {
            if (targetText != null) targetText.text = "-";
            hireButton.interactable = false;
            blockReasonText.text = "No building to hire into.";
            return;
        }

        BuildingType target = ownedBuildings[selectedIndex];
        if (targetText != null)
            targetText.text = game.GetBuildingDefinition(target).DisplayName;

        string reason = game.GetWorkerHireBlockReason(target);
        hireButton.interactable = reason == null;
        blockReasonText.text = reason ?? string.Empty;
    }
}