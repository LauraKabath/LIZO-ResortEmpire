using System;
using UnityEngine;

// Connects the Staff panel to the game: shows which Managers and Specialists are hired and
// hires them for Coins. StaffPanelUI only draws; the rules are in GameController.
[RequireComponent(typeof(StaffPanelUI))]
public sealed class StaffPanelController : MonoBehaviour
{
    [SerializeField] private GameController game;

    // Card order of the panel: one Manager per building, then the two Specialists.
    // Spa has no Manager.
    private static readonly BuildingType[] managerBuildings = Array.FindAll((BuildingType[])Enum.GetValues(typeof(BuildingType)),
            building => building.HasStaff());
    private static readonly SpecialistType[] specialists =
        (SpecialistType[])Enum.GetValues(typeof(SpecialistType));

    private StaffPanelUI panel;
    private bool subscribed;
    private int shownCoins = -1;

    private void Awake()
    {
        panel = GetComponent<StaffPanelUI>();
        // A prefab cannot reference scene objects, so fall back to the scene's GameController.
        if (game == null) game = FindFirstObjectByType<GameController>();
    }

    private void OnEnable()
    {
        if (panel == null || game == null) return;
        if (!subscribed)
        {
            panel.ManagerActionRequested += OnManagerAction;
            panel.SpecialistActionRequested += OnSpecialistAction;
            game.StaffChanged += Refresh;
            game.PhaseChanged += OnPhaseChanged;
            subscribed = true;
        }
        Refresh();
    }

    private void OnDisable()
    {
        if (!subscribed) return;
        panel.ManagerActionRequested -= OnManagerAction;
        panel.SpecialistActionRequested -= OnSpecialistAction;
        if (game != null)
        {
            game.StaffChanged -= Refresh;
            game.PhaseChanged -= OnPhaseChanged;
        }
        subscribed = false;
    }

    private void Update()
    {
        // Coins can change while the panel is open; the buttons follow.
        if (game != null && game.IsInitialized && game.Data.coins != shownCoins) Refresh();
    }

    private void OnPhaseChanged(ResortPhase _)
    {
        if (game != null && !game.CanUpgradeBuildings) { panel.Close(); return; }
        Refresh();
    }

    private void OnManagerAction(int index)
    {
        if (index < 0 || index >= managerBuildings.Length) return;
        if (!game.TryHireManager(managerBuildings[index], out string error))
            Debug.Log("Manager was not hired: " + error, this);
        Refresh();
    }

    private void OnSpecialistAction(int index)
    {
        if (index < 0 || index >= specialists.Length) return;
        if (!game.TryHireSpecialist(specialists[index], out string error))
            Debug.Log("Specialist was not hired: " + error, this);
        Refresh();
    }

    private void Refresh()
    {
        if (panel == null || game == null || !game.IsInitialized) return;
        shownCoins = game.Data.coins;

        for (int index = 0; index < managerBuildings.Length; index++)
        {
            BuildingType building = managerBuildings[index];
            string buildingName = game.GetBuildingDefinition(building).DisplayName;
            StaffHireStatus status = game.GetManagerHireStatus(building);
            string bonus = $"+{game.ManagerSpeedBonusPercent}% {buildingName} speed";
            panel.SetManager(index, StaffCatalog.GetManagerName(building).ToUpperInvariant(),
                status == StaffHireStatus.AlreadyHired ? "HIRED" : "NOT HIRED",
                Describe(status, game.ManagerHireCost, bonus),
                status == StaffHireStatus.Affordable);
        }

        for (int index = 0; index < specialists.Length; index++)
        {
            StaffHireStatus status = game.GetSpecialistHireStatus(specialists[index]);
            panel.SetSpecialist(index,
                status == StaffHireStatus.AlreadyHired ? "HIRED" : "NOT HIRED",
                Describe(status, game.SpecialistHireCost, "Ready for VIP requests"),
                status == StaffHireStatus.Affordable);
        }
    }

    // Second line of a card, kept short to fit: what the staff member gives once hired,
    // otherwise the price or the reason the button is off.
    private static string Describe(StaffHireStatus status, int cost, string effect)
    {
        switch (status)
        {
            case StaffHireStatus.AlreadyHired: return effect;
            case StaffHireStatus.Affordable: return $"PRICE: {cost} Coins";
            case StaffHireStatus.NotAffordable: return $"Needs {cost} Coins";
            case StaffHireStatus.BuildingNotOwned: return "Buy the building first";
            default: return "Hire between waves";
        }
    }
}
