using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HGSoft.GunsawMobile
{
    public sealed class HGGunsawShaderKeepalive : ScriptableObject
    {
        public Shader[] shaders = new Shader[0];
    }

    public static class HGGunsawGraphicsRuntimeRecovery
    {
        private static bool hooked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (!hooked)
            {
                hooked = true;
                SceneManager.sceneLoaded += OnSceneLoaded;
            }

            Apply(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            Apply(scene);
        }

        private static void Apply(Scene scene)
        {
            try
            {
                HGGunsawShaderKeepalive keepalive = Resources.Load<HGGunsawShaderKeepalive>("HGGunsawShaderKeepalive");
                int keepaliveCount = keepalive != null && keepalive.shaders != null ? keepalive.shaders.Length : 0;

                Camera[] cameras = UnityEngine.Object.FindObjectsOfType<Camera>();
                SpriteRenderer[] sprites = UnityEngine.Object.FindObjectsOfType<SpriteRenderer>();

                int unsupported = 0;
                int repaired = 0;
                for (int i = 0; i < sprites.Length; i++)
                {
                    SpriteRenderer sr = sprites[i];
                    if (sr == null) continue;
                    Material mat = sr.sharedMaterial;
                    Shader shader = mat != null ? mat.shader : null;
                    if (shader == null || !shader.isSupported)
                    {
                        unsupported++;
                        if (RepairSpriteMaterial(sr)) repaired++;
                    }
                }

                bool cameraRecovered = RepairZeroMaskCamera(cameras);
                bool lightRecovered = EnsureFallbackGlobalLight2D(scene, sprites.Length);

                RenderPipelineAsset current = GraphicsSettings.currentRenderPipeline;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[HGSoft Gunsaw Graphics] Runtime recovery warning: " + ex);
            }
        }

        private static bool RepairSpriteMaterial(SpriteRenderer sr)
        {
            Shader fallback = FindFirstSupportedShader(new string[]
            {
                "Universal Render Pipeline/2D/Sprite-Unlit-Default",
                "Sprites/Default",
                "Universal Render Pipeline/Unlit"
            });
            if (fallback == null) return false;

            Material old = sr.sharedMaterial;
            Material replacement;
            if (old != null)
            {
                replacement = new Material(old);
                replacement.shader = fallback;
            }
            else
            {
                replacement = new Material(fallback);
            }
            replacement.name = "HG_RuntimeFallback_" + sr.name;
            sr.material = replacement;
            return true;
        }

        private static Shader FindFirstSupportedShader(string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                Shader s = Shader.Find(names[i]);
                if (s != null && s.isSupported) return s;
            }
            return null;
        }

        private static bool RepairZeroMaskCamera(Camera[] cameras)
        {
            if (cameras == null || cameras.Length == 0) return false;
            bool anyVisibleMask = false;
            for (int i = 0; i < cameras.Length; i++)
            {
                if (cameras[i] != null && cameras[i].enabled && cameras[i].cullingMask != 0)
                {
                    anyVisibleMask = true;
                    break;
                }
            }
            if (anyVisibleMask) return false;

            Camera target = Camera.main;
            if (target == null)
            {
                for (int i = 0; i < cameras.Length; i++)
                {
                    if (cameras[i] != null && cameras[i].enabled)
                    {
                        target = cameras[i];
                        break;
                    }
                }
            }
            if (target == null) return false;
            target.cullingMask = -1;
            return true;
        }

        private static bool EnsureFallbackGlobalLight2D(Scene scene, int spriteCount)
        {
            if (spriteCount == 0) return false;

            Type lightType = FindType("UnityEngine.Rendering.Universal.Light2D");
            if (lightType == null) return false;

            UnityEngine.Object[] all = Resources.FindObjectsOfTypeAll(lightType);
            for (int i = 0; i < all.Length; i++)
            {
                Component c = all[i] as Component;
                if (c == null || c.gameObject == null) continue;
                if (!c.gameObject.scene.IsValid() || !c.gameObject.scene.isLoaded) continue;
                Behaviour b = c as Behaviour;
                if (b == null || b.enabled)
                    return false;
            }

            GameObject go = new GameObject("HG Graphics Fallback Global Light 2D");
            SceneManager.MoveGameObjectToScene(go, scene);
            Component light = go.AddComponent(lightType);

            PropertyInfo lightTypeProp = lightType.GetProperty("lightType", BindingFlags.Instance | BindingFlags.Public);
            if (lightTypeProp != null && lightTypeProp.PropertyType.IsEnum)
            {
                try
                {
                    object global = Enum.Parse(lightTypeProp.PropertyType, "Global");
                    lightTypeProp.SetValue(light, global, null);
                }
                catch { }
            }

            PropertyInfo intensity = lightType.GetProperty("intensity", BindingFlags.Instance | BindingFlags.Public);
            if (intensity != null && intensity.CanWrite)
            {
                try { intensity.SetValue(light, 0.85f, null); } catch { }
            }

            PropertyInfo color = lightType.GetProperty("color", BindingFlags.Instance | BindingFlags.Public);
            if (color != null && color.CanWrite)
            {
                try { color.SetValue(light, Color.white, null); } catch { }
            }

            Debug.LogWarning("[HGSoft Gunsaw Graphics] No active Light2D was found. Added a temporary Global Light2D fallback so lit sprites are visible.");
            return true;
        }

        private static Type FindType(string fullName)
        {
            Type direct = Type.GetType(fullName + ", Unity.RenderPipelines.Universal.Runtime");
            if (direct != null) return direct;

            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                try
                {
                    Type t = assemblies[i].GetType(fullName, false);
                    if (t != null) return t;
                }
                catch { }
            }
            return null;
        }
    }
}
