using System;
using System.Collections.Generic;
using UnityEngine;

// Everything on the Reputation line, and the Reputation that unlocks each building.
// To add a milestone, add an element to the list in Assets/Resources/ReputationMilestones.
// The order in the list does not matter; the line sorts it by Reputation.
[CreateAssetMenu(fileName = "ReputationMilestones", menuName = "Resort Empire/Reputation Milestones")]
public sealed class ReputationMilestones : ScriptableObject
{
    [Serializable]
    public sealed class Milestone
    {
        public string title;
        [Min(0)] public int requiredReputation;
        public Sprite icon;
        [Tooltip("On: reaching this milestone makes the building below available to buy.")]
        public bool unlocksBuilding;
        public BuildingType building;
    }

    [SerializeField] private List<Milestone> milestones = new List<Milestone>();
    [Tooltip("Shows a locked ? after the last milestone.")]
    [SerializeField] private bool showTeaser = true;

    public bool ShowTeaser => showTeaser;

    public List<Milestone> GetSorted()
    {
        var sorted = new List<Milestone>(milestones);
        sorted.Sort((a, b) => a.requiredReputation.CompareTo(b.requiredReputation));
        return sorted;
    }

    // False when no milestone unlocks the building.
    public bool TryGetRequiredReputation(BuildingType building, out int requiredReputation)
    {
        Milestone milestone = milestones.Find(item => item.unlocksBuilding && item.building == building);
        requiredReputation = milestone != null ? milestone.requiredReputation : 0;
        return milestone != null;
    }

    // Where the unlock animation starts: the Reputation before the last gain. After loading a save
    // that value is unknown, so it starts at the milestone before the unlocked one.
    public static int GetUnlockStart(IReadOnlyList<Milestone> sorted, int beforeGain, int unlockedAt)
    {
        if (beforeGain < unlockedAt) return beforeGain;
        int start = 0;
        foreach (Milestone milestone in sorted)
            if (milestone.requiredReputation < unlockedAt) start = milestone.requiredReputation;
        return start;
    }

    // Where a Reputation value sits on the line: 0 = its start, 1 = first milestone, 2 = second...
    // Every step is equally long, so close milestones never overlap.
    public static float GetLinePosition(IReadOnlyList<Milestone> sorted, float reputation)
    {
        int previous = 0;
        for (int index = 0; index < sorted.Count; index++)
        {
            int next = sorted[index].requiredReputation;
            if (reputation < next)
                return index + (Math.Max(reputation, previous) - previous) / (next - previous);
            previous = next;
        }
        return sorted.Count;
    }
}
