using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class StaffPanelUI : MonoBehaviour
{
    public enum Section { Managers, Specialists, Workers }

    public event Action<int> ManagerActionRequested;
    public event Action<int> SpecialistActionRequested;

    private Transform panelRoot;
    private GameObject managersContent;
    private GameObject workersContent;
    private Button workersTab;
    private GameObject specialistsContent;
    private Button managersTab;
    private Button specialistsTab;
    private Button[] managerActions;
    private GameObject[] managerCards;
    private Button previousManagerPage, nextManagerPage;
    private TMP_Text managerPageText;
    private readonly string[] storedManagerNames = new string[5];
    private readonly string[] storedManagerStatuses = new string[5];
    private readonly string[] storedManagerDetails = new string[5];
    private readonly bool[] storedManagerCanAssign = new bool[5];
    private int managerPage;
    private Button[] specialistActions;
    private TMP_Text[] managerNames, managerStatuses, managerDetails;
    private TMP_Text[] specialistNames, specialistStatuses, specialistDetails;
    private Section currentSection = Section.Workers;
    private bool initialized;
    
    private static readonly string[] defaultManagerNames =
    {
        "RECEPTIONIST",
        "CHEF",
        "BARTENDER",
        "LIFEGUARD",
        "BELLHOP"
    };

    private void Awake() => Initialize();

    private void OnEnable()
    {
        Initialize();
        FitPanelToAvailableArea();
    }

    private void OnRectTransformDimensionsChange()
    {
        if (Application.isPlaying) FitPanelToAvailableArea();
    }

    private void FitPanelToAvailableArea()
    {
        RectTransform root = transform.Find("PanelRoot") as RectTransform;
        RectTransform container = transform as RectTransform;
        if (root == null || container == null) return;
        
        Vector2 availableSize = container.rect.size - new Vector2(32f, 32f);
        Vector2 panelSize = root.rect.size;
        if (availableSize.x <= 0f || availableSize.y <= 0f ||
            panelSize.x <= 0f || panelSize.y <= 0f) return;

        float scale = Mathf.Min(1f, availableSize.x / panelSize.x, availableSize.y / panelSize.y);
        root.localScale = Vector3.one * scale;
    }

    private void Initialize()
    {
        if (initialized) return;
        panelRoot = transform.Find("PanelRoot");
        if (panelRoot == null)
        {
            Debug.LogError("StaffPanelUI: PanelRoot not found.", this);
            return;
        }
        var close = FindButton(panelRoot, "CloseButton");
        managersTab = FindButton(FindChild(panelRoot, "StaffTabsRow"), "ManagersTabButton");
        specialistsTab = FindButton(FindChild(panelRoot, "StaffTabsRow"), "SpecialistsTabButton");
        workersTab = FindButton(FindChild(panelRoot, "StaffTabsRow"), "WorkersTabButton");
        workersContent = FindChild(panelRoot, "WorkersContent")?.gameObject;
        var managerTransform = FindChild(panelRoot, "ManagersContent");
        var specialistTransform = FindChild(panelRoot, "SpecialistsContent");
        if (workersTab == null || workersContent == null || close == null || managersTab == null || specialistsTab == null || managerTransform == null || specialistTransform == null)
        {
            Debug.LogError("StaffPanelUI: Required panel elements are missing.", this);
            return;
        }
        managersContent = managerTransform.gameObject;
        specialistsContent = specialistTransform.gameObject;
        managerActions = new Button[3];
        managerCards = new GameObject[3];
        specialistActions = new Button[2];
        previousManagerPage = FindButton(managerTransform, "ManagerPreviousPage");
        nextManagerPage = FindButton(managerTransform, "ManagerNextPage");
        managerPageText = FindText(managerTransform, "ManagerPageText");
        if (previousManagerPage == null || nextManagerPage == null || managerPageText == null)
        { Debug.LogError("StaffPanelUI: Manager page controls missing.", this); return; }
        managerNames = new TMP_Text[3]; managerStatuses = new TMP_Text[3]; managerDetails = new TMP_Text[3];
        specialistNames = new TMP_Text[2]; specialistStatuses = new TMP_Text[2]; specialistDetails = new TMP_Text[2];
        for (int i = 0; i < 3; i++)
        {
            var card = FindChild(managerTransform, "ManagerCard" + i);
            if (card == null) { Debug.LogError("StaffPanelUI: Manager card missing: " + i, this); return; }
            managerCards[i] = card.gameObject;
            managerNames[i] = FindText(card, "ManagerName" + i);
            managerStatuses[i] = FindText(card, "ManagerStatus" + i);
            managerDetails[i] = FindText(card, "ManagerDetails" + i);
            managerActions[i] = FindButton(card, "ManagerAction" + i);
            if (managerNames[i] == null || managerStatuses[i] == null || managerDetails[i] == null || managerActions[i] == null)
            { Debug.LogError("StaffPanelUI: Incomplete Manager card " + i, this); return; }
        }
        for (int i = 0; i < 2; i++)
        {
            var card = FindChild(specialistTransform, "SpecialistCard" + i);
            if (card == null) { Debug.LogError("StaffPanelUI: Specialist card missing: " + i, this); return; }
            specialistNames[i] = FindText(card, "SpecialistName" + i);
            specialistStatuses[i] = FindText(card, "SpecialistStatus" + i);
            specialistDetails[i] = FindText(card, "SpecialistDetails" + i);
            specialistActions[i] = FindButton(card, "SpecialistAction" + i);
            if (specialistNames[i] == null || specialistStatuses[i] == null || specialistDetails[i] == null || specialistActions[i] == null)
            { Debug.LogError("StaffPanelUI: Incomplete Specialist card " + i, this); return; }
        }
        close.onClick.AddListener(Close);
        previousManagerPage.onClick.AddListener(() => SetManagerPage(managerPage - 1));
        nextManagerPage.onClick.AddListener(() => SetManagerPage(managerPage + 1));
        workersTab.onClick.AddListener(ShowWorkers);
        managersTab.onClick.AddListener(ShowManagers);
        specialistsTab.onClick.AddListener(ShowSpecialists);
        for (int i = 0; i < managerActions.Length; i++)
        {
            int index = i;
            managerActions[i].onClick.AddListener(() => ManagerActionRequested?.Invoke(managerPage * 3 + index));
            managerActions[i].interactable = false;
        }
        for (int i = 0; i < specialistActions.Length; i++)
        {
            int index = i;
            specialistActions[i].onClick.AddListener(() => SpecialistActionRequested?.Invoke(index));
            specialistActions[i].interactable = false;
        }
        initialized = true;
        RefreshManagerPage();
        SetSection(currentSection);
    }
    
    private static Transform FindChild(Transform parent, string name)
    {
        if (parent == null) return null;

        Transform direct = parent.Find(name);
        if (direct != null) return direct;

        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
            if (child != parent && child.name == name) return child;

        return null;
    }

    private static Button FindButton(Transform parent, string name) =>
        FindChild(parent, name)?.GetComponent<Button>();

    private static TMP_Text FindText(Transform parent, string name) =>
        FindChild(parent, name)?.GetComponent<TMP_Text>();

    public void Open() => OpenWorkers();
    public void OpenWorkers() { gameObject.SetActive(true); Initialize(); SetSection(Section.Workers); }
    public void OpenManagers() { gameObject.SetActive(true); Initialize(); SetSection(Section.Managers); }
    public void OpenSpecialists() { gameObject.SetActive(true); Initialize(); SetSection(Section.Specialists); }
    public void Close() => gameObject.SetActive(false);
    public void ShowWorkers() => SetSection(Section.Workers);
    public void ShowManagers() => SetSection(Section.Managers);
    public void ShowSpecialists() => SetSection(Section.Specialists);

    private void SetSection(Section section)
    {
        currentSection = section;
        if (!initialized) return;
        workersContent.SetActive(section == Section.Workers);
        workersTab.interactable = section != Section.Workers;
        managersContent.SetActive(section == Section.Managers);
        specialistsContent.SetActive(section == Section.Specialists);
        managersTab.interactable = section != Section.Managers;
        specialistsTab.interactable = section != Section.Specialists;
    }

    private void SetManagerPage(int page)
    {
        managerPage = Mathf.Clamp(page, 0, 1);
        if (initialized) RefreshManagerPage();
    }

    private void RefreshManagerPage()
    {
        if (!initialized) return;
        managerPageText.text = (managerPage + 1) + " / 2";
        previousManagerPage.interactable = managerPage > 0;
        nextManagerPage.interactable = managerPage < 1;
        for (int slot = 0; slot < 3; slot++)
        {
            int index = managerPage * 3 + slot;
            bool visible = index < 5;
            managerCards[slot].SetActive(visible);
            if (!visible) continue;
            managerNames[slot].text = storedManagerNames[index] ?? defaultManagerNames[index];
            managerStatuses[slot].text = storedManagerStatuses[index] ?? "NOT HIRED";
            managerDetails[slot].text = storedManagerDetails[index] ?? "PRICE: 800 Coins";
            managerActions[slot].interactable = storedManagerCanAssign[index];
        }
    }

    public void SetManager(int index, string displayName, string status, string details, bool canAssign)
    {
        Initialize(); if (!initialized || index < 0 || index >= 5) return;
        storedManagerNames[index] = displayName;
        storedManagerStatuses[index] = status;
        storedManagerDetails[index] = details;
        storedManagerCanAssign[index] = canAssign;
        RefreshManagerPage();
    }

    public void SetSpecialist(int index, string status, string details, bool canSelect)
    {
        Initialize(); if (!initialized || index < 0 || index >= specialistActions.Length) return;
        specialistStatuses[index].text = status ?? "";
        specialistDetails[index].text = details ?? "";
        specialistActions[index].interactable = canSelect;
    }
}
