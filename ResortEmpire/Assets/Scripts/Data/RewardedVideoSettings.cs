using System;
using System.Collections.Generic;
using UnityEngine;

// Settings of the rewarded video. Edit them in Assets/Resources/RewardedVideoSettings.
[CreateAssetMenu(fileName = "RewardedVideoSettings", menuName = "Resort Empire/Rewarded Video Settings")]
public sealed class RewardedVideoSettings : ScriptableObject
{
    // How one reward type looks on the reward screen.
    [Serializable]
    public sealed class RewardLook
    {
        public RewardType type;
        public string displayName;
        public Sprite icon;
        public Color color = Color.black;
    }

    [Tooltip("Offered on the BOOST buttons when the player has too little Energy for a boost.")]
    [SerializeField] private ResourceReward boostReward = new ResourceReward(RewardType.Energy, 5);

    [Header("Demo video")]
    [Tooltip("How long the simulated loading takes.")]
    [SerializeField, Min(0f)] private float loadingSeconds = 1f;
    [Tooltip("How long the simulated video plays.")]
    [SerializeField, Min(0.5f)] private float videoSeconds = 5f;
    [Tooltip("Load Fails and Display Fails show the player an error and give no reward. Keep Works for the game.")]
    [SerializeField] private DemoAdResult simulatedResult = DemoAdResult.Works;

    [Header("Screen")]
    [SerializeField] private RewardedAdUI screenPrefab;
    [SerializeField] private List<RewardLook> rewardLooks = new List<RewardLook>();

    public ResourceReward BoostReward => boostReward;
    public float VideoSeconds => videoSeconds;
    public float LoadingSeconds => loadingSeconds;
    public DemoAdResult SimulatedResult => simulatedResult;
    public RewardedAdUI ScreenPrefab => screenPrefab;

    // Null when the type has no look yet; the screen then shows the type's name without an icon.
    public RewardLook GetLook(RewardType type) => rewardLooks.Find(look => look.type == type);
}
