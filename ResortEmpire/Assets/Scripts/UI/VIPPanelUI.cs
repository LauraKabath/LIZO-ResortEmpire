using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class VIPPanelUI : MonoBehaviour
{
    [Serializable]
    private sealed class OfferRow
    {
        public GameObject root;
        public TMP_Text title;
        public TMP_Text conditions;
    }

    [Serializable]
    private sealed class RequestRow
    {
        public GameObject root;
        public TMP_Text title;
        public TMP_Text status;
        public TMP_Text conditions;
        public Button action;
        public TMP_Text actionLabel;
    }

    [Header("Scene")]
    [SerializeField] private GameController game;
    [SerializeField] private Button openButton;
    [SerializeField] private TMP_Text openLabel;
    [SerializeField] private GameObject modal;
    [SerializeField] private RectTransform panel;
    [SerializeField] private Button closeButton;

    [Header("Adaptive panel sizing (Canvas units)")]
    [SerializeField] private Vector2 minPanelSize = new Vector2(900f, 620f);
    [SerializeField] private Vector2 maxPanelSize = new Vector2(1100f, 700f);
    [SerializeField, Min(0f)] private float safeAreaMargin = 16f;

    [Header("Navigation")]
    [SerializeField] private Button offersTab;
    [SerializeField] private Button requestsTab;
    [SerializeField] private Button previousButton;
    [SerializeField] private Button nextButton;
    [SerializeField] private TMP_Text pageLabel;
    [SerializeField] private Image portrait;
    [SerializeField] private Texture2D portraitSheet;
    [SerializeField] private TMP_Text guestName;
    [SerializeField] private TMP_Text guestInfo;
    [SerializeField] private TMP_Text emptyText;

    [Header("Offer Preview")]
    [SerializeField] private GameObject offerContent;
    [SerializeField] private OfferRow[] offerRows;
    [SerializeField] private Button acceptButton;
    [SerializeField] private Button laterButton;
    [SerializeField] private Button declineButton;

    [Header("Request Board")]
    [SerializeField] private GameObject requestContent;
    [SerializeField] private RequestRow[] requestRows;
    [SerializeField] private TMP_Text bonusHint;
    [SerializeField] private TMP_Text executionHint;

    [Header("Status Colours")]
    [SerializeField] private Color missingColor = new Color(0.75f, 0.16f, 0.13f);
    [SerializeField] private Color readyColor = new Color(0.12f, 0.44f, 0.21f);
    [SerializeField] private Color progressColor = new Color(0.8f, 0.36f, 0.08f);
    [SerializeField] private Color completedColor = new Color(0.33f, 0.21f, 0.58f);
    
    public event Action<string, VIPRequestState> RequestActionRequested;

    private readonly Dictionary<string, Sprite> portraits = new Dictionary<string, Sprite>();
    private readonly List<VIPGuestDefinition> offers = new List<VIPGuestDefinition>();
    private readonly List<VIPGuestDefinition> accepted = new List<VIPGuestDefinition>();
    private readonly List<VIPRequest> shownRequests = new List<VIPRequest>();
    private string selectedOffer;
    private string selectedGuest;
    private bool showingRequests;
    private GameController subscribedGame;

    private void Awake()
    {
        if (!ReferencesValid())
        {
            Debug.LogError("VIPPanelUI: Missing required prefab references. Check the Inspector.", this);
            if (modal != null) modal.SetActive(false);
            if (openButton != null) openButton.gameObject.SetActive(false);
            enabled = false;
            return;
        }
        modal.SetActive(false);
        openButton.gameObject.SetActive(false);
        openButton.onClick.AddListener(Open);
        closeButton.onClick.AddListener(Close);
        offersTab.onClick.AddListener(() => SelectTab(false));
        requestsTab.onClick.AddListener(() => SelectTab(true));
        previousButton.onClick.AddListener(() => MovePage(-1));
        nextButton.onClick.AddListener(() => MovePage(1));
        acceptButton.onClick.AddListener(() => Decide(VIPOfferState.ACCEPTED));
        laterButton.onClick.AddListener(() => Decide(VIPOfferState.DEFERRED));
        declineButton.onClick.AddListener(() => Decide(VIPOfferState.DECLINED));
        for (int i = 0; i < requestRows.Length; i++)
        {
            int index = i;
            requestRows[i].action.onClick.AddListener(() => RequestAction(index));
        }
        CreatePortraits();
    }

    private bool ReferencesValid()
    {
        return openButton != null && openLabel != null && modal != null && panel != null &&
            closeButton != null && offersTab != null && requestsTab != null &&
            previousButton != null && nextButton != null && pageLabel != null &&
            portrait != null && portraitSheet != null && guestName != null && guestInfo != null &&
            emptyText != null && offerContent != null && acceptButton != null &&
            laterButton != null && declineButton != null && requestContent != null &&
            bonusHint != null && executionHint != null &&
            offerRows != null && offerRows.Length == 4 &&
            offerRows.All(row => row != null && row.root != null && row.title != null && row.conditions != null) &&
            requestRows != null && requestRows.Length == 4 &&
            requestRows.All(row => row != null && row.root != null && row.title != null &&
                row.status != null && row.conditions != null && row.action != null && row.actionLabel != null);
    }

    [ContextMenu("Validate VIP UI References")]
    private void ValidateUIReferences()
    {
        if (ReferencesValid()) Debug.Log("VIPPanelUI: All required references assigned.", this);
        else Debug.LogError("VIPPanelUI: Missing required prefab references.", this);
    }

    private void OnEnable()
    {
        Subscribe();
        Refresh();
    }

    private void Start()
    {
        Subscribe();
        Refresh();
    }

    private void OnDisable()
    {
        if (subscribedGame != null)
            subscribedGame.VIPChanged -= Refresh;
        subscribedGame = null;
        if (modal != null) modal.SetActive(false);
    }

    private void OnDestroy()
    {
        foreach (Sprite sprite in portraits.Values)
            if (sprite != null) Destroy(sprite);
    }

    private void Subscribe()
    {
        if (game == null) game = FindFirstObjectByType<GameController>();
        if (game == null || subscribedGame == game) return;
        if (subscribedGame != null) subscribedGame.VIPChanged -= Refresh;
        subscribedGame = game;
        game.VIPChanged += Refresh;
    }

    private bool CanShow =>
        game != null && game.IsVIPAvailable &&
        (game.Phase == ResortPhase.AWAITING_WAVE || game.Phase == ResortPhase.WAVE_ACTIVE);

    public void Open()
    {
        if (!CanShow) return;
        Refresh();
        if (offers.Count == 0 && accepted.Count == 0) return;
        showingRequests = offers.Count == 0;
        modal.SetActive(true);
        FitPanel();
        Render();
    }

    public void Close() => modal.SetActive(false);

    private void SelectTab(bool requests)
    {
        showingRequests = requests;
        Render();
    }

    private void OnRectTransformDimensionsChange()
    {
        if (Application.isPlaying) FitPanel();
    }

    private void FitPanel()
    {
        if (panel == null || !(transform is RectTransform area)) return;
        Vector2 available = area.rect.size - Vector2.one * (Mathf.Max(0f, safeAreaMargin) * 2f);
        if (available.x <= 0f || available.y <= 0f) return;
        
        Vector2 minimum = Vector2.Max(Vector2.one, minPanelSize);
        Vector2 maximum = Vector2.Max(minimum, maxPanelSize);
        Vector2 size = new Vector2(
            Mathf.Clamp(available.x, minimum.x, maximum.x),
            Mathf.Clamp(available.y, minimum.y, maximum.y));
        if ((panel.sizeDelta - size).sqrMagnitude > 0.01f)
        {
            panel.sizeDelta = size;
            LayoutRebuilder.MarkLayoutForRebuild(panel);
        }

        float scale = Mathf.Min(1f, available.x / size.x, available.y / size.y);
        panel.localScale = Vector3.one * scale;
    }

    public void Refresh()
    {
        if (!enabled) return;
        offers.Clear();
        accepted.Clear();
        if (game != null && game.IsVIPAvailable)
        {
            offers.AddRange(game.GetAvailableVIPOffers());
            var seen = new HashSet<string>();
            foreach (VIPRequest request in game.GetVIPRequests())
            {
                VIPGuestDefinition guest = game.GetVIPGuestForRequest(request.requestId);
                if (guest != null && game.GetVIPOfferState(guest.id) == VIPOfferState.ACCEPTED &&
                    seen.Add(guest.id)) accepted.Add(guest);
            }
        }
        bool visible = CanShow && (offers.Count > 0 || accepted.Count > 0);
        openButton.gameObject.SetActive(visible);
        openLabel.text = offers.Count > 0 ? $"VIP ({offers.Count})" : "VIP";
        if (!visible)
        {
            Close();
            return;
        }

        // Preserve the selected guest across resource changes, or choose the first remaining guest.
        selectedOffer = KeepSelection(offers, selectedOffer);
        selectedGuest = KeepSelection(accepted, selectedGuest);
        if (modal.activeSelf) Render();
    }

    private static string KeepSelection(List<VIPGuestDefinition> list, string id) =>
        list.Any(item => item.id == id) ? id : list.Count > 0 ? list[0].id : null;

    private void MovePage(int direction)
    {
        List<VIPGuestDefinition> list = showingRequests ? accepted : offers;
        string selected = showingRequests ? selectedGuest : selectedOffer;
        int index = list.FindIndex(item => item.id == selected);
        int target = index + direction;
        if (target < 0 || target >= list.Count) return;
        if (showingRequests) selectedGuest = list[target].id;
        else selectedOffer = list[target].id;
        Render();
    }

    private void Render()
    {
        List<VIPGuestDefinition> list = showingRequests ? accepted : offers;
        string id = showingRequests ? selectedGuest : selectedOffer;
        int index = list.FindIndex(item => item.id == id);
        VIPGuestDefinition guest = index >= 0 ? list[index] : null;
        bool hasGuest = guest != null;

        offersTab.interactable = showingRequests;
        requestsTab.interactable = !showingRequests;
        previousButton.interactable = index > 0;
        nextButton.interactable = index >= 0 && index < list.Count - 1;
        pageLabel.text = hasGuest ? $"{index + 1} / {list.Count}" : "0 / 0";
        portrait.gameObject.SetActive(hasGuest);
        guestName.gameObject.SetActive(hasGuest);
        guestInfo.gameObject.SetActive(hasGuest);
        emptyText.gameObject.SetActive(!hasGuest);
        emptyText.text = showingRequests ? "No VIP visits accepted yet." : "No new VIP offers.";
        offerContent.SetActive(hasGuest && !showingRequests);
        requestContent.SetActive(hasGuest && showingRequests);
        shownRequests.Clear();
        if (!hasGuest) return;

        portrait.sprite = portraits.TryGetValue(guest.id, out Sprite sprite) ? sprite : null;
        portrait.enabled = portrait.sprite != null;
        guestName.text = guest.displayName;
        if (showingRequests) RenderRequests(guest);
        else RenderOffer(guest);
    }

    private void RenderOffer(VIPGuestDefinition guest)
    {
        guestInfo.text = "3 requests + 1 bonus\n";
        for (int i = 0; i < offerRows.Length; i++)
        {
            OfferRow row = offerRows[i];
            bool visible = i < guest.requests.Length;
            row.root.SetActive(visible);
            if (!visible) continue;
            VIPRequestDefinition definition = guest.requests[i];
            row.title.text = definition.isBonus ? "BONUS: " + definition.displayName : definition.displayName;
            row.conditions.text = FormatRequirements(definition);
        }
    }

    private void Decide(VIPOfferState decision)
    {
        if (!CanShow || showingRequests || selectedOffer == null) return;
        string id = selectedOffer;
        bool ok;
        string error;
        switch (decision)
        {
            case VIPOfferState.ACCEPTED: ok = game.TryAcceptVIPOffer(id, out error); break;
            case VIPOfferState.DEFERRED: ok = game.TryDeferVIPOffer(id, out error); break;
            default: ok = game.TryDeclineVIPOffer(id, out error); break;
        }
        if (!ok)
        {
            guestInfo.text = error;
            return;
        }
        if (decision == VIPOfferState.ACCEPTED)
        {
            showingRequests = true;
            selectedGuest = id;
            Refresh();
        }
        else Close();
    }

    private void RenderRequests(VIPGuestDefinition guest)
    {
        foreach (VIPRequestDefinition definition in guest.requests)
        {
            VIPRequest request = game.GetVIPRequests().FirstOrDefault(item => item.requestId == definition.id);
            if (request != null) shownRequests.Add(request);
        }
        int complete = shownRequests.Count(request => request.state == VIPRequestState.COMPLETED);
        guestInfo.text = $"{complete} / {shownRequests.Count} requests completed\n" +
            "Materials are required. Staff and buildings affect quality.";
        bool bonusUnlocked = shownRequests.Any(request => game.GetVIPRequestDefinition(request.requestId).isBonus);
        bonusHint.text = bonusUnlocked ? "Bonus request unlocked." : "Bonus unlocks after all 3 regular requests.";
        executionHint.gameObject.SetActive(RequestActionRequested == null);
        for (int i = 0; i < requestRows.Length; i++)
        {
            RequestRow row = requestRows[i];
            bool visible = i < shownRequests.Count;
            row.root.SetActive(visible);
            if (!visible) continue;
            VIPRequest request = shownRequests[i];
            VIPRequestDefinition definition = game.GetVIPRequestDefinition(request.requestId);
            row.title.text = (definition.isBonus ? "BONUS: " : "") + definition.displayName;
            row.status.text = request.state.ToString().Replace('_', ' ');
            row.status.color = StatusColor(request.state);
            row.conditions.text = FormatBoardConditions(request.state, definition, game.GetVIPRequestReadiness(request.requestId));

            bool hasAction = request.state != VIPRequestState.COMPLETED;
            row.action.gameObject.SetActive(hasAction);
            row.action.interactable = hasAction && RequestActionRequested != null;
            row.actionLabel.text = request.state == VIPRequestState.MISSING ? "FIX" :
                request.state == VIPRequestState.IN_PROGRESS ? "SPEED UP" : "START";
        }
    }

    private void RequestAction(int index)
    {
        if (!CanShow || !showingRequests || index >= shownRequests.Count) return;
        VIPRequest request = shownRequests[index];
        if (request.state != VIPRequestState.COMPLETED)
            RequestActionRequested?.Invoke(request.requestId, request.state);
    }

    private Color StatusColor(VIPRequestState state)
    {
        switch (state)
        {
            case VIPRequestState.MISSING: return missingColor;
            case VIPRequestState.READY: return readyColor;
            case VIPRequestState.IN_PROGRESS: return progressColor;
            default: return completedColor;
        }
    }
    
    public static string FormatRequirements(VIPRequestDefinition definition)
    {
        var parts = new List<string> { "Materials: " + definition.requiredMaterials };
        foreach (BuildingType manager in definition.GetRequiredManagers()) parts.Add(StaffCatalog.GetManagerName(manager));
        foreach (SpecialistType specialist in definition.GetRequiredSpecialists()) parts.Add(StaffCatalog.GetSpecialistName(specialist));
        foreach (BuildingType building in definition.GetRequiredBuildings()) parts.Add(building.ToString());
        if (definition.requiresSpa) parts.Add("Spa");
        return string.Join("  |  ", parts);
    }

    public static string FormatBoardConditions(VIPRequestState state, VIPRequestDefinition definition, VIPRequestReadiness readiness)
    {
        if (state == VIPRequestState.COMPLETED) return "Request completed";
        if (state == VIPRequestState.IN_PROGRESS) return "Service in progress";
        if (readiness == null) return "Requirements unavailable";
        string resources = $"Materials: {readiness.RequiredMaterials} required / {readiness.AvailableMaterials} available";
        if (!readiness.HasEnoughMaterials) resources += $" (missing {readiness.MissingMaterials})";
        var soft = new List<string>();
        foreach (BuildingType manager in definition.GetRequiredManagers())
            soft.Add(StaffCatalog.GetManagerName(manager) + (readiness.MissingManagers.Contains(manager) ? ": missing" : ": hired"));
        foreach (SpecialistType specialist in definition.GetRequiredSpecialists())
            soft.Add(StaffCatalog.GetSpecialistName(specialist) + (readiness.MissingSpecialists.Contains(specialist) ? ": missing" : ": hired"));
        foreach (BuildingType building in definition.GetRequiredBuildings())
            soft.Add(building + (readiness.MissingBuildings.Contains(building) ? ": missing" : ": owned"));
        if (definition.requiresSpa) soft.Add("Spa" + (readiness.MissingSpa ? ": missing" : ": owned"));
        return resources + "\n" + (soft.Count > 0 ? string.Join("  |  ", soft) : "No additional requirements");
    }

    private void CreatePortraits()
    {
        if (portraitSheet == null) return;
        string[] ids = { "travel_blogger", "wedding_couple", "investor", "influencer" };
        float[] cuts = { 0f, 505f / 1983f, 1010f / 1983f, 1480f / 1983f, 1f };
        int width = portraitSheet.width, height = portraitSheet.height;
        float bottom = Mathf.Round(height * 105f / 793f);
        float top = Mathf.Round(height * 731f / 793f);
        for (int i = 0; i < ids.Length; i++)
        {
            float left = Mathf.Round(width * cuts[i]);
            float right = Mathf.Round(width * cuts[i + 1]);
            Sprite sprite = Sprite.Create(portraitSheet, new Rect(left, bottom, right - left, top - bottom),
                new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            sprite.name = ids[i];
            portraits.Add(ids[i], sprite);
        }
    }
}
