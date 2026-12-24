#if UNITY_EDITOR
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

namespace HGSoft.GunsawMobile.Editor
{
    public sealed class GunsawAndroidBuildGuard : IPreprocessBuildWithReport
    {
        public int callbackOrder { get { return -1000; } }
        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform == BuildTarget.Android)
                GunsawMobileBuild.PrepareAndroid(false);
        }
    }

    public static class GunsawMobileBuild
    {
        public const string Company = "HGSoft";
        public const string Product = "Gunsaw Mobile";
        public const string Version = "0.3-mobile-v3.1.4";
        public const string PackageId = "com.hgsoft.gunsaw.androidport";
        public const int VersionCode = 13;
        static AndroidArchitecture currentArch = AndroidArchitecture.ARM64;
        static string ArchLabel => currentArch == AndroidArchitecture.ARMv7 ? "ARMv7" : "ARM64";
        static long MinimumFree
        {
            get
            {
                double gb;
                string env = Environment.GetEnvironmentVariable("HG_MIN_FREE_GB");
                if (!string.IsNullOrEmpty(env) && double.TryParse(env, System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out gb) && gb > 0)
                    return (long)(gb * 1024 * 1024 * 1024);
                return 6L * 1024L * 1024L * 1024L;
            }
        }
        const string IconPath = "Assets/GunsawMobile/Branding/GunsawOriginalIcon.png";

        [MenuItem("HGSoft/Gunsaw Mobile/Build/Android APK (Release)", priority = 0)]
        public static void BuildAndroidReleaseMenu() { BuildAndroid(false, false); }

        [MenuItem("HGSoft/Gunsaw Mobile/Build/Android APK (Development)", priority = 1)]
        public static void BuildAndroidDevelopmentMenu() { BuildAndroid(true, false); }

        [MenuItem("HGSoft/Gunsaw Mobile/Build/Validate Android Project", priority = 2)]
        public static void ValidateMenu()
        {
            try
            {
                PrepareAndroid(true);
                EditorUtility.DisplayDialog("Gunsaw Mobile", "Android build preflight: VALID", "OK");
            }
            catch (Exception ex)
            {
                Debug.LogError("[HG Gunsaw] Validation failed:\n" + ex);
                EditorUtility.DisplayDialog("Gunsaw Mobile - INVALID", ex.Message, "OK");
            }
        }

        [MenuItem("HGSoft/Gunsaw Mobile/Build/Clean Android IL2CPP Cache", priority = 10)]
        public static void CleanCacheMenu()
        {
            long deleted = CleanAndroidCaches();

            EditorUtility.DisplayDialog("Gunsaw Mobile", "정리: " + FormatBytes(deleted), "OK");
        }

        public static void BuildAndroidReleaseBatch()
        {
            bool ok = BuildAndroid(false, true);
            EditorApplication.Exit(ok ? 0 : 1);
        }

        [MenuItem("HGSoft/Gunsaw Mobile/Build/Android APKs ARM64 + ARMv7 (Release)", priority = 3)]
        public static void BuildAllArchMenu() { BuildAllArch(false); }

        public static void BuildAndroidAllArchBatch()
        {
            bool ok = BuildAllArch(true);
            EditorApplication.Exit(ok ? 0 : 1);
        }

        static bool BuildAllArch(bool batch)
        {
            bool ok = true;
            foreach (var arch in new[] { AndroidArchitecture.ARM64, AndroidArchitecture.ARMv7 })
            {
                currentArch = arch;
                ok = BuildAndroid(false, batch);
                if (!ok) break;
            }
            currentArch = AndroidArchitecture.ARM64;
            if (originalSubtarget != null) EditorUserBuildSettings.androidBuildSubtarget = originalSubtarget.Value;
            return ok;
        }

        public static void PrepareAndroid(bool verbose)
        {
            if (!Application.unityVersion.StartsWith("2021.1.23f1", StringComparison.Ordinal))
                Debug.LogWarning("[HG Gunsaw] 권장 Unity는 2021.1.23f1이야. 현재: " + Application.unityVersion);

            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new BuildFailedException("[HG Gunsaw] -nographics로는 빌드할 수 없어 (셰이더가 0개 컴파일되어 분홍 화면이 됨). -nographics 없이 실행해.");

            ConfigureEmbeddedAndroidTools(verbose);
            EnsureDiskSpace();
            ApplyPlayerSettings();
            ApplyOriginalIcon();
            ValidateScenes();
            ConfigureSigning();
            AssetDatabase.SaveAssets();

            if (verbose)
            {
            }
        }

        static bool BuildAndroid(bool development, bool batch)
        {
            try
            {
                if (EditorApplication.isCompiling)
                    throw new InvalidOperationException("Unity가 아직 스크립트를 컴파일 중이야.");

                if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                {
                    if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android))
                        throw new InvalidOperationException("Android 빌드 타깃 전환 실패.");
                }

                PrepareAndroid(true);

                string[] scenes = EnabledScenes();
                string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "Android"));
                Directory.CreateDirectory(outDir);
                string mode = development ? "Development" : "Release";
                string shortVersion = Version.Contains("mobile-") ? Version.Substring(Version.IndexOf("mobile-") + 7) : Version;
                string output = Path.Combine(outDir, "GunsawMobile-" + ArchLabel + "-" + shortVersion +
                                                     (development ? "-Development" : "") + ".apk");

                var options = new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = output,
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                    options = development ? BuildOptions.Development | BuildOptions.AllowDebugging : BuildOptions.None
                };

                DeleteGradleOut();
                BuildReport report = BuildPipeline.BuildPlayer(options);
                BuildSummary summary = report.summary;
                if (summary.result != BuildResult.Succeeded)
                {
                    Debug.LogWarning("[HG Gunsaw] build failed, retrying once with a clean Temp/gradleOut");
                    DeleteGradleOut();
                    report = BuildPipeline.BuildPlayer(options);
                    summary = report.summary;
                }

                if (summary.result != BuildResult.Succeeded)
                    throw new Exception("Android build result: " + summary.result +
                                        " / errors=" + summary.totalErrors +
                                        " / warnings=" + summary.totalWarnings);

                if (!batch)
                {
                    EditorUtility.RevealInFinder(output);
                    EditorUtility.DisplayDialog("Gunsaw Mobile", "APK 빌드 완료\n\n" + output, "OK");
                }
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError("[HG Gunsaw] Android build FAILED:\n" + ex);
                if (!batch) EditorUtility.DisplayDialog("Gunsaw Mobile - Build Failed", ex.Message, "OK");
                return false;
            }
        }

        static void DeleteGradleOut()
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "gradleOut"));
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
            catch (Exception e) { Debug.LogWarning("[HG Gunsaw] could not delete " + dir + ": " + e.Message); }
        }

        static MobileTextureSubtarget? originalSubtarget;

        static void ApplyPlayerSettings()
        {
            PlayerSettings.companyName = Company;
            PlayerSettings.productName = Product;
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, PackageId);

            PlayerSettings.Android.bundleVersionCode = VersionCode;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel23;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.targetArchitectures = currentArch;
            PlayerSettings.Android.forceInternetPermission = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.Android.optimizedFramePacing = false;
            PlayerSettings.Android.useAPKExpansionFiles = false;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.stripEngineCode = false;

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            EditorUserBuildSettings.buildAppBundle = false;

            if (originalSubtarget == null) originalSubtarget = EditorUserBuildSettings.androidBuildSubtarget;
            EditorUserBuildSettings.androidBuildSubtarget = currentArch == AndroidArchitecture.ARMv7
                ? MobileTextureSubtarget.ETC2 : originalSubtarget.Value;
            EditorUserBuildSettings.androidETC2Fallback = AndroidETC2Fallback.Quality32Bit;

            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
        }

        static void ApplyOriginalIcon()
        {
            var importer = AssetImporter.GetAtPath(IconPath) as TextureImporter;
            if (importer != null)
            {
                bool dirty = importer.textureType != TextureImporterType.Default || importer.mipmapEnabled;
                importer.textureType = TextureImporterType.Default;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                if (dirty) importer.SaveAndReimport();
            }

            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if (!icon) throw new FileNotFoundException("원본 Gunsaw 아이콘을 찾지 못했어: " + IconPath);

            int[] sizes = PlayerSettings.GetIconSizesForTargetGroup(BuildTargetGroup.Android);
            if (sizes != null && sizes.Length > 0)
            {
                Texture2D[] icons = new Texture2D[sizes.Length];
                for (int i = 0; i < icons.Length; i++) icons[i] = icon;
                PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Android, icons);
            }
        }

        static string[] EnabledScenes()
        {
            return EditorBuildSettings.scenes
                .Where(s => s.enabled && !string.IsNullOrEmpty(s.path))
                .Select(s => s.path)
                .ToArray();
        }

        static void ValidateScenes()
        {
            string[] scenes = EnabledScenes();
            if (scenes.Length != 23)
                throw new InvalidOperationException("원본 Scene은 23개여야 해. 현재 활성 Scene=" + scenes.Length);

            if (!scenes[0].EndsWith("/ViolenceWarning.unity", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("첫 Scene이 ViolenceWarning이 아니야: " + scenes[0]);

            foreach (string scene in scenes)
                if (!File.Exists(Path.GetFullPath(scene)))
                    throw new FileNotFoundException("Build Settings Scene 파일 없음", scene);
        }

        static void EnsureDiskSpace()
        {
            long free = ProjectDriveFree();
            if (free >= MinimumFree) return;

            Debug.LogWarning("[HG Gunsaw] 여유 공간이 " + FormatBytes(free) + "라 IL2CPP 캐시를 정리해.");
            CleanAndroidCaches();
            free = ProjectDriveFree();
            if (free < MinimumFree)
                throw new IOException("IL2CPP ARM64 빌드를 위한 공간이 부족해. 현재 " +
                                      FormatBytes(free) + ", 최소 권장 " + FormatBytes(MinimumFree) +
                                      ". Win32 오류 112 방지를 위해 공간을 더 확보해줘.");
        }

        static long CleanAndroidCaches()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string[] dirs =
            {
                Path.Combine(root, "Library", "Il2cppBuildCache", "Android"),
                Path.Combine(root, "Library", "il2cpp_android_arm64-v8a"),
                Path.Combine(root, "Library", "il2cpp_android_armeabi-v7a"),
                Path.Combine(root, "Library", "Bee", "Android"),
                Path.Combine(root, "Temp", "StagingArea"),
                Path.Combine(root, "Temp", "gradleOut"),
                Path.Combine(root, "Temp", "Il2Cpp")
            };

            long total = 0;
            foreach (string d in dirs)
            {
                if (!Directory.Exists(d)) continue;
                try
                {
                    total += DirectorySize(d);
                    foreach (string f in Directory.GetFiles(d, "*", SearchOption.AllDirectories))
                    {
                        try { File.SetAttributes(f, FileAttributes.Normal); } catch { }
                    }
                    Directory.Delete(d, true);
                }
                catch (Exception ex) { Debug.LogWarning("[HG Gunsaw] Cache cleanup skipped " + d + ": " + ex.Message); }
            }
            return total;
        }

        static void ConfigureEmbeddedAndroidTools(bool verbose)
        {
            string editorRoot = Path.GetDirectoryName(EditorApplication.applicationPath);
            string android = Path.Combine(editorRoot, "Data", "PlaybackEngines", "AndroidPlayer");
            string jdk = Path.Combine(android, "OpenJDK");
            string sdk = Path.Combine(android, "SDK");
            string ndk = Path.Combine(android, "NDK");

            if (!File.Exists(Path.Combine(jdk, "bin", Application.platform == RuntimePlatform.WindowsEditor ? "java.exe" : "java")))
                throw new FileNotFoundException("Unity 2021.1.23f1 Android OpenJDK가 없어: " + jdk);
            if (!Directory.Exists(sdk)) throw new DirectoryNotFoundException("Android SDK가 없어: " + sdk);
            if (!File.Exists(Path.Combine(ndk, "source.properties")))
                throw new FileNotFoundException("Android NDK가 없어: " + ndk);

            Environment.SetEnvironmentVariable("JAVA_HOME", jdk);
            Environment.SetEnvironmentVariable("ANDROID_HOME", sdk);
            Environment.SetEnvironmentVariable("ANDROID_SDK_ROOT", sdk);
            Environment.SetEnvironmentVariable("ANDROID_NDK_HOME", ndk);
            Environment.SetEnvironmentVariable("ANDROID_NDK_ROOT", ndk);

            Type t = null;
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                t = a.GetType("UnityEditor.Android.AndroidExternalToolsSettings", false);
                if (t != null) break;
            }
            if (t != null)
            {
                TrySetStaticString(t, "jdkRootPath", jdk);
                TrySetStaticString(t, "sdkRootPath", sdk);
                TrySetStaticString(t, "ndkRootPath", ndk);
            }

            if (verbose)
            {
                string revision = "unknown";
                foreach (string line in File.ReadAllLines(Path.Combine(ndk, "source.properties")))
                    if (line.TrimStart().StartsWith("Pkg.Revision")) revision = line.Split('=')[1].Trim();
            }
        }

        static void TrySetStaticString(Type t, string propertyName, string value)
        {
            try
            {
                PropertyInfo p = t.GetProperty(propertyName, BindingFlags.Public | BindingFlags.Static);
                if (p != null && p.CanWrite) p.SetValue(null, value, null);
            }
            catch (Exception ex) { Debug.LogWarning("[HG Gunsaw] Could not set " + propertyName + ": " + ex.Message); }
        }

        static void ConfigureSigning()
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Library", "HGAndroidSigning"));
            Directory.CreateDirectory(dir);
            string key = Path.Combine(dir, "hg-gunsaw-debug.keystore");

            if (!File.Exists(key))
            {
                string editorRoot = Path.GetDirectoryName(EditorApplication.applicationPath);
                string keytool = Path.Combine(editorRoot, "Data", "PlaybackEngines", "AndroidPlayer", "OpenJDK", "bin",
                    Application.platform == RuntimePlatform.WindowsEditor ? "keytool.exe" : "keytool");
                if (!File.Exists(keytool)) throw new FileNotFoundException("keytool 없음", keytool);

                var psi = new ProcessStartInfo
                {
                    FileName = keytool,
                    Arguments = "-genkeypair -keystore \"" + key + "\" -storepass android -alias androiddebugkey -keypass android " +
                                "-keyalg RSA -keysize 2048 -validity 10000 -dname \"CN=Gunsaw Mobile Debug,O=HGSoft,C=KR\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using (Process p = Process.Start(psi))
                {
                    string stdout = p.StandardOutput.ReadToEnd();
                    string stderr = p.StandardError.ReadToEnd();
                    p.WaitForExit();
                    if (p.ExitCode != 0 || !File.Exists(key))
                        throw new Exception("Android keystore 생성 실패:\n" + stdout + "\n" + stderr);
                }
            }

            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = key;
            PlayerSettings.Android.keystorePass = "android";
            PlayerSettings.Android.keyaliasName = "androiddebugkey";
            PlayerSettings.Android.keyaliasPass = "android";
        }

        static long ProjectDriveFree()
        {
            string root = Path.GetPathRoot(Path.GetFullPath(Application.dataPath));
            return string.IsNullOrEmpty(root) ? long.MaxValue : new DriveInfo(root).AvailableFreeSpace;
        }

        static long DirectorySize(string path)
        {
            long total = 0;
            try
            {
                foreach (string f in Directory.GetFiles(path, "*", SearchOption.AllDirectories))
                    try { total += new FileInfo(f).Length; } catch { }
            }
            catch { }
            return total;
        }

        static string FormatBytes(long bytes)
        {
            double n = bytes;
            string[] units = { "B", "KB", "MB", "GB", "TB" };
            int i = 0;
            while (n >= 1024.0 && i < units.Length - 1) { n /= 1024.0; i++; }
            return n.ToString("0.0") + " " + units[i];
        }
    }
}
#endif
