using System.Collections.Generic;
using UnityEngine;

// Shows one icon on a building for every Worker assigned to it.
// Extra icons overlap the first one at the same height, to cover as little of the screen as possible.
public sealed class BuildingWorkerIcon : MonoBehaviour
{
    [SerializeField] private GameController gameController;
    [SerializeField] private BuildingType buildingType;
    [SerializeField] private GameObject icon;
    [Tooltip("How far each extra icon is moved sideways, as a part of the icon's width.")]
    [SerializeField, Range(0f, 1f)] private float extraIconShift = 1f / 3f;

    private readonly List<GameObject> icons = new List<GameObject>();
    private WorkerRoster roster;

    private void Awake()
    {
        if (icon == null) return;
        icon.SetActive(false);
        icons.Add(icon);
        while (icons.Count < BuildingDefinition.MaxWorkerSlots) icons.Add(CreateExtraIcon(icons.Count));
    }

    // Copied from the icon placed in the scene, so size and position are still set only there.
    private GameObject CreateExtraIcon(int index)
    {
        GameObject extra = Instantiate(icon, icon.transform.parent);
        extra.name = $"{icon.name.Trim()} {index + 1}";

        SpriteRenderer spriteRenderer = extra.GetComponent<SpriteRenderer>();
        if (spriteRenderer == null || spriteRenderer.sprite == null) return extra;

        // Away from the building: icons on its left side grow to the left.
        float width = spriteRenderer.sprite.bounds.size.x * Mathf.Abs(icon.transform.localScale.x);
        Vector3 position = icon.transform.localPosition;
        float direction = Mathf.Sign(position.x);
        position.x += direction * width * extraIconShift * index;
        extra.transform.localPosition = position;
        spriteRenderer.sortingOrder += index;
        return extra;
    }

    private void Update()
    {
        // GameController creates the roster in Start(), same as in the panel.
        if (roster == null) Connect();
    }

    private void OnDisable()
    {
        if (roster != null) roster.Changed -= Refresh;
        roster = null;
    }

    private void Connect()
    {
        if (gameController == null || !gameController.IsInitialized || gameController.Workers == null)
            return;
        roster = gameController.Workers;
        roster.Changed += Refresh;
        Refresh();
    }

    private void Refresh()
    {
        int workers = roster.GetOccupiedSlots(buildingType);
        for (int index = 0; index < icons.Count; index++)
            icons[index].SetActive(index < workers);
    }
}