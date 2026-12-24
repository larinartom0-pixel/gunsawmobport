#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Process = System.Diagnostics.Process;
using ProcessStartInfo = System.Diagnostics.ProcessStartInfo;

[InitializeOnLoad]
public sealed class HGGunsawMobileProjectSigning : IPreprocessBuildWithReport
{
    private const string Alias = "androiddebugkey";
    private const string Password = "android";
    private const string FolderName = "HGSoftGunsawMobile";
    private const string BaseFileName = "gunsaw-mobile-debug.keystore";

    public int callbackOrder => -10000;

    static HGGunsawMobileProjectSigning()
    {
        EditorApplication.delayCall += ApplyOnEditorStart;
    }

    public void OnPreprocessBuild(BuildReport report)
    {
        if (report == null || report.summary.platform != BuildTarget.Android)
            return;

        EnsureProjectLocalSigning(true);
    }

    private static void ApplyOnEditorStart()
    {
        try
        {
            EnsureProjectLocalSigning(false);
        }
        catch (Exception ex)
        {
            UnityEngine.Debug.LogWarning("[HGSoft Gunsaw Mobile] Project-local signing bootstrap skipped: " + ex.Message);
        }
    }

    private static void EnsureProjectLocalSigning(bool failBuildOnError)
    {
        try
        {
            string keytool = FindKeytool();
            if (string.IsNullOrEmpty(keytool) || !File.Exists(keytool))
                throw new BuildFailedException("[HGSoft Gunsaw Mobile] keytool.exe was not found in Unity's OpenJDK or JAVA_HOME.");

            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Library", FolderName));
            Directory.CreateDirectory(dir);

            string keystore = Path.Combine(dir, BaseFileName);
            if (!ValidateKeystore(keytool, keystore))
            {
                if (File.Exists(keystore))
                {
                    string bad = Path.Combine(dir, "gunsaw-mobile-debug.invalid-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".keystore");
                    try { File.Move(keystore, bad); }
                    catch { keystore = Path.Combine(dir, "gunsaw-mobile-debug-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".keystore"); }
                }

                CreateKeystore(keytool, keystore);
                if (!ValidateKeystore(keytool, keystore))
                    throw new BuildFailedException("[HGSoft Gunsaw Mobile] Project-local keystore was created but could not be validated: " + keystore);
            }

            string unityPath = keystore.Replace('\\', '/');
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = unityPath;
            PlayerSettings.Android.keystorePass = Password;
            PlayerSettings.Android.keyaliasName = Alias;
            PlayerSettings.Android.keyaliasPass = Password;
        }
        catch (Exception ex)
        {
            if (failBuildOnError)
            {
                if (ex is BuildFailedException)
                    throw;
                throw new BuildFailedException("[HGSoft Gunsaw Mobile] Failed to configure project-local Android signing: " + ex.Message);
            }

            throw;
        }
    }

    private static string FindKeytool()
    {
        string editorDir = Path.GetDirectoryName(EditorApplication.applicationPath);
        if (!string.IsNullOrEmpty(editorDir))
        {
            string bundled = Path.Combine(editorDir, "Data", "PlaybackEngines", "AndroidPlayer", "OpenJDK", "bin", "keytool.exe");
            if (File.Exists(bundled))
                return bundled;
        }

        string javaHome = Environment.GetEnvironmentVariable("JAVA_HOME");
        if (!string.IsNullOrEmpty(javaHome))
        {
            string envTool = Path.Combine(javaHome, "bin", "keytool.exe");
            if (File.Exists(envTool))
                return envTool;
        }

        string unity2021 = @"C:\Program Files\Unity\Hub\Editor\2021.1.23f1\Editor\Data\PlaybackEngines\AndroidPlayer\OpenJDK\bin\keytool.exe";
        if (File.Exists(unity2021))
            return unity2021;

        return null;
    }

    private static bool ValidateKeystore(string keytool, string keystore)
    {
        if (string.IsNullOrEmpty(keystore) || !File.Exists(keystore))
            return false;

        ProcessStartInfo psi = NewProcessInfo(keytool,
            "-list -keystore \"" + keystore + "\" -storepass " + Password + " -alias " + Alias);

        using (Process p = Process.Start(psi))
        {
            if (p == null)
                return false;
            string stdout = p.StandardOutput.ReadToEnd();
            string stderr = p.StandardError.ReadToEnd();
            p.WaitForExit();
            if (p.ExitCode != 0)
            {
                UnityEngine.Debug.LogWarning("[HGSoft Gunsaw Mobile] Project-local keystore validation failed; a fresh key will be used.\n" + stderr + stdout);
                return false;
            }
            return true;
        }
    }

    private static void CreateKeystore(string keytool, string keystore)
    {
        string args =
            "-genkeypair" +
            " -keystore \"" + keystore + "\"" +
            " -storepass " + Password +
            " -keypass " + Password +
            " -alias " + Alias +
            " -dname \"CN=Android Debug,O=Android,C=US\"" +
            " -keyalg RSA -keysize 2048 -validity 10000 -storetype JKS -noprompt";

        ProcessStartInfo psi = NewProcessInfo(keytool, args);
        using (Process p = Process.Start(psi))
        {
            if (p == null)
                throw new BuildFailedException("[HGSoft Gunsaw Mobile] Failed to start keytool.exe.");
            string stdout = p.StandardOutput.ReadToEnd();
            string stderr = p.StandardError.ReadToEnd();
            p.WaitForExit();
            if (p.ExitCode != 0 || !File.Exists(keystore))
                throw new BuildFailedException("[HGSoft Gunsaw Mobile] keytool failed while creating project-local keystore.\n" + stderr + stdout);
        }
    }

    private static ProcessStartInfo NewProcessInfo(string fileName, string arguments)
    {
        return new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = Path.GetDirectoryName(fileName)
        };
    }
}
#endif
