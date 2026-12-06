using System;
using System.Collections.Generic;
using UnityEngine;

// Shows the demand of the running wave as guests walking from the dock to the buildings.
// Purely visual: it only reads the wave. Guests make no decisions and change nothing in the game.
[DisallowMultipleComponent]
public sealed class GuestArrivalVisuals : MonoBehaviour
{
    [Serializable]
    private sealed class Route
    {
        public BuildingType building;

        [Tooltip("Walking path from the boat to the building entrance, in order. Routes can share waypoints.")]
        public Transform[] waypoints;

        [NonSerialized] public float length;
        private readonly List<Vector3> points = new List<Vector3>();
        private readonly List<float> distances = new List<float>();

        // Waypoint positions are read once; guests then follow the stored path.
        public bool Prepare()
        {
            points.Clear();
            distances.Clear();
            length = 0f;
            if (waypoints == null) return false;
            foreach (Transform waypoint in waypoints)
            {
                if (waypoint == null) continue;
                if (points.Count > 0) length += Vector3.Distance(points[points.Count - 1], waypoint.position);
                points.Add(waypoint.position);
                distances.Add(length);
            }
            return points.Count >= 2 && length > 0f;
        }

        // Position after walking `distance` from the first waypoint, and the direction of that step.
        public Vector3 GetPosition(float distance, out Vector2 heading)
        {
            int last = points.Count - 1;
            int index = 1;
            while (index < last && distance > distances[index]) index++;
            Vector3 from = points[index - 1], to = points[index];
            heading = to - from;
            float segment = distances[index] - distances[index - 1];
            return segment <= 0f ? to : Vector3.Lerp(from, to, Mathf.Clamp01((distance - distances[index - 1]) / segment));
        }
    }

    // One guest character. Every walk has three frames: a step, standing, the other step.
    [Serializable]
    private sealed class GuestLook
    {
        [Tooltip("Seen from the side, drawn facing right. Mirrored when the guest walks left.")]
        public Sprite[] walkSide;

        [Tooltip("Seen from behind, for walking up the screen.")]
        public Sprite[] walkUp;

        [Tooltip("Seen from the front, for walking down the screen.")]
        public Sprite[] walkDown;

        public Sprite[] GetWalk(Vector2 heading)
        {
            // Island paths run diagonally, so the side view is used unless the step is clearly vertical.
            Sprite[] frames = Mathf.Abs(heading.y) <= Mathf.Abs(heading.x) * 1.5f ? walkSide
                : heading.y > 0f ? walkUp : walkDown;
            return frames != null && frames.Length > 0 ? frames : walkSide;
        }
    }

    private sealed class Guest
    {
        public Transform transform;
        public SpriteRenderer renderer;
        public Route route;
        public GuestLook look;
        public double departureSeconds;
        public Vector3 offset;
        public Vector3 scale;
    }

    [SerializeField] private GameController gameController;

    [Tooltip("Optional. Guests are shown stepping off only after this boat has reached the dock.")]
    [SerializeField] private GuestBoatVisuals boat;

    [Header("Guests")]
    [Tooltip("Inactive child that every guest is copied from. Its sorting keeps guests under the UI.")]
    [SerializeField] private SpriteRenderer guestTemplate;

    [SerializeField] private GuestLook[] guestLooks = Array.Empty<GuestLook>();

    [Tooltip("World height of one walk frame.")]
    [SerializeField, Min(0.05f)] private float guestHeight = 1.1f;

    [Tooltip("Guests beyond this number are not shown. The wave itself is not affected.")]
    [SerializeField, Min(1)] private int maxVisibleGuests = 40;

    [Header("Movement")]
    [SerializeField, Min(0.1f)] private float walkSpeed = 2.4f;

    [Tooltip("Shortest time between two guests stepping off the boat.")]
    [SerializeField, Min(0f)] private float boardingGapSeconds = 0.4f;

    [Tooltip("How far guests step aside from the route, so they do not walk in one line.")]
    [SerializeField, Min(0f)] private float spread = 0.18f;

    [Tooltip("Distance walked during one full walk cycle (two steps).")]
    [SerializeField, Min(0.05f)] private float strideLength = 0.9f;

    [SerializeField, Min(0.01f)] private float appearSeconds = 0.35f;
    [SerializeField, Min(0.01f)] private float enterSeconds = 0.3f;

    [Header("Routes")]
    [SerializeField] private Route[] routes = Array.Empty<Route>();

