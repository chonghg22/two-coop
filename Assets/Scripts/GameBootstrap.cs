using UnityEngine;

public sealed class GameBootstrap : MonoBehaviour
{
    private const int TargetFrameRate = 60;
    private const int VSyncCount = 0;

    private void Awake()
    {
        // Disable vSync first: otherwise macOS ignores targetFrameRate and follows
        // the display refresh rate (for example, 120 Hz on a ProMotion display).
        QualitySettings.vSyncCount = VSyncCount;
        Application.targetFrameRate = TargetFrameRate;

        Debug.LogFormat(
            "[BOOT] GameBootstrap initialized (targetFrameRate={0}, vSync={1})",
            Application.targetFrameRate,
            QualitySettings.vSyncCount);
    }
}
