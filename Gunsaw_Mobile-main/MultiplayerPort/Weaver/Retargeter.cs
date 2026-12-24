using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;

namespace HGSoft.GunsawWeaver
{
    /// <summary>
    /// Rebuilds type/method/field references taken from a MonoMod DMD module so that
    /// they are valid inside the target module:
    ///  * anything that lives in the target assembly resolves to its local definition
    ///    (never a self assembly reference),
    ///  * everything else becomes a plain reference scoped to an AssemblyNameReference
    ///    of the target module, with correct value-type flags.
    /// </summary>
    internal sealed class Retargeter
    {
        private readonly ModuleDefinition target;
        private readonly IAssemblyResolver resolver;
        private readonly Dictionary<string, TypeDefinition> resolvedExternal = new Dictionary<string, TypeDefinition>();
        public readonly HashSet<string> ForeignAssembliesUsed = new HashSet<string>();

        public Retargeter(ModuleDefinition target, IAssemblyResolver resolver)
        {
            this.target = target;
            this.resolver = resolver;
        }

        private string TargetAssemblyName => target.Assembly.Name.Name;

        private static string ScopeAssemblyName(TypeReference t)
        {
            while (t.DeclaringType != null) t = t.DeclaringType;
            switch (t.Scope)
            {
                case AssemblyNameReference anr: return anr.Name;
                case ModuleDefinition md: return md.Assembly?.Name?.Name ?? md.Name;
                case ModuleReference mr: return mr.Name;
            }
            return null;
        }

        private static string CecilFullName(TypeReference t)
        {
            if (t.DeclaringType != null) return CecilFullName(t.DeclaringType) + "/" + t.Name;
            return string.IsNullOrEmpty(t.Namespace) ? t.Name : t.Namespace + "." + t.Name;
        }

        // ------------------------------------------------------------------ types
        public TypeReference Type(TypeReference t)
        {
            if (t == null) return null;
            switch (t)
            {
                case GenericParameter gp:
                    return PositionalGenericParameter(gp.Position, gp.Type);
                case GenericInstanceType git:
                {
                    var r = new GenericInstanceType(Type(git.ElementType));
                    foreach (var a in git.GenericArguments) r.GenericArguments.Add(Type(a));
                    return r;
                }
                case ArrayType at:
                {
                    var r = new ArrayType(Type(at.ElementType), at.Rank);
                    if (at.Rank > 1)
                    {
                        r.Dimensions.Clear();
                        foreach (var d in at.Dimensions) r.Dimensions.Add(new ArrayDimension(d.LowerBound, d.UpperBound));
                    }
                    return r;
                }
                case ByReferenceType br: return new ByReferenceType(Type(br.ElementType));
                case PointerType pt: return new PointerType(Type(pt.ElementType));
                case PinnedType pin: return new PinnedType(Type(pin.ElementType));
                case RequiredModifierType req: return new RequiredModifierType(Type(req.ModifierType), Type(req.ElementType));
                case OptionalModifierType opt: return new OptionalModifierType(Type(opt.ModifierType), Type(opt.ElementType));
                case SentinelType st: return new SentinelType(Type(st.ElementType));
                case FunctionPointerType fpt:
                {
                    var r = new FunctionPointerType
                    {
                        ReturnType = Type(fpt.ReturnType),
                        HasThis = fpt.HasThis,
                        ExplicitThis = fpt.ExplicitThis,
                        CallingConvention = fpt.CallingConvention
                    };
                    foreach (var p in fpt.Parameters) r.Parameters.Add(new ParameterDefinition(Type(p.ParameterType)));
                    return r;
                }
            }

            string asm = ScopeAssemblyName(t);
            string full = CecilFullName(t);
            if (asm == TargetAssemblyName)
            {
                var def = target.GetType(full);
                if (def == null) throw new WeaveException("type not found in target: " + full);
                return def;
            }

            // primitive / corlib types: let Cecil use the target's own corlib reference
            if (IsCorlib(asm) && TryTypeSystem(full, out var prim)) return prim;

            var ext = ResolveExternal(asm, full);
            var anr = AssemblyRef(asm, ext);
            TypeReference result;
            if (t.DeclaringType != null)
            {
                result = new TypeReference(string.Empty, t.Name, target, anr, ext?.IsValueType ?? t.IsValueType)
                {
                    DeclaringType = Type(t.DeclaringType)
                };
            }
            else
            {
                result = new TypeReference(t.Namespace, t.Name, target, anr, ext?.IsValueType ?? t.IsValueType);
            }
            int gpCount = ext?.GenericParameters.Count ?? t.GenericParameters.Count;
            for (int i = 0; i < gpCount; i++) result.GenericParameters.Add(new GenericParameter(result));
            return result;
        }

