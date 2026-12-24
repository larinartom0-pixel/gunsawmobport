using UnityEngine;

public static class GunsawMobileBootstrap
{
    private static int displayRate;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Configure()
    {
        RequestDisplayRate();
        ApplyFrameSync();
        Screen.sleepTimeout = SleepTimeout.NeverSleep;

        if (Object.FindObjectOfType<GunsawMobileFrameSync>() == null)
        {
            GameObject go = new GameObject("HG Mobile Frame Sync");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<GunsawMobileFrameSync>();
        }
    }

    internal static void RequestDisplayRate()
    {
        float requested = HGAndroidHelper.RequestHighestRefreshRate();
        int current = Screen.currentResolution.refreshRate;
        displayRate = Mathf.Max(60, Mathf.Max(current, Mathf.RoundToInt(requested)));
    }

    internal static void ApplyFrameSync()
    {
        if (displayRate <= 0) displayRate = Mathf.Max(60, Screen.currentResolution.refreshRate);
        if (PlayerPrefs.GetInt("vSync", 0) != 1) PlayerPrefs.SetInt("vSync", 1);
        if (Application.isMobilePlatform)
        {
            if (QualitySettings.vSyncCount != 0) QualitySettings.vSyncCount = 0;
        }
        else if (QualitySettings.vSyncCount != 1) QualitySettings.vSyncCount = 1;
        if (Application.targetFrameRate != displayRate) Application.targetFrameRate = displayRate;
    }
}

public sealed class GunsawMobileFrameSync : MonoBehaviour
{
    private float nextCheck;

    private void Awake() { GunsawMobileBootstrap.ApplyFrameSync(); }

    private void Update()
    {
        if (Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + 0.25f;
        GunsawMobileBootstrap.ApplyFrameSync();
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused) return;
        GunsawMobileBootstrap.RequestDisplayRate();
        GunsawMobileBootstrap.ApplyFrameSync();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) return;
        GunsawMobileBootstrap.RequestDisplayRate();
        GunsawMobileBootstrap.ApplyFrameSync();
    }
}
