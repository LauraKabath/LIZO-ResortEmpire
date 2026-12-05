using System;
using UnityEngine;

// Shows the boat that brings the guests of a wave: it sails to the dock when the wave starts,
// waits there while the wave runs and sails away when the wave is over.
// Purely visual, like GuestArrivalVisuals: it only reads the wave and changes nothing in the game.
[DisallowMultipleComponent]
public sealed class GuestBoatVisuals : MonoBehaviour
{
    // One boat. A later look replaces the earlier one once its wave is reached.
    [Serializable]
    private sealed class BoatLook
    {
        [Tooltip("First wave that uses this boat.")]
        [Min(1)] public int fromWave = 1;

        [Tooltip("Seen from behind, sailing up and to the left towards the dock.")]
        public Sprite arriving;

        [Tooltip("Seen from the front, sailing back out to sea.")]
        public Sprite leaving;
    }

    private enum Stage { Away, WithWave, Leaving }

    [SerializeField] private GameController gameController;

    [Tooltip("Child that draws the boat. It is hidden while no boat is around.")]
    [SerializeField] private SpriteRenderer boat;

    [SerializeField] private BoatLook[] looks = Array.Empty<BoatLook>();

    [Header("Route")]
    [Tooltip("Where the boat appears and disappears, outside the camera bounds.")]
    [SerializeField] private Transform seaPoint;

    [Tooltip("Where the boat waits while guests step off.")]
    [SerializeField] private Transform dockPoint;

    [Tooltip("Wave time the boat needs to reach the dock. Guests step off after that.")]
    [SerializeField, Min(0.1f)] private float arrivalSeconds = 3.5f;

    [SerializeField, Min(0.1f)] private float leaveSeconds = 4.5f;

    [Tooltip("Part of the trip over which the boat fades in or out at the sea end.")]
    [SerializeField, Range(0.01f, 0.5f)] private float fadePart = 0.12f;

    [Header("Bobbing")]
    [SerializeField, Min(0f)] private float bobHeight = 0.03f;
    [SerializeField, Min(0.1f)] private float bobSeconds = 2.4f;
    [SerializeField, Min(0f)] private float rollDegrees = 1.2f;

    private Stage stage = Stage.Away;
    private BoatLook look;
    private Vector3 position;
    private float leaveTimer;
    private float bobClock;

    // Wave time at which the boat is at the dock; guests are not shown stepping off before that.
    public double ArrivalSeconds => isActiveAndEnabled && IsSetUp ? arrivalSeconds : 0d;

    public bool IsVisible => boat != null && boat.enabled;
    public bool IsAtDock => stage == Stage.WithWave && IsSetUp && position == dockPoint.position;

    private bool IsSetUp => boat != null && seaPoint != null && dockPoint != null && looks != null && looks.Length > 0;

    private void Awake()
    {
        if (boat != null) boat.enabled = false;
        if (!IsSetUp) Debug.LogWarning("The guest boat needs a renderer, both route points and at least one look.", this);
    }

    private void OnEnable()
    {
        if (gameController == null) gameController = FindFirstObjectByType<GameController>();
    }

    private void OnDisable() => Hide();

    // After GameController.Update, so the boat always matches the wave time of this frame.
    private void LateUpdate()
    {
        if (!IsSetUp) return;

        WaveData wave = GetRunningWave(out bool paused);
        if (wave != null)
        {
            // The trip follows wave time, so the boat stands still while the wave is paused
            // and is in the right place after a save is loaded.
            stage = Stage.WithWave;
            look = PickLook(wave.waveNumber);
            if (!paused) bobClock += Time.deltaTime;
            float part = Mathf.Clamp01((float)(wave.elapsedSeconds / arrivalSeconds));
            position = Vector3.Lerp(seaPoint.position, dockPoint.position, SlowDown(part));
            Show(look.arriving, part / fadePart);
            return;
        }

        if (stage == Stage.WithWave)
        {
            stage = Stage.Leaving;
            leaveTimer = 0f;
        }
        if (stage != Stage.Leaving) return;

        // No wave clock runs any more, so the way back uses game time.
        leaveTimer += Time.deltaTime;
        bobClock += Time.deltaTime;
        float gone = leaveTimer / leaveSeconds;
        if (gone >= 1f)
        {
            Hide();
            return;
        }
        Vector3 from = position;
        Show(look.leaving != null ? look.leaving : look.arriving, (1f - gone) / fadePart,
            Vector3.Lerp(from, seaPoint.position, gone * gone));
    }

    private WaveData GetRunningWave(out bool paused)
    {
        paused = false;
        if (gameController == null || !gameController.IsInitialized) return null;
        ResortPhase phase = gameController.Phase;
        if (phase != ResortPhase.WAVE_ACTIVE && phase != ResortPhase.WAVE_PAUSED) return null;
        paused = phase == ResortPhase.WAVE_PAUSED;
        WaveData wave = gameController.ActiveWave;
        return wave == null || wave.isComplete ? null : wave;
    }

    private BoatLook PickLook(int waveNumber)
    {
        BoatLook best = looks[0];
        foreach (BoatLook candidate in looks)
            if (candidate != null && candidate.fromWave <= waveNumber && (best == null || candidate.fromWave >= best.fromWave))
                best = candidate;
        return best;
    }

    // Full speed out at sea, slowing down to a stop at the dock.
    private static float SlowDown(float part) => part * (3f - part * part) * 0.5f;

    private void Show(Sprite sprite, float visible) => Show(sprite, visible, position);

    private void Show(Sprite sprite, float visible, Vector3 at)
    {
        float swing = Mathf.Sin(bobClock / bobSeconds * Mathf.PI * 2f);
        Transform boatTransform = boat.transform;
        boatTransform.position = at + Vector3.up * (swing * bobHeight);
        boatTransform.rotation = Quaternion.Euler(0f, 0f, Mathf.Cos(bobClock / bobSeconds * Mathf.PI * 2f) * rollDegrees);
        if (boat.sprite != sprite) boat.sprite = sprite;
        Color color = boat.color;
        color.a = Mathf.Clamp01(visible);
        boat.color = color;
        boat.enabled = true;
    }

    private void Hide()
    {
        stage = Stage.Away;
        if (boat != null) boat.enabled = false;
    }

#if UNITY_EDITOR
    // Shows the route in the Scene view while the points are being edited.
    private void OnDrawGizmos()
    {
        if (seaPoint == null || dockPoint == null) return;
        Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.9f);
        Gizmos.DrawLine(seaPoint.position, dockPoint.position);
        Gizmos.DrawWireSphere(dockPoint.position, 0.15f);
    }
#endif
}
