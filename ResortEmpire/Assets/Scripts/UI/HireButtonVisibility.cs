using UnityEngine;
using UnityEngine.UI;

public sealed class HireButtonVisibility : MonoBehaviour
{
    [SerializeField] private GameController game;
    [SerializeField] private Button button;

    private void Start()
    {
        game.PhaseChanged += OnPhase;
        OnPhase(game.Phase);
    }

    private void OnDestroy()
    {
        if (game != null) game.PhaseChanged -= OnPhase;
    }

    private void OnPhase(ResortPhase _) => button.gameObject.SetActive(game.CanUpgradeBuildings);
}