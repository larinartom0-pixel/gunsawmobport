#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HGSoft.GunsawMobile.Editor
{
    public static class HGGunsawRenderSnapshot
    {
        private static readonly string[] Scenes =
        {
            "Assets/Resources/Scenes/tutorial1.unity",
            "Assets/Resources/Scenes/actualLevel1.unity",
            "Assets/Resources/Scenes/campaign3.unity",
            "Assets/Resources/Scenes/campaign8.unity",
            "Assets/Resources/Scenes/LevelSelect.unity",
        };

        [MenuItem("HGSoft/Gunsaw Mobile/Debug/Render Scene Snapshots")]
        public static void Run()
        {
            string outDir = Path.Combine(Directory.GetCurrentDirectory(), "BuildLogs", "Snapshots");
            Directory.CreateDirectory(outDir);
            foreach (string scenePath in Scenes)
            {
                try
                {
                    var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                    Camera cam = Camera.main;
                    if (cam == null)
                    {
                        foreach (var root in scene.GetRootGameObjects())
                        {
                            cam = root.GetComponentInChildren<Camera>(true);
                            if (cam != null) break;
                        }
                    }
                    if (cam == null)
                    {
                        Debug.LogWarning("[HG Snapshot] no camera in " + scenePath);
                        continue;
                    }

                    var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
                    var prev = cam.targetTexture;
                    cam.targetTexture = rt;
                    cam.Render();
                    cam.targetTexture = prev;

                    RenderTexture.active = rt;
                    var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                    tex.Apply();
                    RenderTexture.active = null;

                    string file = Path.Combine(outDir, Path.GetFileNameWithoutExtension(scenePath) + ".png");
                    File.WriteAllBytes(file, tex.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(tex);
                    rt.Release();
                }
                catch (Exception ex)
                {
                    Debug.LogError("[HG Snapshot] " + scenePath + ": " + ex);
                }
            }
        }
    }
}
#endif
