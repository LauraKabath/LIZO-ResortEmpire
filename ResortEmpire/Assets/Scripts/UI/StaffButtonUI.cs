using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class StaffButtonUI : MonoBehaviour
{
    [SerializeField] private GameController game;
    [SerializeField] private StaffPanelUI staffPanel;
    [SerializeField] private Button button;

    private void Awake()
    {
        if (game == null) game = FindFirstObjectByType<GameController>();
        if (button != null) button.onClick.AddListener(OpenStaff);
    }

    private void OnEnable()
    {
        if (game != null) game.PhaseChanged += OnPhaseChanged;
        Refresh();
    }

    private void Start() => Refresh();

    private void OnDisable()
    {
        if (game != null) game.PhaseChanged -= OnPhaseChanged;
    }

    private void OnDestroy()
    {
        if (button != null) button.onClick.RemoveListener(OpenStaff);
    }

    private void OnPhaseChanged(ResortPhase _) => Refresh();

    private void Refresh()
    {
        if (button == null) return;
        bool available = game != null && game.CanUpgradeBuildings && staffPanel != null;
        button.gameObject.SetActive(available);
        if (!available && staffPanel != null) staffPanel.Close();
    }

    private void OpenStaff()
    {
        if (game != null && game.CanUpgradeBuildings && staffPanel != null)
            staffPanel.OpenWorkers();
    }
}
