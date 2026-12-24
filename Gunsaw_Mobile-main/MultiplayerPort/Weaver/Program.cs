using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;
using MonoMod.Utils;

namespace HGSoft.GunsawWeaver
{
    /// <summary>
    /// GunsawWeaver --managed DIR --mod MOD.dll --out DIR [--harmony-id ID] [--report FILE]
    /// GunsawWeaver --dump-refs MOD.dll --out FILE
    ///
    /// DIR must contain the *player* Assembly-CSharp.dll (and every other managed
    /// assembly it references). The woven copies of every patched assembly are written
    /// to --out; inputs are never modified in place.
    /// </summary>
    internal static class Program
    {
        private static readonly List<string> SearchDirs = new List<string>();
        private const string MarkerNamespace = "HGSoft.GunsawWeaver";
        private const string MarkerName = "WovenMarker";
        private static readonly StringBuilder Report = new StringBuilder();

        private static int Main(string[] args)
        {
            try
            {
                var a = ParseArgs(args);
                if (a.ContainsKey("--dump-refs")) return DumpRefs(a["--dump-refs"], a["--out"]);
                if (a.ContainsKey("--verify-shims")) return VerifyShims(a["--verify-shims"], a["--shims"]);
                if (a.ContainsKey("--jit-check")) return JitCheck(a["--jit-check"], a.TryGetValue("--search", out var s) ? s : "");
                return Weave(a);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("[GunsawWeaver] FATAL: " + ex);
                return 1;
            }
        }

        private static Dictionary<string, string> ParseArgs(string[] args)
        {
            var d = new Dictionary<string, string>();
            for (int i = 0; i < args.Length; i++)
            {
                if (!args[i].StartsWith("--")) continue;
                d[args[i]] = i + 1 < args.Length && !args[i + 1].StartsWith("--") ? args[++i] : "true";
            }
            return d;
        }

        private static void Log(string s)
        {
            Console.WriteLine("[GunsawWeaver] " + s);
            Report.AppendLine(s);
        }

        // ------------------------------------------------------------------ weave
        private static int Weave(Dictionary<string, string> a)
        {
            string managed = Path.GetFullPath(a["--managed"]);
            string modPath = Path.GetFullPath(a["--mod"]);
            string outDir = Path.GetFullPath(a["--out"]);
            string harmonyId = a.TryGetValue("--harmony-id", out var hid) ? hid : "com.gunsaw.multiplayer";
            Directory.CreateDirectory(outDir);

            SearchDirs.Add(managed);
            SearchDirs.Add(Path.GetDirectoryName(modPath));
            // weaver dir first among the extras: real HarmonyX/BepInEx must win over runtime shims
            SearchDirs.Add(AppDomain.CurrentDomain.BaseDirectory);
            if (a.TryGetValue("--search", out var extra))
                SearchDirs.AddRange(extra.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(Path.GetFullPath));
            AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
            {
                string name = new AssemblyName(e.Name).Name;
                foreach (var dir in SearchDirs)
                {
                    string p = Path.Combine(dir, name + ".dll");
                    if (File.Exists(p)) return Assembly.LoadFrom(p);
                }
                return null;
            };

            // Load the player game assembly first so the mod binds to exactly this file.
            Assembly game = Assembly.LoadFrom(Path.Combine(managed, "Assembly-CSharp.dll"));
            Assembly mod = Assembly.LoadFrom(modPath);
            Log("game: " + game.Location);
            Log("mod:  " + mod.Location);

            RecordingPatcher.Install();
            var harmony = new Harmony(harmonyId);

            int ok = 0, failed = 0;
            foreach (Type t in AccessTools.GetTypesFromAssembly(mod))
            {
                if (!t.GetCustomAttributes(true).Any(x => x.GetType().FullName == "HarmonyLib.HarmonyPatch")) continue;
                try
                {
                    var processed = new PatchClassProcessor(harmony, t).Patch();
                    ok++;
                    Log("  patched class " + t.FullName + " -> " + (processed?.Count ?? 0) + " target(s)");
                }
                catch (Exception ex)
                {
                    failed++;
                    Log("  FAILED class " + t.FullName + ": " + Flatten(ex));
                }
            }
            Log($"patch classes ok={ok} failed={failed}, patched originals={RecordingPatcher.Bodies.Count}");

            // ---- write bodies, grouped by target assembly
            var resolver = new DefaultAssemblyResolver();
            foreach (var dir in SearchDirs) resolver.AddSearchDirectory(dir);
            var readerParams = new ReaderParameters { AssemblyResolver = resolver, ReadingMode = ReadingMode.Immediate, ReadSymbols = false };

            // Only assemblies Unity compiles for the player can be replaced before IL2CPP;
            // engine modules come from the editor install.
            var weaveSet = new HashSet<string>((a.TryGetValue("--weave", out var ws) ? ws : "Assembly-CSharp;UnityEngine.UI")
                .Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries));

