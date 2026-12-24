using HarmonyLib;
using UnityEngine;

internal static partial class TeamSystem
{
#if !HG_MOBILE
    [HarmonyPatch(typeof(Cursor), "set_lockState")]
#endif
    private static class CursorLockPatch
    {
        [HarmonyPrefix]
        private static bool Prefix() => panel == null || cursorWrite;
    }
}

internal static partial class TeamSystem
{
#if !HG_MOBILE
    [HarmonyPatch(typeof(Cursor), "set_visible")]
#endif
    private static class CursorVisiblePatch
    {
        [HarmonyPrefix]
        private static bool Prefix() => panel == null || cursorWrite;
    }
}