        // Cecil 0.10 only exposes the (position, kind, module) constructor internally;
        // signatures encode generic parameters purely by position (!N / !!N).
        private static readonly System.Reflection.ConstructorInfo GpCtor =
            typeof(GenericParameter).GetConstructor(
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public,
                null, new[] { typeof(int), typeof(GenericParameterType), typeof(ModuleDefinition) }, null);

        private GenericParameter PositionalGenericParameter(int position, GenericParameterType kind)
        {
            if (GpCtor == null) throw new WeaveException("Cecil GenericParameter(int, kind, module) ctor missing");
            return (GenericParameter)GpCtor.Invoke(new object[] { position, kind, target });
        }

        private static bool IsCorlib(string asm) =>
            asm == "mscorlib" || asm == "netstandard" || asm == "System.Runtime" || asm == "System.Private.CoreLib";

        private bool TryTypeSystem(string full, out TypeReference r)
        {
            var ts = target.TypeSystem;
            switch (full)
            {
                case "System.Void": r = ts.Void; return true;
                case "System.Boolean": r = ts.Boolean; return true;
                case "System.Char": r = ts.Char; return true;
                case "System.SByte": r = ts.SByte; return true;
                case "System.Byte": r = ts.Byte; return true;
                case "System.Int16": r = ts.Int16; return true;
                case "System.UInt16": r = ts.UInt16; return true;
                case "System.Int32": r = ts.Int32; return true;
                case "System.UInt32": r = ts.UInt32; return true;
                case "System.Int64": r = ts.Int64; return true;
                case "System.UInt64": r = ts.UInt64; return true;
                case "System.Single": r = ts.Single; return true;
                case "System.Double": r = ts.Double; return true;
                case "System.IntPtr": r = ts.IntPtr; return true;
                case "System.UIntPtr": r = ts.UIntPtr; return true;
                case "System.String": r = ts.String; return true;
                case "System.Object": r = ts.Object; return true;
                case "System.TypedReference": r = ts.TypedReference; return true;
            }
            r = null;
            return false;
        }

        private TypeDefinition ResolveExternal(string asm, string full)
        {
            string key = asm + "|" + full;
            if (resolvedExternal.TryGetValue(key, out var cached)) return cached;
            TypeDefinition def = null;
            try
            {
                var a = resolver.Resolve(new AssemblyNameReference(asm, null));
                def = a?.MainModule.GetType(full);
                if (def == null && a != null)
                {
                    // type forwarded (netstandard facades)
                    foreach (var et in a.MainModule.ExportedTypes)
                        if (et.FullName == full.Replace('/', '+') || et.FullName == full)
                        {
                            def = et.Resolve();
                            break;
                        }
                }
            }
            catch (AssemblyResolutionException) { }
            resolvedExternal[key] = def;
            return def;
        }

        private AssemblyNameReference AssemblyRef(string asm, TypeDefinition resolved)
        {
            // prefer the assembly that actually defines the type (follows forwarders)
            string realName = resolved?.Module?.Assembly?.Name?.Name ?? asm;
            if (IsCorlib(realName)) realName = CorlibName();
            ForeignAssembliesUsed.Add(realName);
            var existing = target.AssemblyReferences.FirstOrDefault(a => a.Name == realName);
            if (existing != null) return existing;
            AssemblyNameReference anr;
            if (resolved != null)
            {
                var n = resolved.Module.Assembly.Name;
                anr = new AssemblyNameReference(n.Name, n.Version) { PublicKeyToken = n.PublicKeyToken, Culture = n.Culture };
            }
            else
            {
                anr = new AssemblyNameReference(realName, new Version(0, 0, 0, 0));
            }
            target.AssemblyReferences.Add(anr);
            return anr;
        }

        private string CorlibName()
        {
            var c = target.TypeSystem.CoreLibrary as AssemblyNameReference;
            return c?.Name ?? "mscorlib";
        }

