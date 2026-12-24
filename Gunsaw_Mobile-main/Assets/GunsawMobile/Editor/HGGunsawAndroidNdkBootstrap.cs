#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace HGSoft.GunsawMobile.Editor
{
    [InitializeOnLoad]
    internal static class HGGunsawAndroidNdkBootstrap
    {
        private static bool appliedThisDomain;

        static HGGunsawAndroidNdkBootstrap()
        {
            EditorApplication.delayCall += ApplyDelayed;
        }

        private static void ApplyDelayed()
        {
            TryApply(false);
        }

        [MenuItem("HGSoft/Gunsaw Mobile/Repair Android Toolchain Paths")]
        private static void RepairMenu()
        {
            TryApply(true);
        }

        internal static void EnsureForBuild()
        {
            ConfigureBundledToolchain(true);
        }

        private static void TryApply(bool verbose)
        {
            if (appliedThisDomain && !verbose)
                return;

            try
            {
                ConfigureBundledToolchain(verbose);
                appliedThisDomain = true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[HGSoft Gunsaw Mobile] Android toolchain bootstrap skipped: " + ex.Message);
            }
        }

        private static void ConfigureBundledToolchain(bool verbose)
        {
            string editorDir = Path.GetDirectoryName(EditorApplication.applicationPath);
            if (string.IsNullOrEmpty(editorDir))
                throw new BuildFailedException("[HGSoft Gunsaw Mobile] Could not resolve the Unity Editor directory.");

            string androidPlayer = Path.Combine(editorDir, "Data", "PlaybackEngines", "AndroidPlayer");
            string jdk = Path.Combine(androidPlayer, "OpenJDK");
            string sdk = Path.Combine(androidPlayer, "SDK");
            string ndk = Path.Combine(androidPlayer, "NDK");
            string gradle = Path.Combine(androidPlayer, "Tools", "gradle");

            ValidateJdk(jdk);
            ValidateSdk(sdk);
            ValidateNdk(ndk);
            ValidateGradle(gradle);

            AndroidExternalToolsSettings.jdkRootPath = Normalize(jdk);
            AndroidExternalToolsSettings.sdkRootPath = Normalize(sdk);
            AndroidExternalToolsSettings.ndkRootPath = Normalize(ndk);
            AndroidExternalToolsSettings.gradlePath = Normalize(gradle);

            ApplyEnvironment(jdk, sdk, ndk);

            string actualJdk = AndroidExternalToolsSettings.jdkRootPath;
            string actualSdk = AndroidExternalToolsSettings.sdkRootPath;
            string actualNdk = AndroidExternalToolsSettings.ndkRootPath;
            string actualGradle = AndroidExternalToolsSettings.gradlePath;

            if (!SamePath(actualJdk, jdk))
                throw new BuildFailedException("[HGSoft Gunsaw Mobile] Unity did not retain the JDK path. Retained='" + actualJdk + "'.");
            if (!SamePath(actualSdk, sdk))
                throw new BuildFailedException("[HGSoft Gunsaw Mobile] Unity did not retain the SDK path. Retained='" + actualSdk + "'.");
            if (!SamePath(actualNdk, ndk))
                throw new BuildFailedException("[HGSoft Gunsaw Mobile] Unity did not retain the NDK path. Retained='" + actualNdk + "'.");
            if (!SamePath(actualGradle, gradle))
                throw new BuildFailedException("[HGSoft Gunsaw Mobile] Unity did not retain the Gradle path. Retained='" + actualGradle + "'.");

            if (verbose || !appliedThisDomain)
            {
            }
        }

        private static void ValidateJdk(string root)
        {
            if (!File.Exists(Path.Combine(root, "bin", "java.exe")) ||
                !File.Exists(Path.Combine(root, "bin", "javac.exe")))
                throw new BuildFailedException("[HGSoft Gunsaw Mobile] Bundled OpenJDK is missing or incomplete: " + root);
        }

        private static void ValidateSdk(string root)
        {
            if (!Directory.Exists(root) || !File.Exists(Path.Combine(root, "platform-tools", "adb.exe")))
                throw new BuildFailedException("[HGSoft Gunsaw Mobile] Bundled Android SDK is missing or incomplete: " + root);
        }

        private static void ValidateNdk(string root)
        {
            string ndkBuild = Path.Combine(root, "ndk-build.cmd");
            if (!Directory.Exists(root) || !File.Exists(ndkBuild))
                throw new BuildFailedException("[HGSoft Gunsaw Mobile] Bundled Android NDK is missing or incomplete: " + root);

            string rev = ReadNdkRevision(root);
            if (!string.IsNullOrEmpty(rev) && !rev.StartsWith("21.", StringComparison.OrdinalIgnoreCase))
            {
                Debug.LogWarning("[HGSoft Gunsaw Mobile] Unity 2021.1 normally uses NDK r21d, but bundled NDK reports " + rev + ". The bundled NDK will still be used.");
            }
        }

        private static void ValidateGradle(string root)
        {
            if (!Directory.Exists(root))
                throw new BuildFailedException("[HGSoft Gunsaw Mobile] Bundled Gradle directory is missing: " + root);

            string launcher = FindGradleLauncher(root);
            if (string.IsNullOrEmpty(launcher))
                throw new BuildFailedException("[HGSoft Gunsaw Mobile] Gradle launcher JAR was not found under: " + root);
        }

        private static string FindGradleLauncher(string gradleRoot)
        {
            try
            {
                string lib = Path.Combine(gradleRoot, "lib");
                if (!Directory.Exists(lib))
                    return string.Empty;

                string[] files = Directory.GetFiles(lib, "gradle-launcher-*.jar", SearchOption.TopDirectoryOnly);
                if (files != null && files.Length > 0)
                {
                    Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                    return files[files.Length - 1];
                }
            }
            catch
            {
            }

            return string.Empty;
        }

        private static string ReadNdkRevision(string ndk)
        {
            try
            {
                string file = Path.Combine(ndk, "source.properties");
                if (!File.Exists(file))
                    return "revision unknown";

                string[] lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (!line.StartsWith("Pkg.Revision", StringComparison.OrdinalIgnoreCase))
                        continue;
                    int eq = line.IndexOf('=');
                    if (eq >= 0 && eq + 1 < line.Length)
                        return "Pkg.Revision=" + line.Substring(eq + 1).Trim();
                }
            }
            catch
            {
            }

            return "revision unknown";
        }

        private static void ApplyEnvironment(string jdk, string sdk, string ndk)
        {
            jdk = Normalize(jdk);
            sdk = Normalize(sdk);
            ndk = Normalize(ndk);

            Environment.SetEnvironmentVariable("JAVA_HOME", jdk);
            Environment.SetEnvironmentVariable("ANDROID_HOME", sdk);
            Environment.SetEnvironmentVariable("ANDROID_SDK_ROOT", sdk);
            Environment.SetEnvironmentVariable("ANDROID_NDK_HOME", ndk);
            Environment.SetEnvironmentVariable("ANDROID_NDK_ROOT", ndk);

            string jdkBin = Path.Combine(jdk, "bin");
            string path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            if (path.IndexOf(jdkBin, StringComparison.OrdinalIgnoreCase) < 0)
                Environment.SetEnvironmentVariable("PATH", jdkBin + Path.PathSeparator + path);
        }

        private static string Normalize(string path)
        {
            if (string.IsNullOrEmpty(path))
                return string.Empty;
            try
            {
                return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }
            catch
            {
                return path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }
        }

        private static bool SamePath(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b))
                return false;
            return string.Equals(Normalize(a), Normalize(b), StringComparison.OrdinalIgnoreCase);
        }
    }

    internal sealed class HGGunsawAndroidNdkBuildGuard : IPreprocessBuildWithReport
    {
        public int callbackOrder { get { return -20000; } }

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report == null || report.summary.platform != BuildTarget.Android)
                return;

            HGGunsawAndroidNdkBootstrap.EnsureForBuild();
        }
    }
}
#endif
