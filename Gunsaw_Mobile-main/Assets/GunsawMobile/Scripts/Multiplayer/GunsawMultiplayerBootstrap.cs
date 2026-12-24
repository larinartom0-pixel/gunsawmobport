using System;
using UnityEngine;

public static class GunsawMultiplayerBootstrap
{
    public const string PluginTypeName = "GunsawMultiplayerPlugin, GunsawMultiplayer";
    private static GameObject manager;

    public static bool IsLoaded => manager != null;
    public static string LoadError { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (manager != null) return;
        try
        {
            Type pluginType = Type.GetType(PluginTypeName, false);
            if (pluginType == null)
            {
                LoadError = "GunsawMultiplayer.dll not found in build";
                Debug.LogWarning("[HG Gunsaw MP] " + LoadError);
                return;
            }

            manager = new GameObject("BepInEx_Manager");
            UnityEngine.Object.DontDestroyOnLoad(manager);
            manager.AddComponent(pluginType);
        }
        catch (Exception ex)
        {
            LoadError = ex.GetType().Name + ": " + ex.Message;
            Debug.LogError("[HG Gunsaw MP] failed to start multiplayer: " + ex);
        }
    }
}
