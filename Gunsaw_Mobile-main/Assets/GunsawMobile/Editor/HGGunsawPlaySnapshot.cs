#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HGSoft.GunsawMobile.Editor
{
    [InitializeOnLoad]
    public static class HGGunsawPlaySnapshot
    {
        private const string KeyScene = "HG.PlaySnapshot.Scene";
        private const string KeySeconds = "HG.PlaySnapshot.Seconds";
        private const string KeyActive = "HG.PlaySnapshot.Active";
        private static double startTime = -1;
        private static bool debugPuppets;
        private static bool spawned;

        static HGGunsawPlaySnapshot()
        {
            if (SessionState.GetBool(KeyActive, false))
                EditorApplication.update += Tick;
        }

        public static void Run()
        {
            string scene = Arg("-hgScene", "campaign3");
            string seconds = Arg("-hgSeconds", "4");
            SessionState.SetString(KeyScene, scene);
            SessionState.SetString(KeySeconds, seconds);
            SessionState.SetBool(KeyActive, true);
            string lang = Arg("-hgLang", "");
            if (lang.Length > 0) { PlayerPrefs.SetString(GunsawLocalizationRuntime.LanguagePref, lang); PlayerPrefs.Save(); }
            string ch = Arg("-hgChar", "");
            if (!string.IsNullOrEmpty(ch)) { PlayerPrefs.SetString("charPrefab", ch); PlayerPrefs.Save(); }
            EditorSceneManager.OpenScene("Assets/Resources/Scenes/" + scene + ".unity", OpenSceneMode.Single);
            EditorApplication.update += Tick;
            EditorApplication.isPlaying = true;
        }

        private static string Arg(string name, string fallback)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return fallback;
        }

        private static bool openedMp;

        private static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            if (startTime < 0) startTime = EditorApplication.timeSinceStartup;
            double wait = double.Parse(SessionState.GetString(KeySeconds, "4"));
            if (!debugPuppets && Array.IndexOf(Environment.GetCommandLineArgs(), "-hgPlazaDebug") >= 0 &&
                EditorApplication.timeSinceStartup - startTime >= wait * 0.5)
            {
                debugPuppets = true;
                HGPlazaLink.DebugSpawnRestPuppets();
            }
            if (!openedMp && Array.IndexOf(Environment.GetCommandLineArgs(), "-hgOpenMP") >= 0 &&
                EditorApplication.timeSinceStartup - startTime >= wait * 0.4)
            {
                openedMp = true;
                Application.logMessageReceived += (msg, stack, type) =>
                {
                    if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                        {}
                };
                Type pluginType = Type.GetType("GunsawMultiplayerPlugin, GunsawMultiplayer", false);
                var plugin = pluginType != null ? UnityEngine.Object.FindObjectOfType(pluginType) : null;
                var field = pluginType?.GetField("visible", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                if (plugin != null && field != null) field.SetValue(plugin, true);
            }
            string spawn = Arg("-hgSpawn", "");
            if (!spawned && spawn.Length > 0 && EditorApplication.timeSinceStartup - startTime >= wait - 0.3)
            {
                spawned = true;
                Vector3 at = PlayerScript.player != null && PlayerScript.player.bodyScript != null
                    ? PlayerScript.player.bodyScript.transform.position : Vector3.zero;
                float dx = 2.5f;
                foreach (string path in spawn.Split(','))
                {
                    var prefab = Resources.Load<GameObject>(path);
                    if (prefab != null) UnityEngine.Object.Instantiate(prefab, at + new Vector3(dx, 1f, 0f), Quaternion.identity);

                    dx += 3f;
                }
            }
            if (EditorApplication.timeSinceStartup - startTime < wait) return;

            EditorApplication.update -= Tick;
            SessionState.SetBool(KeyActive, false);
            try
            {
                Capture(SessionState.GetString(KeyScene, "scene"));
            }
            catch (Exception ex)
            {
                Debug.LogError("[HG PlaySnapshot] " + ex);
            }
            EditorApplication.Exit(0);
        }

        private static void Capture(string name)
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-hgFontDump") >= 0)
            {
                foreach (var fa in Resources.FindObjectsOfTypeAll<TMPro.TMP_FontAsset>())
                {
                    string atlas;
                    try
                    {
                        var arr = fa.atlasTextures;
                        atlas = arr == null ? "null-array" : arr.Length + " tex, alive=" + string.Join(",", Array.ConvertAll(arr, t => (t != null).ToString()));
                    }
                    catch (Exception e) { atlas = "ERR " + e.GetType().Name; }
                    string fb = fa.fallbackFontAssetTable == null ? "-" : string.Join(",", fa.fallbackFontAssetTable.ConvertAll(f => f == null ? "null" : f.name + "#" + f.GetInstanceID()));
                }
            }
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            Camera[] cams = Camera.allCameras;
            Array.Sort(cams, (a, b) => a.depth.CompareTo(b.depth));
            foreach (Camera cam in cams)
            {
                if (cam == null || !cam.isActiveAndEnabled) continue;
                var prev = cam.targetTexture;
                cam.targetTexture = rt;
                cam.Render();
                cam.targetTexture = prev;
            }
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "BuildLogs", "Snapshots");
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, "play_" + name + ".png");
            File.WriteAllBytes(file, tex.EncodeToPNG());
        }
    }
}
#endif
