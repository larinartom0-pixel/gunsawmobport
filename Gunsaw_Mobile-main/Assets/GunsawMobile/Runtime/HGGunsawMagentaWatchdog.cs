using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HGSoft.GunsawMobile
{
    public sealed class HGGunsawMagentaWatchdog : MonoBehaviour
    {
        private const string PrefKey = "hg_gfx_safe_level";
        public static int SafeLevel { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            if (!Application.isMobilePlatform) return;
            SafeLevel = PlayerPrefs.GetInt(PrefKey, 0);
            var go = new GameObject("HG Magenta Watchdog");
            DontDestroyOnLoad(go);
            go.AddComponent<HGGunsawMagentaWatchdog>();
            if (SafeLevel > 0) {}
        }

        private void Awake()
        {
            SceneManager.sceneLoaded += (s, m) => StartCoroutine(CheckScene(s));
        }

        private IEnumerator CheckScene(Scene scene)
        {
            ApplyLevel(SafeLevel);
            for (int attempt = 0; attempt < 3; attempt++)
            {
                for (int i = 0; i < 4; i++) yield return null;
                yield return new WaitForEndOfFrame();
                float magenta = MagentaFraction();
                if (magenta < 0.25f) yield break;

                if (SafeLevel >= 2)
                {
                    Debug.LogWarning("[HG Gunsaw Magenta Watchdog] " + scene.name + ": still " +
                                     Mathf.RoundToInt(magenta * 100f) + "% magenta at safe level 2");
                    yield break;
                }
                SafeLevel++;
                PlayerPrefs.SetInt(PrefKey, SafeLevel);
                PlayerPrefs.Save();
                Debug.LogWarning("[HG Gunsaw Magenta Watchdog] " + scene.name + ": " +
                                 Mathf.RoundToInt(magenta * 100f) + "% magenta on " + SystemInfo.graphicsDeviceName +
                                 " (" + SystemInfo.graphicsDeviceVersion + ") -> safe level " + SafeLevel);
                ApplyLevel(SafeLevel);
            }
        }

        private static float MagentaFraction()
        {
            Texture2D shot = null;
            try
            {
                shot = ScreenCapture.CaptureScreenshotAsTexture();
                if (shot == null) return 0f;
                int w = shot.width, h = shot.height, hits = 0, total = 0;
                for (int y = 0; y < 16; y++)
                    for (int x = 0; x < 16; x++)
                    {
                        Color c = shot.GetPixel((x * 2 + 1) * w / 32, (y * 2 + 1) * h / 32);
                        total++;
                        if (c.r > 0.85f && c.b > 0.85f && c.g < 0.2f) hits++;
                    }
                return total > 0 ? (float)hits / total : 0f;
            }
            catch
            {
                return 0f;
            }
            finally
            {
                if (shot != null) Destroy(shot);
            }
        }

        private static Shader unlit;

        private static void ApplyLevel(int level)
        {
            if (level <= 0) return;
            foreach (Camera cam in Camera.allCameras)
            {
                var data = cam.GetComponent<UniversalAdditionalCameraData>();
                if (data != null) data.renderPostProcessing = false;
            }
            if (level < 2) return;
            if (unlit == null) unlit = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default") ?? Shader.Find("Sprites/Default");
            if (unlit == null) return;
            foreach (SpriteRenderer sr in FindObjectsOfType<SpriteRenderer>())
            {
                Material m = sr.sharedMaterial;
                if (m == null || m.shader == null || m.shader == unlit) continue;
                string n = m.shader.name;
                if (n == "Shader Graphs/JPSpliteLit" || n == "Universal Render Pipeline/2D/Sprite-Lit-Default")
                    m.shader = unlit;
            }
        }
    }
}