            var redirects = LoadRedirects(modPath, readerParams);
            Log("call-site redirects: " + redirects.Count);

            var byAssembly = RecordingPatcher.Bodies.GroupBy(kv => kv.Key.DeclaringType.Assembly.GetName().Name)
                .ToDictionary(g => g.Key, g => g.ToList());
            foreach (var key in byAssembly.Keys.Where(k => !weaveSet.Contains(k)))
                foreach (var kv in byAssembly[key])
                {
                    Log("  NOT WOVEN (engine assembly " + key + "): " + Describe(kv.Key));
                    failed++;
                }

            int written = 0, writeFailed = 0;
            foreach (string asmName in weaveSet)
            {
                string asmFile = Path.Combine(managed, asmName + ".dll");
                if (!File.Exists(asmFile))
                {
                    Log("  missing weave input " + asmFile);
                    writeFailed++;
                    continue;
                }

                using (var asm = AssemblyDefinition.ReadAssembly(asmFile, readerParams))
                {
                    var module = asm.MainModule;
                    if (module.GetType(MarkerNamespace, MarkerName) != null)
                    {
                        // Unity reused a cached player assembly that we already wove: never weave twice.
                        Log("  " + asmName + " is already woven (marker present), copying unchanged");
                        File.Copy(asmFile, Path.Combine(outDir, asmName + ".dll"), true);
                        continue;
                    }
                    module.Types.Add(new TypeDefinition(MarkerNamespace, MarkerName,
                        Mono.Cecil.TypeAttributes.NotPublic | Mono.Cecil.TypeAttributes.Abstract | Mono.Cecil.TypeAttributes.Sealed,
                        module.TypeSystem.Object));
                    var rt = new Retargeter(module, resolver);
                    if (byAssembly.TryGetValue(asmName, out var group))
                    {
                        foreach (var kv in group)
                        {
                            try
                            {
                                MethodDefinition targetMethod = FindTarget(module, kv.Key);
                                if (targetMethod.IsAbstract || !targetMethod.HasBody || targetMethod.IsPInvokeImpl || targetMethod.IsInternalCall)
                                    throw new WeaveException("target has no IL body (extern/abstract), cannot weave");
                                CopyBody(kv.Value.Definition, targetMethod, rt);
                                written++;
                            }
                            catch (Exception ex)
                            {
                                writeFailed++;
                                Log("  WRITE FAILED " + Describe(kv.Key) + ": " + Flatten(ex));
                            }
                        }
                    }

                    int redirected = ApplyRedirects(module, rt, redirects, skipType: null);
                    Log($"  {asmName}: bodies={group?.Count ?? 0} redirected call sites={redirected}");

                    foreach (var foreign in rt.ForeignAssembliesUsed.Where(n => n.Contains("Harmony") || n.Contains("MonoMod") || n.Contains("Cecil")))
                        Log("  NOTE: woven code in " + asmName + " references " + foreign + " (served by the runtime shim)");

                    string outFile = Path.Combine(outDir, asmName + ".dll");
                    asm.Write(outFile);
                    Log("wrote " + outFile);
                }
            }
            Log($"bodies written={written} failed={writeFailed}");

