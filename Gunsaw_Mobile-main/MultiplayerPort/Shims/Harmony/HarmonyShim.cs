using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

namespace HarmonyLib
{
    public enum MethodType
    {
        Normal,
        Getter,
        Setter,
        Constructor,
        StaticConstructor,
        Enumerator
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method | AttributeTargets.Delegate, AllowMultiple = true)]
    public class HarmonyPatch : Attribute
    {
        public HarmonyPatch() { }
        public HarmonyPatch(Type declaringType) { DeclaringType = declaringType; }
        public HarmonyPatch(Type declaringType, string methodName) { DeclaringType = declaringType; MethodName = methodName; }
        public HarmonyPatch(Type declaringType, string methodName, params Type[] argumentTypes) { DeclaringType = declaringType; MethodName = methodName; ArgumentTypes = argumentTypes; }
        public HarmonyPatch(Type declaringType, MethodType methodType, params Type[] argumentTypes) { DeclaringType = declaringType; MethodType = methodType; ArgumentTypes = argumentTypes; }
        public HarmonyPatch(string methodName, params Type[] argumentTypes) { MethodName = methodName; ArgumentTypes = argumentTypes; }

        public Type DeclaringType { get; }
        public string MethodName { get; }
        public MethodType MethodType { get; }
        public Type[] ArgumentTypes { get; }
    }

    [AttributeUsage(AttributeTargets.Method)] public class HarmonyPrefix : Attribute { }
    [AttributeUsage(AttributeTargets.Method)] public class HarmonyPostfix : Attribute { }
    [AttributeUsage(AttributeTargets.Method)] public class HarmonyTranspiler : Attribute { }
    [AttributeUsage(AttributeTargets.Method)] public class HarmonyFinalizer : Attribute { }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    public class HarmonyPriority : Attribute
    {
        public HarmonyPriority(int priority) { Priority = priority; }
        public int Priority { get; }
    }

    // ordering hints between plugins: the weaver bakes one known patch order, so these are inert
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
    public class HarmonyBefore : Attribute
    {
        public HarmonyBefore(params string[] before) { Before = before; }
        public string[] Before { get; }
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
    public class HarmonyAfter : Attribute
    {
        public HarmonyAfter(params string[] after) { After = after; }
        public string[] After { get; }
    }

    public class HarmonyMethod
    {
        public HarmonyMethod() { }
        public HarmonyMethod(MethodInfo method) { this.method = method; }
        public HarmonyMethod(Type methodType, string methodName, Type[] argumentTypes = null)
        {
            method = AccessTools.Method(methodType, methodName, argumentTypes);
        }

        public MethodInfo method;
    }

    /// <summary>Runtime Harmony on IL2CPP: patches were woven into the player assemblies at build time.</summary>
    public class Harmony
    {
        public Harmony(string id) { Id = id; }
        public string Id { get; }

        public void PatchAll()
        {
            UnityEngine.Debug.Log("[Harmony shim] " + Id + ": patches are pre-woven (HGSoft GunsawWeaver).");
        }

        public MethodInfo Patch(MethodBase original, HarmonyMethod prefix = null, HarmonyMethod postfix = null,
            HarmonyMethod transpiler = null, HarmonyMethod finalizer = null, HarmonyMethod ilmanipulator = null)
        {
            UnityEngine.Debug.LogWarning("[Harmony shim] runtime Patch() is not available on IL2CPP: " +
                                         (original != null ? original.DeclaringType + "." + original.Name : "null"));
            return original as MethodInfo;
        }
    }

    public static class AccessTools
    {
        public static readonly BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance |
                                                  BindingFlags.Static | BindingFlags.GetField | BindingFlags.SetField |
                                                  BindingFlags.GetProperty | BindingFlags.SetProperty;

        private const BindingFlags AllDeclared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance |
                                                 BindingFlags.Static | BindingFlags.DeclaredOnly;

        public static Type TypeByName(string name)
        {
            var t = Type.GetType(name, false);
            if (t != null) return t;
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    t = asm.GetType(name, false);
                    if (t != null) return t;
                }
                catch { }
            }
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try { types = asm.GetTypes(); } catch (ReflectionTypeLoadException e) { types = e.Types.Where(x => x != null).ToArray(); } catch { continue; }
                foreach (var x in types)
                    if (x.Name == name || x.FullName == name) return x;
            }
            return null;
        }

        public static FieldInfo Field(Type type, string name)
        {
            for (var t = type; t != null; t = t.BaseType)
            {
                var f = t.GetField(name, AllDeclared);
                if (f != null) return f;
            }
            return null;
        }

        public static List<FieldInfo> GetDeclaredFields(Type type) => type.GetFields(AllDeclared).ToList();

        public static MethodInfo Method(Type type, string name, Type[] parameters = null, Type[] generics = null)
        {
            if (type == null || name == null) return null;
            MethodInfo result = null;
            for (var t = type; t != null && result == null; t = t.BaseType)
            {
                if (parameters == null)
                {
                    try { result = t.GetMethod(name, AllDeclared); }
                    catch (AmbiguousMatchException) { result = t.GetMethods(AllDeclared).FirstOrDefault(m => m.Name == name); }
                }
                else
                {
                    result = t.GetMethod(name, AllDeclared, null, parameters, null);
                }
            }
            if (result != null && generics != null) result = result.MakeGenericMethod(generics);
            return result;
        }

        public static MethodInfo PropertyGetter(Type type, string name) => Property(type, name)?.GetGetMethod(true);
        public static MethodInfo PropertySetter(Type type, string name) => Property(type, name)?.GetSetMethod(true);

        private static PropertyInfo Property(Type type, string name)
        {
            for (var t = type; t != null; t = t.BaseType)
            {
                var p = t.GetProperty(name, AllDeclared);
                if (p != null) return p;
            }
            return null;
        }

        public static MethodInfo EnumeratorMoveNext(MethodBase method)
        {
            if (method == null) return null;
            var sm = method.GetCustomAttributes(typeof(System.Runtime.CompilerServices.StateMachineAttribute), false)
                .Cast<System.Runtime.CompilerServices.StateMachineAttribute>().FirstOrDefault();
            return sm?.StateMachineType == null ? null : Method(sm.StateMachineType, "MoveNext");
        }
    }

    // ---- transpiler surface: present so the mod links; never executed on device.
    public class CodeInstruction
    {
        public OpCode opcode;
        public object operand;

        public CodeInstruction(OpCode opcode, object operand = null)
        {
            this.opcode = opcode;
            this.operand = operand;
        }
    }

    public static class CodeInstructionExtensions
    {
        private static Exception NotOnDevice() => new NotSupportedException("Harmony transpilers run at build time (GunsawWeaver).");
        public static CodeInstruction MoveBlocksFrom(this CodeInstruction instruction, CodeInstruction other) => throw NotOnDevice();
        public static CodeInstruction MoveLabelsFrom(this CodeInstruction instruction, CodeInstruction other) => throw NotOnDevice();
        public static bool Calls(this CodeInstruction code, MethodInfo method) => throw NotOnDevice();
        public static bool LoadsConstant(this CodeInstruction code, double number) => throw NotOnDevice();
        public static bool LoadsField(this CodeInstruction code, FieldInfo field, bool byAddress = false) => throw NotOnDevice();
        public static bool OperandIs(this CodeInstruction code, object value) => throw NotOnDevice();
        public static bool StoresField(this CodeInstruction code, FieldInfo field) => throw NotOnDevice();
    }
}

namespace HarmonyLib.Public.Patching
{
    /// <summary>Referenced by woven code (HarmonyX wraps prefix exceptions with this logger).</summary>
    public class HarmonyManipulator
    {
        public static void LogPatchException(object errorObject, string patch)
        {
            UnityEngine.Debug.LogError("[Harmony shim] Error in patch " + patch + ": " + errorObject);
        }
    }
}
