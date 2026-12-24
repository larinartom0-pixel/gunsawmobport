#if HG_MOBILE
using System;
using UnityEngine;

/// <summary>
/// HGSoft Gunsaw Mobile: replacements for the Harmony patches that target UnityEngine
/// methods. Engine methods are native / live in engine assemblies that IL2CPP builds
/// from Unity's own copies, so they cannot be patched. Instead, GunsawWeaver rewrites
/// every call site of the target in the woven assemblies (game code, UGUI and this mod)
/// to call the hook below, which runs the original Harmony prefix/postfix logic.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class HGCallSiteRedirectAttribute : Attribute
{
    /// <param name="declaringType">Full name of the engine type, e.g. "UnityEngine.GameObject".</param>
    /// <param name="method">Method name (".ctor" for constructors; the hook then returns the new object).</param>
    /// <param name="parameters">Comma separated parameter type full names, "" for none.</param>
    public HGCallSiteRedirectAttribute(string declaringType, string method, string parameters)
    {
        DeclaringType = declaringType;
        Method = method;
        Parameters = parameters;
    }

    public string DeclaringType { get; }
    public string Method { get; }
    public string Parameters { get; }
}

internal static class HGEngineHooks
{
    // BloodPropCreationPatch (Postfix on GameObject(string, params Type[]))
    [HGCallSiteRedirect("UnityEngine.GameObject", ".ctor", "System.String,System.Type[]")]
    public static GameObject NewGameObject(string name, Type[] components)
    {
        var go = new GameObject(name, components);
        try { BloodPropCreationPatch.Postfix(go); }
        catch (Exception ex) { Debug.LogWarning("[GunsawMP] blood prop hook: " + ex.Message); }
        return go;
    }

    // MultiplayerCustomLevelSpawnLookupPatch (Postfix on GameObject.FindGameObjectWithTag)
    [HGCallSiteRedirect("UnityEngine.GameObject", "FindGameObjectWithTag", "System.String")]
    public static GameObject FindGameObjectWithTag(string tag)
    {
        GameObject result = GameObject.FindGameObjectWithTag(tag);
        try { MultiplayerCustomLevelSpawnLookupPatch.Postfix(tag, ref result); }
        catch (Exception ex) { Debug.LogWarning("[GunsawMP] spawn lookup hook: " + ex.Message); }
        return result;
    }

    // ObserverQuitPatch (Prefix on Application.Quit())
    [HGCallSiteRedirect("UnityEngine.Application", "Quit", "")]
    public static void ApplicationQuit()
    {
        bool run = true;
        try { run = ObserverQuitPatch.Prefix(); }
        catch (Exception) { }
        if (run) Application.Quit();
    }

    // ObserverErrorLogPatch (Prefix on Debug.LogError(object))
    [HGCallSiteRedirect("UnityEngine.Debug", "LogError", "System.Object")]
    public static void DebugLogError(object message)
    {
        bool run = true;
        try { run = ObserverErrorLogPatch.Prefix(message); }
        catch (Exception) { }
        if (run) Debug.LogError(message);
    }
}
#endif
