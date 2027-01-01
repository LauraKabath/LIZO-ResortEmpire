using System;
using UnityEngine;

// Everything a reward can give. Do not reorder: the values are stored in the project assets.
public enum RewardType
{
    Energy,
    Coins,
    Materials,
    Gems,
    ResortValue,
    Reputation
}

// One reward: what the player gets and how much. Not tied to the rewarded video, so any other
// feature can use it too.
[Serializable]
public sealed class ResourceReward
{
    [SerializeField] private RewardType type = RewardType.Energy;
    [SerializeField, Min(1)] private int amount = 5;

    public RewardType Type => type;
    public int Amount => amount;

    public ResourceReward()
    {
    }

    public ResourceReward(RewardType type, int amount)
    {
        this.type = type;
        this.amount = amount;
    }

    // Adds the reward to the resort. "added" can be lower than the amount only for Energy, which stops
    // at its maximum. When it fails, nothing changes.
    public bool TryAddTo(ResortData data, int maxEnergy, out int added, out string error)
    {
        added = 0;
        if (data == null || amount < 1)
        {
            error = "Invalid reward.";
            return false;
        }

        try
        {
            int before;
            switch (type)
            {
                case RewardType.Energy:
                    before = data.energy;
                    // Never lowers Energy that is already above the maximum.
                    data.energy = Math.Min(checked(before + amount), Math.Max(maxEnergy, before));
                    added = data.energy - before;
                    break;
                case RewardType.Coins:
                    data.coins = checked(data.coins + amount);
                    added = amount;
                    break;
                case RewardType.Materials:
                    data.materials = checked(data.materials + amount);
                    added = amount;
                    break;
                case RewardType.Gems:
                    data.gems = checked(data.gems + amount);
                    added = amount;
                    break;
                case RewardType.ResortValue:
                    data.resortValue = checked(data.resortValue + amount);
                    added = amount;
                    break;
                case RewardType.Reputation:
                    data.reputation = checked(data.reputation + amount);
                    added = amount;
                    break;
                default:
                    error = "Unknown reward type.";
                    return false;
            }
        }
        catch (OverflowException)
        {
            error = "Reward exceeds the resource limit.";
            return false;
        }

        error = null;
        return true;
    }
}
