#if UNITY_EDITOR
using UnityEditor;

public static class GunsawOriginalIconSetup
{
    [MenuItem("HGSoft/Gunsaw Mobile/Branding/Apply Original Windows Icon")]
    public static void Apply()
    {
        HGSoft.GunsawMobile.Editor.GunsawMobileBuild.PrepareAndroid(true);
    }
}
#endif
