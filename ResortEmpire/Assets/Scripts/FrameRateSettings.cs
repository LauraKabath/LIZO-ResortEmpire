using UnityEngine;

// Phones cap Unity at 30 FPS unless a target is set. 60 keeps camera panning and guests smooth
// and leaves room above the 30 FPS the game has to reach.
public static class FrameRateSettings
{
    public const int MobileTargetFrameRate = 60;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Apply()
    {
        if (Application.isMobilePlatform) Application.targetFrameRate = MobileTargetFrameRate;
    }
}