            // The mod itself: redirect its own engine calls (except inside the hooks).
            if (a.TryGetValue("--mod-out", out var modOut))
            {
                using (var asm = AssemblyDefinition.ReadAssembly(modPath, readerParams))
                {
                    var rt = new Retargeter(asm.MainModule, resolver);
                    int n = ApplyRedirects(asm.MainModule, rt, redirects, skipType: "HGEngineHooks");
                    asm.Write(Path.GetFullPath(modOut));
                    Log($"wrote mod {modOut} (redirected call sites={n})");
                }
            }

            if (a.TryGetValue("--report", out var reportFile)) File.WriteAllText(reportFile, Report.ToString());
            return failed == 0 && writeFailed == 0 ? 0 : 2;
        }

        // ------------------------------------------------------- call-site redirects
        private sealed class Redirect
        {
            public string DeclaringType, Method, Parameters;
            public MethodDefinition Hook;
            public override string ToString() => DeclaringType + "::" + Method + "(" + Parameters + ") -> " + Hook.FullName;
        }

        private static List<Redirect> LoadRedirects(string modPath, ReaderParameters rp)
        {
            var list = new List<Redirect>();
            using (var asm = AssemblyDefinition.ReadAssembly(modPath, rp))
            {
                foreach (var t in asm.MainModule.GetTypes())
                    foreach (var m in t.Methods)
                        foreach (var ca in m.CustomAttributes)
                        {
                            if (ca.AttributeType.Name != "HGCallSiteRedirectAttribute") continue;
                            var r = new Redirect
                            {
                                DeclaringType = (string)ca.ConstructorArguments[0].Value,
                                Method = (string)ca.ConstructorArguments[1].Value,
                                Parameters = (string)ca.ConstructorArguments[2].Value ?? "",
                                Hook = m
                            };
                            list.Add(r);
                            Log("  redirect " + r);
                        }
            }
            return list;
        }

        private static int ApplyRedirects(ModuleDefinition module, Retargeter rt, List<Redirect> redirects, string skipType)
        {
            if (redirects.Count == 0) return 0;
            int count = 0;
            var hookRefs = new Dictionary<Redirect, MethodReference>();
            foreach (var type in module.GetTypes())
            {
                if (skipType != null && type.Name == skipType) continue;
                foreach (var method in type.Methods)
                {
                    if (!method.HasBody) continue;
                    foreach (var ins in method.Body.Instructions)
                    {
                        if (ins.OpCode != OpCodes.Call && ins.OpCode != OpCodes.Callvirt && ins.OpCode != OpCodes.Newobj) continue;
                        if (!(ins.Operand is MethodReference mr)) continue;
                        foreach (var r in redirects)
                        {
                            if (mr.Name != r.Method || mr.DeclaringType.FullName != r.DeclaringType) continue;
                            string ps = string.Join(",", mr.Parameters.Select(p => p.ParameterType.FullName));
                            if (ps != r.Parameters) continue;
                            if ((r.Method == ".ctor") != (ins.OpCode == OpCodes.Newobj)) continue;
                            if (!hookRefs.TryGetValue(r, out var hookRef))
                            {
                                hookRef = r.Hook.Module == module ? (MethodReference)r.Hook : rt.Method(r.Hook);
                                hookRefs[r] = hookRef;
                            }
                            ins.OpCode = OpCodes.Call;
                            ins.Operand = hookRef;
                            count++;
                            break;
                        }
                    }
                }
            }
            return count;
        }

        private static string Flatten(Exception ex)
        {
            var sb = new StringBuilder();
            for (var e = ex; e != null; e = e.InnerException)
            {
                if (sb.Length > 0) sb.Append(" <- ");
                sb.Append(e.GetType().Name).Append(": ").Append(e.Message);
            }
            return sb.ToString();
        }

