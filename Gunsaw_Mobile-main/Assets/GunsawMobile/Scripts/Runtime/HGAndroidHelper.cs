using System;
using UnityEngine;

public sealed class HGAndroidHelper : MonoBehaviour
{
    private const string JavaClass = "com.hgsoft.gunsaw.HGAndroidHelper";
    private const string ObjectName = "HG Android Helper";
    private static HGAndroidHelper instance;
    private static Action<string> pending;

    public static bool PickerAvailable => Application.platform == RuntimePlatform.Android;
    public static bool PickerBusy => pending != null;

    private static void Ensure()
    {
        if (instance != null) return;
        var go = new GameObject(ObjectName);
        DontDestroyOnLoad(go);
        instance = go.AddComponent<HGAndroidHelper>();
    }

    private static AndroidJavaObject Activity()
    {
        using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            return player.GetStatic<AndroidJavaObject>("currentActivity");
    }

    public static void PickImage(string folder, int maxSide, int maxBytes, Action<string> done)
    {
        if (!PickerAvailable) { done?.Invoke(null); return; }
        Ensure();
        pending = done;
        try
        {
            using (var helper = new AndroidJavaClass(JavaClass))
            using (var activity = Activity())
                helper.CallStatic("pickImage", activity, folder, ObjectName, nameof(OnImagePicked), maxSide, maxBytes);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[HG Android] image picker: " + ex.Message);
            Finish(null);
        }
    }

    private static Action<string> pendingFile;
    public static bool FilePickerBusy => pendingFile != null;

    public static void PickFile(string folder, string mime, Action<string> done)
    {
        if (!PickerAvailable) { done?.Invoke(null); return; }
        Ensure();
        pendingFile = done;
        try
        {
            using (var helper = new AndroidJavaClass(JavaClass))
            using (var activity = Activity())
                helper.CallStatic("pickFile", activity, folder, ObjectName, nameof(OnFilePicked), mime ?? "*/*");
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[HG Android] file picker: " + ex.Message);
            if (instance != null) instance.OnFilePicked(null);
        }
    }

    private void OnFilePicked(string message)
    {
        var cb = pendingFile;
        pendingFile = null;
        if (message != null && message.StartsWith("ERR:", StringComparison.Ordinal)) Debug.LogWarning("[HG Android] file picker " + message);
        string path = string.IsNullOrEmpty(message) || message == "CANCEL" || message.StartsWith("ERR:", StringComparison.Ordinal) ? null : message;
        try { cb?.Invoke(path); }
        catch (Exception ex) { Debug.LogWarning("[HG Android] file callback: " + ex.Message); }
    }

    private void OnImagePicked(string message)
    {
        if (string.IsNullOrEmpty(message) || message == "CANCEL" || message.StartsWith("ERR:", StringComparison.Ordinal))
        {
            if (message != null && message.StartsWith("ERR:", StringComparison.Ordinal)) Debug.LogWarning("[HG Android] image picker " + message);
            Finish(null);
            return;
        }
        Finish(message);
    }

    private static void Finish(string path)
    {
        var cb = pending;
        pending = null;
        try { cb?.Invoke(path); }
        catch (Exception ex) { Debug.LogWarning("[HG Android] picker callback: " + ex.Message); }
    }

    public static float RequestHighestRefreshRate()
    {
        if (Application.platform != RuntimePlatform.Android) return 0f;
        try
        {
            using (var helper = new AndroidJavaClass(JavaClass))
            using (var activity = Activity())
                return helper.CallStatic<float>("requestHighestRefreshRate", activity);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[HG Android] refresh rate: " + ex.Message);
            return 0f;
        }
    }
}
