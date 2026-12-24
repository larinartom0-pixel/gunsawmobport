#if UNITY_EDITOR
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using Debug = UnityEngine.Debug;

namespace HGSoft.GunsawMobile.Editor
{
    public sealed class HGGunsawMultiplayerWeave : IUnityLinkerProcessor
    {
        public int callbackOrder => 0;

        private const string ModPlugin = "Assets/GunsawMobile/Multiplayer/Plugins/GunsawMultiplayer.dll";
        private const string WeaverExe = "MultiplayerPort/Tools/GunsawWeaver/GunsawWeaver.exe";
        private static readonly string[] Woven = { "Assembly-CSharp", "UnityEngine.UI" };

        public string GenerateAdditionalLinkXmlFile(BuildReport report, UnityEditor.UnityLinker.UnityLinkerBuildPipelineData data)
        {
            if (!File.Exists(ModPlugin))
            {
                Debug.LogWarning("[HG Gunsaw MP Weave] multiplayer plugin missing, skipping weave");
            }
            else
            {
                Run(Path.GetFullPath(data.inputDirectory), true);
            }
            return Path.GetFullPath("Assets/GunsawMobile/Multiplayer/link.xml");
        }

        public void OnBeforeRun(BuildReport report, UnityEditor.UnityLinker.UnityLinkerBuildPipelineData data) { }
        public void OnAfterRun(BuildReport report, UnityEditor.UnityLinker.UnityLinkerBuildPipelineData data) { }

        [MenuItem("HGSoft/Gunsaw Mobile/Multiplayer/Test Weave (editor assemblies)")]
        public static void TestWeaveEditor()
        {
            string tmp = Path.GetFullPath("Temp/HGWeaveEditorTest");
            if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
            Directory.CreateDirectory(tmp);
            foreach (string f in Directory.GetFiles("Library/ScriptAssemblies", "*.dll"))
                File.Copy(f, Path.Combine(tmp, Path.GetFileName(f)));
            Run(tmp, false);
        }

        private static void Run(string playerScripts, bool install)
        {
            string root = Path.GetFullPath(".");
            string work = Path.Combine(root, "Temp", "HGWeave");
            string modDir = Path.Combine(work, "mod");
            string outDir = Path.Combine(work, "out");
            if (Directory.Exists(work)) Directory.Delete(work, true);
            Directory.CreateDirectory(modDir);
            Directory.CreateDirectory(outDir);
            File.Copy(ModPlugin, Path.Combine(modDir, "GunsawMultiplayer.dll"), true);

            string mono = Path.Combine(EditorApplication.applicationContentsPath, "MonoBleedingEdge", "bin",
                Application_isWindows ? "mono.exe" : "mono");
            string weaver = Path.Combine(root, WeaverExe);
            if (!File.Exists(weaver))
                throw new BuildFailedException("[HG Gunsaw MP Weave] weaver not found: " + weaver + " (run MultiplayerPort/build_mp.ps1)");

            string engineManaged = Path.Combine(EditorApplication.applicationContentsPath, "Managed", "UnityEngine");
            string search = string.Join(";", new[]
            {
                engineManaged,
                Path.Combine(root, "Assets", "Plugins"),
                Path.Combine(root, "Library", "ScriptAssemblies"),
            });
            string report = Path.Combine(root, "BuildLogs", "multiplayer-weave.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(report));

            string args = Quote(weaver) +
                          " --managed " + Quote(playerScripts) +
                          " --mod " + Quote(Path.Combine(modDir, "GunsawMultiplayer.dll")) +
                          " --out " + Quote(outDir) +
                          " --search " + Quote(search) +
                          " --report " + Quote(report);

            var psi = new ProcessStartInfo(mono, args)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                WorkingDirectory = root
            };
            var output = new StringBuilder();
            using (var p = new Process { StartInfo = psi })
            {
                p.OutputDataReceived += (s, e) => { if (e.Data != null) lock (output) output.AppendLine(e.Data); };
                p.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (output) output.AppendLine(e.Data); };
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                if (!p.WaitForExit(10 * 60 * 1000))
                {
                    try { p.Kill(); } catch { }
                    throw new BuildFailedException("[HG Gunsaw MP Weave] weaver timed out");
                }
                p.WaitForExit();
                string log = output.ToString();
                File.WriteAllText(Path.Combine(root, "BuildLogs", "multiplayer-weave-stdout.txt"), log);
                if (p.ExitCode != 0)
                    throw new BuildFailedException("[HG Gunsaw MP Weave] weaver exit " + p.ExitCode + ":\n" + Tail(log, 60));
            }

            if (!install) return;
            foreach (string name in Woven)
            {
                string src = Path.Combine(outDir, name + ".dll");
                string dst = Path.Combine(playerScripts, name + ".dll");
                if (!File.Exists(src)) throw new BuildFailedException("[HG Gunsaw MP Weave] missing output " + src);
                File.Copy(src, dst, true);
                string pdb = Path.ChangeExtension(dst, ".pdb");
                if (File.Exists(pdb)) File.Delete(pdb);
            }
        }

        private static bool Application_isWindows =>
            Environment.OSVersion.Platform == PlatformID.Win32NT;

        private static string Quote(string s) => "\"" + s + "\"";

        private static string Tail(string s, int lines)
        {
            string[] all = s.Replace("\r", "").Split('\n');
            int start = Math.Max(0, all.Length - lines);
            return string.Join("\n", all, start, all.Length - start);
        }
    }
}
#endif
