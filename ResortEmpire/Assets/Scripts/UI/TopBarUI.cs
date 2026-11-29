using TMPro;
using UnityEngine;

// Displays resort resources without modifying gameplay data.
[DisallowMultipleComponent]
public sealed class TopBarUI : MonoBehaviour
{
    [Header("Data source")]
    [SerializeField] private GameController gameController;

    [Header("TopBar value labels")]
    [SerializeField] private TMP_Text coinsValue;
    [SerializeField] private TMP_Text energyValue;
    [SerializeField] private TMP_Text resortValueValue;
    [SerializeField] private TMP_Text reputationValue;
    [SerializeField] private TMP_Text gemsValue;
    [SerializeField] private TMP_Text materialsValue;

    [Header("Formats")]
    [SerializeField] private string energyFormat = "{0}/{1}";

    private ResortData lastData;
    private bool hasSnapshot;
    private int lastCoins;
    private int lastEnergy;
    private int lastResortValue;
    private int lastReputation;
    private int lastGems;
    private int lastMaterials;
    private int lastMaxEnergy;

    private void Awake()
    {
        if (gameController == null)
            Debug.LogWarning("TopBarUI: Assign GameController in the Inspector.", this);
    }

    private void OnEnable()
    {
        hasSnapshot = false;
    }

    private void LateUpdate()
    {
        // GameController creates its ResortData in Start().
        // LateUpdate allows initialization to finish before the first UI refresh.
        if (gameController == null || !gameController.IsInitialized)
            return;

        ResortData data = gameController.Data;
        if (data == null)
            return;

        bool newData = !ReferenceEquals(lastData, data);

        RefreshIfChanged(coinsValue, data.coins, ref lastCoins, newData);
        RefreshEnergy(data.energy, gameController.MaxEnergy, newData);
        RefreshIfChanged(resortValueValue, data.resortValue, ref lastResortValue, newData);
        RefreshIfChanged(reputationValue, data.reputation, ref lastReputation, newData);
        RefreshIfChanged(gemsValue, data.gems, ref lastGems, newData);
        RefreshIfChanged(materialsValue, data.materials, ref lastMaterials, newData);

        lastData = data;
        hasSnapshot = true;
    }

    private void RefreshEnergy(int value, int max, bool newData)
    {
        if (energyValue != null &&
            (!hasSnapshot || newData || value != lastEnergy || max != lastMaxEnergy))
            energyValue.text = string.Format(energyFormat, value, max);

        lastEnergy = value;
        lastMaxEnergy = max;
    }

    private void RefreshIfChanged(TMP_Text label, int value, ref int previous, bool newData)
    {
        if (label != null && (!hasSnapshot || newData || value != previous))
            label.text = value.ToString();

        previous = value;
    }

}
