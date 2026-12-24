using HarmonyLib;
using UnityEngine;

#if !HG_MOBILE
[HarmonyPatch(typeof(Canvas), "SendPreWillRenderCanvases")]
#endif
internal static class HeadlessPreWillRenderCanvasesPatch
{
    private static bool Prepare() => HeadlessLobbyService.IsHeadlessMode;

    [HarmonyPrefix]
    private static bool Prefix()
    {
        return !HeadlessLobbyService.IsHeadlessMode;
    }
}

#if !HG_MOBILE
[HarmonyPatch(typeof(Canvas), "SendWillRenderCanvases")]
#endif
internal static class HeadlessWillRenderCanvasesPatch
{
    private static bool Prepare() => HeadlessLobbyService.IsHeadlessMode;

    [HarmonyPrefix]
    private static bool Prefix()
    {
        return !HeadlessLobbyService.IsHeadlessMode;
    }
}