        // ---------------------------------------------------------------- methods
        public MethodReference Method(MethodReference m)
        {
            if (m is GenericInstanceMethod gim)
            {
                var r = new GenericInstanceMethod(Method(gim.ElementMethod));
                foreach (var a in gim.GenericArguments) r.GenericArguments.Add(Type(a));
                return r;
            }

            var decl = Type(m.DeclaringType);
            var declElement = decl is GenericInstanceType g ? g.ElementType : decl;

            if (declElement is TypeDefinition td && td.Module == target)
            {
                var def = FindLocalMethod(td, m);
                if (decl is GenericInstanceType)
                {
                    var r = new MethodReference(def.Name, def.ReturnType, decl)
                    {
                        HasThis = def.HasThis,
                        ExplicitThis = def.ExplicitThis,
                        CallingConvention = def.CallingConvention
                    };
                    foreach (var p in def.Parameters) r.Parameters.Add(new ParameterDefinition(p.ParameterType));
                    foreach (var gp in def.GenericParameters) r.GenericParameters.Add(new GenericParameter(gp.Name, r));
                    return r;
                }
                return def;
            }

            var mr = new MethodReference(m.Name, Type(m.ReturnType), decl)
            {
                HasThis = m.HasThis,
                ExplicitThis = m.ExplicitThis,
                CallingConvention = m.CallingConvention
            };
            foreach (var gp in m.GenericParameters) mr.GenericParameters.Add(new GenericParameter(gp.Name, mr));
            foreach (var p in m.Parameters) mr.Parameters.Add(new ParameterDefinition(Type(p.ParameterType)));
            return mr;
        }

        private MethodDefinition FindLocalMethod(TypeDefinition td, MethodReference m)
        {
            foreach (var cand in td.Methods)
            {
                if (cand.Name != m.Name) continue;
                if (cand.Parameters.Count != m.Parameters.Count) continue;
                if (cand.GenericParameters.Count != m.GenericParameters.Count) continue;
                if (!SameSig(cand.ReturnType, m.ReturnType)) continue;
                bool ok = true;
                for (int i = 0; i < cand.Parameters.Count && ok; i++)
                    ok = SameSig(cand.Parameters[i].ParameterType, m.Parameters[i].ParameterType);
                if (ok) return cand;
            }
            throw new WeaveException("method not found in target: " + td.FullName + "::" + m.Name +
                                     "(" + string.Join(",", m.Parameters.Select(p => p.ParameterType.FullName)) + ")");
        }

        /// <summary>Signature comparison by normalized full name (scope-independent).</summary>
        public static bool SameSig(TypeReference a, TypeReference b) => Norm(a) == Norm(b);

        private static string Norm(TypeReference t)
        {
            switch (t)
            {
                case GenericParameter gp: return (gp.Type == GenericParameterType.Method ? "!!" : "!") + gp.Position;
                case GenericInstanceType git:
                    return Norm(git.ElementType) + "<" + string.Join(",", git.GenericArguments.Select(Norm)) + ">";
                case ArrayType at: return Norm(at.ElementType) + "[" + new string(',', at.Rank - 1) + "]";
                case ByReferenceType br: return Norm(br.ElementType) + "&";
                case PointerType pt: return Norm(pt.ElementType) + "*";
                case RequiredModifierType req: return Norm(req.ElementType);
                case OptionalModifierType opt: return Norm(opt.ElementType);
                case PinnedType pin: return Norm(pin.ElementType);
            }
            return CecilFullName(t);
        }

        // ----------------------------------------------------------------- fields
        public FieldReference Field(FieldReference f)
        {
            var decl = Type(f.DeclaringType);
            var declElement = decl is GenericInstanceType g ? g.ElementType : decl;
            if (declElement is TypeDefinition td && td.Module == target)
            {
                var def = td.Fields.FirstOrDefault(x => x.Name == f.Name)
                          ?? throw new WeaveException("field not found in target: " + td.FullName + "::" + f.Name);
                if (decl is GenericInstanceType) return new FieldReference(def.Name, def.FieldType, decl);
                return def;
            }
            return new FieldReference(f.Name, Type(f.FieldType), decl);
        }

        public CallSite CallSite(CallSite c)
        {
            var r = new CallSite(Type(c.ReturnType))
            {
                HasThis = c.HasThis,
                ExplicitThis = c.ExplicitThis,
                CallingConvention = c.CallingConvention
            };
            foreach (var p in c.Parameters) r.Parameters.Add(new ParameterDefinition(Type(p.ParameterType)));
            return r;
        }
    }

    internal sealed class WeaveException : Exception
    {
        public WeaveException(string message) : base(message) { }
    }
}
