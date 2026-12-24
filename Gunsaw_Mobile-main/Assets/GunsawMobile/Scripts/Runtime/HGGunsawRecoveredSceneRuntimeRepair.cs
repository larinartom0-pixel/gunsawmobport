using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class HGGunsawRecoveredSceneRuntimeRepair
{
    private const BindingFlags AnyInstance =
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RepairCurrent()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.IsValid() && scene.isLoaded)
            Repair(scene);
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Repair(scene);
    }

    private static void Repair(Scene scene)
    {
        int canvasFixes = 0;

        GameObject[] roots = scene.GetRootGameObjects();
        for (int r = 0; r < roots.Length; r++)
        {
            Canvas[] canvases = roots[r].GetComponentsInChildren<Canvas>(true);
            for (int i = 0; i < canvases.Length; i++)
            {
                Canvas canvas = canvases[i];
                if (canvas == null)
                    continue;

                RectTransform rect = canvas.transform as RectTransform;
                if (rect != null &&
                    Mathf.Abs(rect.localScale.x) < 0.0001f &&
                    Mathf.Abs(rect.localScale.y) < 0.0001f)
                {
                    rect.localScale = Vector3.one;
                    canvasFixes++;
                }
            }
        }

        if (canvasFixes > 0)
            {}
    }
}
