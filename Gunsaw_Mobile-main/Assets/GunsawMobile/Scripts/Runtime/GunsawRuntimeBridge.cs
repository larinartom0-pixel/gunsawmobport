using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

public static class GunsawRuntimeBridge
{
    const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static readonly Dictionary<string, FieldInfo> fields = new Dictionary<string, FieldInfo>();
    static readonly Dictionary<string, MethodInfo[]> methods = new Dictionary<string, MethodInfo[]>();

    static readonly Dictionary<string, Type> types = new Dictionary<string, Type>();

    static Type Resolve(string typeName)
    {
        Type t;
        if (!types.TryGetValue(typeName, out t))
        {
            t = typeof(PlayerScript).Assembly.GetType(typeName);
            if (t != null && !typeof(MonoBehaviour).IsAssignableFrom(t)) t = null;
            types[typeName] = t;
        }
        return t;
    }

    public static MonoBehaviour FindFirst(string typeName)
    {
        Type t = Resolve(typeName);
        if (t != null) return UnityEngine.Object.FindObjectOfType(t) as MonoBehaviour;
        foreach (var x in UnityEngine.Object.FindObjectsOfType<MonoBehaviour>())
            if (x && x.GetType().Name == typeName) return x;
        return null;
    }

    public static List<MonoBehaviour> FindAll(string typeName)
    {
        var r = new List<MonoBehaviour>();
        Type t = Resolve(typeName);
        if (t != null)
        {
            foreach (var x in UnityEngine.Object.FindObjectsOfType(t))
                if (x) r.Add((MonoBehaviour)x);
            return r;
        }
        foreach (var x in UnityEngine.Object.FindObjectsOfType<MonoBehaviour>())
            if (x && x.GetType().Name == typeName) r.Add(x);
        return r;
    }

    static FieldInfo Field(object o, string name)
    {
        if (o == null) return null;
        var t = o.GetType();
        var key = t.FullName + "::" + name;
        FieldInfo fi;
        if (!fields.TryGetValue(key, out fi))
        {
            fi = t.GetField(name, F);
            fields[key] = fi;
        }
        return fi;
    }

    public static object Get(object o, string name)
    {
        var fi = Field(o, name);
        return fi == null ? null : fi.GetValue(o);
    }

    public static bool Set(object o, string name, object value)
    {
        var fi = Field(o, name);
        if (fi == null) return false;
        try { fi.SetValue(o, value); return true; }
        catch { return false; }
    }

    public static bool Bool(object o, string name, bool d = false)
    {
        try { var v = Get(o, name); return v == null ? d : Convert.ToBoolean(v); }
        catch { return d; }
    }

    public static int Int(object o, string name, int d = 0)
    {
        try { var v = Get(o, name); return v == null ? d : Convert.ToInt32(v); }
        catch { return d; }
    }

    public static float Float(object o, string name, float d = 0f)
    {
        try { var v = Get(o, name); return v == null ? d : Convert.ToSingle(v); }
        catch { return d; }
    }

    public static string String(object o, string name, string d = "")
    {
        try { var v = Get(o, name); return v == null ? d : Convert.ToString(v); }
        catch { return d; }
    }

    public static object Invoke(object o, string name, params object[] args)
    {
        if (o == null) return null;
        var t = o.GetType();
        var key = t.FullName + "::" + name;
        MethodInfo[] ms;
        if (!methods.TryGetValue(key, out ms))
        {
            var list = new List<MethodInfo>();
            foreach (var m in t.GetMethods(F)) if (m.Name == name) list.Add(m);
            ms = list.ToArray();
            methods[key] = ms;
        }
        foreach (var m in ms)
        {
            var p = m.GetParameters();
            if (p.Length != (args == null ? 0 : args.Length)) continue;
            try { return m.Invoke(o, args); } catch { }
        }
        return null;
    }

    public static Transform TransformOf(object o)
    {
        var c = o as Component;
        return c ? c.transform : null;
    }

    public static MonoBehaviour Player() { return PlayerScript.player != null ? PlayerScript.player : null; }
    public static object PlayerBody()
    {
        PlayerScript p = PlayerScript.player;
        return p != null && p.bodyScript != null ? p.bodyScript : null;
    }
}