        private static string Describe(MethodBase m) =>
            m.DeclaringType.FullName + "::" + m.Name + "(" + string.Join(",", m.GetParameters().Select(p => p.ParameterType.Name)) + ")";

        private static MethodDefinition FindTarget(ModuleDefinition module, MethodBase original)
        {
            string typeName = original.DeclaringType.FullName.Replace('+', '/');
            var td = module.GetType(typeName) ?? throw new WeaveException("type not found: " + typeName);
            var ps = original.GetParameters();
            foreach (var m in td.Methods)
            {
                if (m.Name != original.Name || m.Parameters.Count != ps.Length) continue;
                if (m.IsStatic != original.IsStatic) continue;
                bool same = true;
                for (int i = 0; i < ps.Length && same; i++)
                    same = ReflName(m.Parameters[i].ParameterType) == ReflName(ps[i].ParameterType);
                if (same) return m;
            }
            throw new WeaveException("method not found: " + Describe(original));
        }

        private static string ReflName(TypeReference t)
        {
            if (t is ByReferenceType br) return ReflName(br.ElementType) + "&";
            if (t is ArrayType at) return ReflName(at.ElementType) + "[]";
            if (t is GenericInstanceType git) return ReflName(git.ElementType) + "[" + string.Join(",", git.GenericArguments.Select(ReflName)) + "]";
            if (t.DeclaringType != null) return ReflName(t.DeclaringType) + "+" + t.Name;
            return string.IsNullOrEmpty(t.Namespace) ? t.Name : t.Namespace + "." + t.Name;
        }

        private static string ReflName(Type t)
        {
            if (t.IsByRef) return ReflName(t.GetElementType()) + "&";
            if (t.IsArray) return ReflName(t.GetElementType()) + "[]";
            if (t.IsGenericType && !t.IsGenericTypeDefinition)
                return ReflName(t.GetGenericTypeDefinition()) + "[" + string.Join(",", t.GetGenericArguments().Select(ReflName)) + "]";
            if (t.IsNested) return ReflName(t.DeclaringType) + "+" + t.Name;
            return string.IsNullOrEmpty(t.Namespace) ? t.Name : t.Namespace + "." + t.Name;
        }

        // ------------------------------------------------------------ body copy
        private static void CopyBody(MethodDefinition src, MethodDefinition dst, Retargeter rt)
        {
            var sb = src.Body;
            sb.SimplifyMacros();

            var db = dst.Body;
            db.Instructions.Clear();
            db.Variables.Clear();
            db.ExceptionHandlers.Clear();
            db.InitLocals = true;

            var varMap = new Dictionary<VariableDefinition, VariableDefinition>();
            foreach (var v in sb.Variables)
            {
                var nv = new VariableDefinition(rt.Type(v.VariableType));
                db.Variables.Add(nv);
                varMap[v] = nv;
            }

            ParameterDefinition MapParam(ParameterDefinition p)
            {
                int i = src.Parameters.IndexOf(p);
                if (i < 0) throw new WeaveException("foreign parameter operand");
                if (dst.HasThis)
                {
                    if (i == 0) return db.ThisParameter;
                    return dst.Parameters[i - 1];
                }
                return dst.Parameters[i];
            }

            var insMap = new Dictionary<Instruction, Instruction>();
            foreach (var ins in sb.Instructions)
            {
                var n = Instruction.Create(OpCodes.Nop);
                n.OpCode = ins.OpCode;
                insMap[ins] = n;
            }

            foreach (var ins in sb.Instructions)
            {
                var n = insMap[ins];
                object op = ins.Operand;
                switch (op)
                {
                    case null: break;
                    case Instruction target: n.Operand = insMap[target]; break;
                    case Instruction[] targets: n.Operand = targets.Select(x => insMap[x]).ToArray(); break;
                    case VariableDefinition v: n.Operand = varMap[v]; break;
                    case ParameterDefinition p: n.Operand = MapParam(p); break;
                    case GenericParameter gp: n.Operand = rt.Type(gp); break;
                    case TypeReference tr: n.Operand = rt.Type(tr); break;
                    case MethodReference mr:
                        n.Operand = rt.Method(mr);
                        // Transpilers sometimes swap an instance callvirt for a static helper
                        // and keep the opcode; Mono tolerates it, IL2CPP rejects it.
                        if (n.OpCode == OpCodes.Callvirt && !mr.HasThis) n.OpCode = OpCodes.Call;
                        break;
                    case FieldReference fr: n.Operand = rt.Field(fr); break;
                    case CallSite cs: n.Operand = rt.CallSite(cs); break;
                    case string _:
                    case sbyte _:
                    case byte _:
                    case int _:
                    case long _:
                    case float _:
                    case double _:
                        n.Operand = op; break;
                    default:
                        throw new WeaveException("unsupported operand " + op.GetType().FullName + " on " + ins.OpCode);
                }
                db.Instructions.Add(n);
            }

            foreach (var eh in sb.ExceptionHandlers)
            {
                db.ExceptionHandlers.Add(new ExceptionHandler(eh.HandlerType)
                {
                    TryStart = Map(insMap, eh.TryStart),
                    TryEnd = Map(insMap, eh.TryEnd),
                    HandlerStart = Map(insMap, eh.HandlerStart),
                    HandlerEnd = Map(insMap, eh.HandlerEnd),
                    FilterStart = Map(insMap, eh.FilterStart),
                    CatchType = eh.CatchType != null ? rt.Type(eh.CatchType) : null
                });
            }

            db.OptimizeMacros();
        }