    private readonly Dictionary<BuildingType, Route> routeByBuilding = new Dictionary<BuildingType, Route>();
    private readonly List<Guest> walking = new List<Guest>();
    private readonly Stack<Guest> spare = new Stack<Guest>();
    private readonly List<GuestDeparture> plan = new List<GuestDeparture>();
    private readonly List<double> travelSecondsByNeed = new List<double>();
    private WaveData shownWave;
    private int nextDeparture;
    private int rushDeparted;

    public int VisibleGuests => walking.Count;

    private void Awake()
    {
        if (guestTemplate != null) guestTemplate.gameObject.SetActive(false);
        foreach (Route route in routes)
        {
            if (route != null && route.Prepare())
                routeByBuilding[route.building] = route;
            else
                Debug.LogWarning($"Guest route for {route?.building} needs at least two waypoints.", this);
        }
    }

    private void OnEnable()
    {
        if (gameController == null) gameController = FindFirstObjectByType<GameController>();
    }

    private void OnDisable() => Clear();

    // After GameController.Update, so guests always match the wave time of this frame.
    private void LateUpdate()
    {
        WaveData wave = GetRunningWave();
        if (wave == null)
        {
            if (shownWave != null) Clear();
            return;
        }

        if (!ReferenceEquals(wave, shownWave))
        {
            Clear();
            shownWave = wave;
            PlanWave(wave);
        }

        SendDueGuests(wave);
        MoveGuests(wave.elapsedSeconds);
    }

    // Guests follow wave time, so they stand still while the wave is paused.
    private WaveData GetRunningWave()
    {
        if (gameController == null || !gameController.IsInitialized) return null;
        ResortPhase phase = gameController.Phase;
        if (phase != ResortPhase.WAVE_ACTIVE && phase != ResortPhase.WAVE_PAUSED) return null;
        WaveData wave = gameController.ActiveWave;
        return wave == null || wave.isComplete ? null : wave;
    }

    // The whole wave is planned once: its arrival times are known from the start.
    private void PlanWave(WaveData wave)
    {
        travelSecondsByNeed.Clear();
        foreach (WaveNeedData need in wave.needs)
            travelSecondsByNeed.Add(routeByBuilding.TryGetValue(need.building, out Route route)
                ? route.length / walkSpeed
                : double.NaN);
        GuestArrivalSchedule.PlanRegularDepartures(wave, travelSecondsByNeed, boardingGapSeconds, plan,
            boat != null ? boat.ArrivalSeconds : 0d);
    }

    private void SendDueGuests(WaveData wave)
    {
        double now = wave.elapsedSeconds;
        while (nextDeparture < plan.Count && plan[nextDeparture].Seconds <= now)
        {
            GuestDeparture guest = plan[nextDeparture++];
            Send(routeByBuilding[wave.needs[guest.NeedIndex].building], guest.Seconds, now,
                Mix(wave.waveNumber, guest.NeedIndex, guest.Number));
        }

        // Sudden Rush guests can only leave once the rush has picked its building.
        SuddenRushState rush = wave.suddenRush;
        if (rush == null || !rush.started || !routeByBuilding.TryGetValue(rush.building, out Route rushRoute))
            return;
        double rushTravelSeconds = rushRoute.length / walkSpeed;
        while (rushDeparted < rush.units)
        {
            int index = rushDeparted + 1;
            double departure = GuestArrivalSchedule.DepartureSeconds(
                GuestArrivalSchedule.RushArrivalSeconds(rush, index), rushTravelSeconds,
                rush.startSeconds + (index - 1) * boardingGapSeconds);
            if (departure > now) break;
            rushDeparted = index;
            Send(rushRoute, departure, now, Mix(wave.waveNumber, -1, index));
        }
    }

