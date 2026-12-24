using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HGSoft.GunsawMobile
{
    public static class HGGunsawMobileGraphicsGuard
    {
        private static readonly string[] PostShaders =
        {
            "Hidden/Universal Render Pipeline/UberPost",
            "Hidden/Universal Render Pipeline/FinalPost",
            "Hidden/Universal Render Pipeline/Blit",
            "Hidden/Universal Render Pipeline/LutBuilderLdr",
            "Hidden/Universal Render Pipeline/Bloom",
        };

        private static readonly string[] LightShaders =
        {
            "Hidden/Light2D-Point",
            "Hidden/Light2D-Shape",
            "Hidden/Light2d-Point-Volumetric",
            "Hidden/Light2D-Shape-Volumetric",
            "Shader Graphs/JPSpliteLit",
            "Universal Render Pipeline/2D/Sprite-Lit-Default",
        };

        public static bool PostSupported { get; private set; } = true;
        public static bool LightsSupported { get; private set; } = true;
        public static string Report { get; private set; } = "";

        private static bool checkedGpu;
        private static Shader unlit;

        private static bool IsMobile =>
            Application.isMobilePlatform ||
            SystemInfo.graphicsDeviceType == GraphicsDeviceType.OpenGLES3 ||
            SystemInfo.graphicsDeviceType == GraphicsDeviceType.OpenGLES2;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (!IsMobile) return;
            CheckGpu();
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void CheckGpu()
        {
            if (checkedGpu) return;
            checkedGpu = true;
            var sb = new StringBuilder();
            sb.Append("GPU=").Append(SystemInfo.graphicsDeviceName)
              .Append(" API=").Append(SystemInfo.graphicsDeviceType)
              .Append(" (").Append(SystemInfo.graphicsDeviceVersion).Append(')')
              .Append(" shaderLevel=").Append(SystemInfo.graphicsShaderLevel);
            PostSupported = AllSupported(PostShaders, sb, "post");
            LightsSupported = AllSupported(LightShaders, sb, "light2d");
            sb.Append(" => post=").Append(PostSupported ? "on" : "OFF")
              .Append(" lights=").Append(LightsSupported ? "on" : "UNLIT FALLBACK")
              .Append(" dof=off");
            Report = sb.ToString();
        }

        private static bool AllSupported(string[] names, StringBuilder sb, string group)
        {
            bool ok = true;
            foreach (string n in names)
            {
                Shader s = Shader.Find(n);
                if (s == null) continue;
                if (!s.isSupported)
                {
                    ok = false;
                    sb.Append(" [unsupported ").Append(group).Append(": ").Append(n).Append(']');
                }
            }
            return ok;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            Apply(scene);
        }

        private static void Apply(Scene scene)
        {
            int cams = 0, vols = 0, mats = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Camera cam in root.GetComponentsInChildren<Camera>(true))
                {
                    var data = cam.GetComponent<UniversalAdditionalCameraData>();
                    if (data != null && !PostSupported && data.renderPostProcessing)
                    {
                        data.renderPostProcessing = false;
                        cams++;
                    }
                }
                foreach (Volume v in root.GetComponentsInChildren<Volume>(true))
                {
                    VolumeProfile p = v.sharedProfile;
                    DepthOfField dof;
                    if (p != null && p.TryGet(out dof) && dof.active) { dof.active = false; vols++; }
                    MotionBlur mb;
                    if (p != null && p.TryGet(out mb) && mb.active) { mb.active = false; vols++; }
                }
                if (!LightsSupported)
                {
                    foreach (SpriteRenderer sr in root.GetComponentsInChildren<SpriteRenderer>(true))
                        if (ToUnlit(sr)) mats++;
                }
            }
            if (cams + vols + mats > 0)
                {}
        }

        private static readonly Dictionary<Material, Material> UnlitCopies = new Dictionary<Material, Material>();

        private static bool ToUnlit(SpriteRenderer sr)
        {
            Material m = sr != null ? sr.sharedMaterial : null;
            if (m == null || m.shader == null || m.shader.isSupported && m.shader.name != "Shader Graphs/JPSpliteLit" &&
                m.shader.name != "Universal Render Pipeline/2D/Sprite-Lit-Default") return false;
            if (unlit == null) unlit = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default") ?? Shader.Find("Sprites/Default");
            if (unlit == null) return false;
            Material copy;
            if (!UnlitCopies.TryGetValue(m, out copy) || copy == null)
            {
                copy = new Material(m) { shader = unlit, name = m.name + " (HG unlit)" };
                UnlitCopies[m] = copy;
            }
            sr.sharedMaterial = copy;
            return true;
        }
    }
}