        private static Instruction Map(Dictionary<Instruction, Instruction> m, Instruction i) => i == null ? null : m[i];

        // ------------------------------------------------------------- ref dump
        /// <summary>Lists every member of BepInEx / 0Harmony the mod binds to (for the runtime shims).</summary>
        private static int DumpRefs(string modPath, string outFile)
        {
            var resolver = new DefaultAssemblyResolver();
            resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(modPath)));
            using (var asm = AssemblyDefinition.ReadAssembly(modPath, new ReaderParameters { AssemblyResolver = resolver }))
            {
                var lines = new SortedSet<string>();
                var m = asm.MainModule;
                foreach (var tr in m.GetTypeReferences())
                {
                    string scope = ScopeOf(tr);
                    if (scope == "BepInEx" || scope == "0Harmony") lines.Add($"{scope} TYPE {tr.FullName}");
                }
                foreach (var mr in m.GetMemberReferences())
                {
                    string scope = ScopeOf(mr.DeclaringType);
                    if (scope == "BepInEx" || scope == "0Harmony") lines.Add($"{scope} MEMBER {mr.FullName}");
                }
                foreach (var ca in m.Types.SelectMany(AllTypes).SelectMany(AllAttributeOwners).SelectMany(o => o.CustomAttributes))
                {
                    string scope = ScopeOf(ca.AttributeType);
                    if (scope == "BepInEx" || scope == "0Harmony") lines.Add($"{scope} ATTR {ca.Constructor.FullName}");
                }
                File.WriteAllLines(outFile, lines);
                Console.WriteLine("[GunsawWeaver] " + lines.Count + " refs -> " + outFile);
            }
            return 0;
        }

        /// <summary>
        /// Every BepInEx / 0Harmony member referenced by the given assemblies (';' list) must
        /// resolve against the runtime shims in SHIMDIR, or IL2CPP would fail to link it.
        /// </summary>
        private static int VerifyShims(string assemblies, string shimDir)
        {
            var resolver = new DefaultAssemblyResolver();
            resolver.AddSearchDirectory(Path.GetFullPath(shimDir));
            int missing = 0, checkedCount = 0;
            foreach (var path in assemblies.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                // resolve only against the shim dir for BepInEx/0Harmony; others may fail to resolve, that's fine
                using (var asm = AssemblyDefinition.ReadAssembly(path, new ReaderParameters { AssemblyResolver = resolver }))
                {
                    var m = asm.MainModule;
                    foreach (var tr in m.GetTypeReferences())
                    {
                        string scope = ScopeOf(tr);
                        if (scope != "BepInEx" && scope != "0Harmony") continue;
                        checkedCount++;
                        if (SafeResolve(() => tr.Resolve()) == null) { missing++; Console.WriteLine("MISSING TYPE   " + tr.FullName + "  (from " + Path.GetFileName(path) + ")"); }
                    }
                    foreach (var mr in m.GetMemberReferences())
                    {
                        string scope = ScopeOf(mr.DeclaringType);
                        if (scope != "BepInEx" && scope != "0Harmony") continue;
                        checkedCount++;
                        if (SafeResolve(() => mr.Resolve()) == null) { missing++; Console.WriteLine("MISSING MEMBER " + mr.FullName + "  (from " + Path.GetFileName(path) + ")"); }
                    }
                }
            }
            Console.WriteLine($"[GunsawWeaver] shim check: {checkedCount} references, {missing} missing");
            return missing == 0 ? 0 : 3;
        }

        /// <summary>
        /// Loads woven assemblies (';' list, first one's folder is searched first) and asks the
        /// Mono JIT to compile every method body: invalid IL from weaving surfaces as
        /// InvalidProgramException / BadImageFormatException here instead of on device.
        /// </summary>
        private static int JitCheck(string assemblies, string search)
        {
            var paths = assemblies.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(Path.GetFullPath).ToList();
            foreach (var p in paths) SearchDirs.Add(Path.GetDirectoryName(p));
            SearchDirs.AddRange(search.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries));
            SearchDirs.Add(AppDomain.CurrentDomain.BaseDirectory);
            AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
            {
                string name = new AssemblyName(e.Name).Name;
                foreach (var dir in SearchDirs)
                {
                    string p = Path.Combine(dir, name + ".dll");
                    if (File.Exists(p)) return Assembly.LoadFrom(p);
                }
                return null;
            };

            int ok = 0, bad = 0;
            foreach (var path in paths)
            {
                Assembly asm = Assembly.LoadFrom(path);
                Type[] types;
                try { types = asm.GetTypes(); }
                catch (ReflectionTypeLoadException e) { types = e.Types.Where(t => t != null).ToArray(); }
                foreach (var t in types)
                {
                    if (t.IsGenericTypeDefinition) continue;
                    const BindingFlags F = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
                    foreach (MethodBase m in t.GetMethods(F).Cast<MethodBase>().Concat(t.GetConstructors(F)))
                    {
                        if (m.IsAbstract || m.ContainsGenericParameters || m.GetMethodBody() == null) continue;
                        try
                        {
                            System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(m.MethodHandle);
                            ok++;
                        }
                        catch (Exception ex)
                        {
                            bad++;
                            Console.WriteLine("JIT FAIL " + t.FullName + "::" + m.Name + " : " + Flatten(ex));
                        }
                    }
                }
            }
            Console.WriteLine($"[GunsawWeaver] jit check: ok={ok} failed={bad}");
            return bad == 0 ? 0 : 4;
        }

        private static object SafeResolve(Func<object> f)
        {
            try { return f(); } catch { return null; }
        }

        private static string ScopeOf(TypeReference t)
        {
            while (t is TypeSpecification ts) t = ts.ElementType;
            while (t.DeclaringType != null) t = t.DeclaringType;
            return (t.Scope as AssemblyNameReference)?.Name;
        }

        private static IEnumerable<TypeDefinition> AllTypes(TypeDefinition t)
        {
            yield return t;
            foreach (var n in t.NestedTypes)
                foreach (var x in AllTypes(n))
                    yield return x;
        }

        private static IEnumerable<Mono.Cecil.ICustomAttributeProvider> AllAttributeOwners(TypeDefinition t)
        {
            yield return t;
            foreach (var m in t.Methods)
            {
                yield return m;
                foreach (var p in m.Parameters) yield return p;
            }
            foreach (var f in t.Fields) yield return f;
            foreach (var p in t.Properties) yield return p;
        }
    }
}
