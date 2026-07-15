using UnityEngine;

namespace PaddleCoop.Boot
{
    /// <summary>
    /// The project's sole composition root. Do not bake content into scenes;
    /// create every runtime object here instead.
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        private const int TargetFrameRate = 60;
        private const int VSyncCount = 0;

        [SerializeField] private float cameraOrthographicSize = 5f;
        [SerializeField] private Color cameraBackgroundColor = new(0.19215687f, 0.3019608f, 0.4745098f, 1f);
        [SerializeField] private Vector3 cameraPosition = new(0f, 0f, -10f);

        private void Awake()
        {
            // Disable vSync first: otherwise macOS ignores targetFrameRate and follows
            // the display refresh rate (for example, 120 Hz on a ProMotion display).
            QualitySettings.vSyncCount = VSyncCount;
            Application.targetFrameRate = TargetFrameRate;

            CreateCamera();
            // TODO(T-003): spawn vehicle

            Debug.LogFormat(
                "[BOOT] GameBootstrap initialized (targetFrameRate={0}, vSync={1})",
                Application.targetFrameRate,
                QualitySettings.vSyncCount);
        }

        private Camera CreateCamera()
        {
            var cameraObject = new GameObject("MainCamera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.position = cameraPosition;

            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = cameraOrthographicSize;
            camera.backgroundColor = cameraBackgroundColor;

            return camera;
        }
    }
}