    private void Send(Route route, double departureSeconds, double now, uint seed)
    {
        // After loading a save the wave can be far along: guests who would already be inside are skipped.
        if (now - departureSeconds >= route.length / walkSpeed + enterSeconds) return;
        if (walking.Count >= maxVisibleGuests || guestTemplate == null) return;

        Guest guest = spare.Count > 0 ? spare.Pop() : CreateGuest();
        guest.route = route;
        guest.departureSeconds = departureSeconds;

        // The same guest looks the same after a reload, because the seed comes from the wave.
        if (guestLooks != null && guestLooks.Length > 0)
            guest.look = guestLooks[seed % (uint)guestLooks.Length];
        Sprite firstFrame = GetFrame(guest.look, Vector2.right, 0f);
        if (firstFrame != null) guest.renderer.sprite = firstFrame;
        float spriteHeight = guest.renderer.sprite != null ? guest.renderer.sprite.bounds.size.y : 0f;
        guest.scale = Vector3.one * (spriteHeight > 0f ? guestHeight / spriteHeight : 1f);
        float angle = ((seed >> 8) & 0xFFFF) / 65535f * Mathf.PI * 2f;
        float radius = spread * (((seed >> 24) & 0xFF) / 255f);
        guest.offset = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle) * 0.5f, 0f) * radius;

        guest.renderer.gameObject.SetActive(true);
        walking.Add(guest);
    }

    // The walk follows the distance, so a paused wave also stops the legs.
    private Sprite GetFrame(GuestLook look, Vector2 heading, float walked)
    {
        Sprite[] frames = look?.GetWalk(heading);
        if (frames == null || frames.Length == 0) return null;
        int phase = (int)(walked / strideLength * 4f) & 3; // step, standing, other step, standing
        return frames[Mathf.Min(phase == 3 ? 1 : phase, frames.Length - 1)];
    }

    private Guest CreateGuest()
    {
        SpriteRenderer sprite = Instantiate(guestTemplate, transform);
        sprite.name = "Guest";
        return new Guest { transform = sprite.transform, renderer = sprite };
    }

    private void MoveGuests(double now)
    {
        for (int index = walking.Count - 1; index >= 0; index--)
        {
            Guest guest = walking[index];
            float routeLength = guest.route.length;
            float travelSeconds = routeLength / walkSpeed;
            float seconds = (float)(now - guest.departureSeconds);
            if (seconds >= travelSeconds + enterSeconds)
            {
                Release(index);
                continue;
            }

            float walked = Mathf.Clamp(seconds, 0f, travelSeconds) * walkSpeed;
            // Guests step off the boat and reach the entrance at one point, and spread out in between.
            float aside = Mathf.Clamp01(Mathf.Min(walked, routeLength - walked));
            guest.transform.position = guest.route.GetPosition(walked, out Vector2 heading) + guest.offset * aside;
            guest.renderer.flipX = heading.x < 0f;
            Sprite frame = GetFrame(guest.look, heading, walked);
            if (frame != null && guest.renderer.sprite != frame) guest.renderer.sprite = frame;

            // Appear on the dock, disappear into the building.
            float visible = Mathf.Clamp01(seconds / appearSeconds) *
                            Mathf.Clamp01((travelSeconds + enterSeconds - seconds) / enterSeconds);
            guest.transform.localScale = guest.scale * Mathf.Lerp(0.6f, 1f, visible);
            Color color = guest.renderer.color;
            color.a = visible;
            guest.renderer.color = color;
        }
    }

    private void Release(int index)
    {
        Guest guest = walking[index];
        guest.renderer.gameObject.SetActive(false);
        walking[index] = walking[walking.Count - 1];
        walking.RemoveAt(walking.Count - 1);
        spare.Push(guest);
    }

    private void Clear()
    {
        for (int index = walking.Count - 1; index >= 0; index--) Release(index);
        plan.Clear();
        shownWave = null;
        nextDeparture = 0;
        rushDeparted = 0;
    }

    private static uint Mix(int a, int b, int c)
    {
        unchecked
        {
            uint hash = 2166136261;
            hash = (hash ^ (uint)a) * 16777619;
            hash = (hash ^ (uint)b) * 16777619;
            hash = (hash ^ (uint)c) * 16777619;
            hash ^= hash >> 13;
            hash *= 0x5bd1e995;
            hash ^= hash >> 15;
            return hash;
        }
    }

#if UNITY_EDITOR
    // Shows the routes in the Scene view while the waypoints are being edited.
    private void OnDrawGizmos()
    {
        if (routes == null) return;
        Gizmos.color = new Color(1f, 0.3f, 0.8f, 0.9f);
        foreach (Route route in routes)
        {
            if (route?.waypoints == null) continue;
            Transform previous = null;
            foreach (Transform waypoint in route.waypoints)
            {
                if (waypoint == null) continue;
                if (previous != null) Gizmos.DrawLine(previous.position, waypoint.position);
                previous = waypoint;
            }
        }
    }
#endif
}
