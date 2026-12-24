using System.Collections.Generic;
using System.Reflection;
using HarmonyLib.Public.Patching;
using MonoMod.Utils;

namespace HGSoft.GunsawWeaver
{
    /// <summary>
    /// A HarmonyX method patcher that never detours anything. Harmony calls
    /// PrepareOriginal, runs HarmonyManipulator (prefixes, postfixes, finalizers,
    /// transpilers) over the returned DMD's Cecil body, then calls DetourTo. We keep
    /// the manipulated Cecil body so it can be written into the player assembly.
    /// </summary>
    internal sealed class RecordingPatcher : MethodPatcher
    {
        public static readonly Dictionary<MethodBase, DynamicMethodDefinition> Bodies =
            new Dictionary<MethodBase, DynamicMethodDefinition>();

        private DynamicMethodDefinition current;

        public RecordingPatcher(MethodBase original) : base(original) { }

        public override DynamicMethodDefinition PrepareOriginal()
        {
            current = new DynamicMethodDefinition(Original);
            return current;
        }

        public override MethodBase DetourTo(MethodBase replacement)
        {
            // Called after HarmonyManipulator ran on current.Definition.
            Bodies[Original] = current;
            return replacement;
        }

        public override DynamicMethodDefinition CopyOriginal()
        {
            return new DynamicMethodDefinition(Original);
        }

        public static void Install()
        {
            PatchManager.ClearAllPatcherResolvers();
            PatchManager.ResolvePatcher += (sender, args) =>
            {
                args.MethodPatcher = new RecordingPatcher(args.Original);
            };
        }
    }
}
