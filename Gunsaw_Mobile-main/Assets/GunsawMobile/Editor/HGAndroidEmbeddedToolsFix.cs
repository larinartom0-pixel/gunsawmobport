#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace HGSoft.GunsawMobile.Editor
{
    [InitializeOnLoad]
    public static class HGAndroidEmbeddedToolsFix
    {
        private const string SessionKey = "HGSoft.Gunsaw.AndroidToolsFix.v1";

        public static string EditorRoot
        {
            get
            {
                return Path.GetDirectoryName(EditorApplication.applicationPath);
            }
        }

        public static string AndroidPlayerRoot =>
            Path.Combine(EditorRoot, "Data", "PlaybackEngines", "AndroidPlayer");

        public static string JdkPath =>
            Path.Combine(AndroidPlayerRoot, "OpenJDK");

        public static string SdkPath =>
            Path.Combine(AndroidPlayerRoot, "SDK");

        public static string NdkPath =>
            Path.Combine(AndroidPlayerRoot, "NDK");

        static HGAndroidEmbeddedToolsFix()
        {
            EditorApplication.delayCall += AutoRepairOnce;
        }

        private static void AutoRepairOnce()
        {
            if (SessionState.GetBool(SessionKey, false))
                return;

            SessionState.SetBool(SessionKey, true);

            try
            {
                Repair(false);
            }
            catch (Exception ex)
            {
                Debug.LogError("[HGSoft Android Tools] 자동 경로 복구 실패:\n" + ex);
            }
        }

        [MenuItem("HGSoft/Gunsaw Mobile/Android Tools/Repair Embedded JDK SDK NDK Paths", priority = 200)]
        public static void RepairFromMenu()
        {
            try
            {
                Repair(true);
            }
            catch (Exception ex)
            {
                Debug.LogError("[HGSoft Android Tools] 경로 복구 실패:\n" + ex);
                EditorUtility.DisplayDialog(
                    "HGSoft Android Tools - Failed",
                    ex.ToString(),
                    "OK");
            }
        }

        [MenuItem("HGSoft/Gunsaw Mobile/Android Tools/Validate Embedded Android Tools", priority = 201)]
        public static void ValidateFromMenu()
        {
            string report = BuildValidationReport();

            EditorUtility.DisplayDialog(
                "HGSoft Android Tools",
                report,
                "OK");
        }

        public static void Repair(bool showDialog)
        {
            string problems = ValidateFolders();

            if (!string.IsNullOrEmpty(problems))
            {
                throw new DirectoryNotFoundException(
                    "Unity의 내장 Android 도구 폴더를 확인할 수 없어.\n\n" +
                    problems +
                    "\n실행 중인 Unity:\n" + EditorApplication.applicationPath);
            }

            Type settingsType = FindAndroidExternalToolsSettingsType();
            if (settingsType == null)
            {
                throw new TypeLoadException(
                    "UnityEditor.Android.AndroidExternalToolsSettings 타입을 찾지 못했어.\n" +
                    "Android Build Support가 이 Unity Editor에 정상 설치됐는지 확인해줘.");
            }

            SetStaticStringProperty(settingsType, "jdkRootPath", JdkPath);
            SetStaticStringProperty(settingsType, "sdkRootPath", SdkPath);
            SetStaticStringProperty(settingsType, "ndkRootPath", NdkPath);

            AssetDatabase.SaveAssets();

            string report = BuildValidationReport();

            if (showDialog)
            {
                EditorUtility.DisplayDialog(
                    "HGSoft Android Tools - Repaired",
                    "Unity 내장 JDK / SDK / NDK 경로로 다시 연결했어.\n\n" +
                    report,
                    "OK");
            }
        }

        public static bool RepairForBuild(out string error)
        {
            error = null;

            try
            {
                Repair(false);

                string folders = ValidateFolders();
                if (!string.IsNullOrEmpty(folders))
                {
                    error = folders;
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                error = ex.ToString();
                return false;
            }
        }

        private static string ValidateFolders()
        {
            string result = "";

            if (!Directory.Exists(JdkPath))
                result += "JDK 없음: " + JdkPath + "\n";

            if (!Directory.Exists(SdkPath))
                result += "SDK 없음: " + SdkPath + "\n";

            if (!Directory.Exists(NdkPath))
                result += "NDK 없음: " + NdkPath + "\n";

            string ndkProps = Path.Combine(NdkPath, "source.properties");
            if (Directory.Exists(NdkPath) && !File.Exists(ndkProps))
                result += "NDK source.properties 없음: " + ndkProps + "\n";

            return result.TrimEnd();
        }

        private static Type FindAndroidExternalToolsSettingsType()
        {
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type type = asm.GetType(
                    "UnityEditor.Android.AndroidExternalToolsSettings",
                    false);

                if (type != null)
                    return type;
            }

            string[] names =
            {
                "UnityEditor.Android.Extensions",
                "UnityEditor.Android.Extensions.Common"
            };

            foreach (string name in names)
            {
                try
                {
                    Assembly asm = Assembly.Load(name);
                    Type type = asm.GetType(
                        "UnityEditor.Android.AndroidExternalToolsSettings",
                        false);

                    if (type != null)
                        return type;
                }
                catch
                {
                }
            }

            return null;
        }

        private static void SetStaticStringProperty(
            Type type,
            string propertyName,
            string value)
        {
            PropertyInfo prop = type.GetProperty(
                propertyName,
                BindingFlags.Public | BindingFlags.Static);

            if (prop == null || !prop.CanWrite)
            {
                throw new MissingMemberException(
                    type.FullName,
                    propertyName);
            }

            prop.SetValue(null, value, null);
        }

        private static string GetStaticStringProperty(
            Type type,
            string propertyName)
        {
            if (type == null)
                return "(AndroidExternalToolsSettings not loaded)";

            PropertyInfo prop = type.GetProperty(
                propertyName,
                BindingFlags.Public | BindingFlags.Static);

            if (prop == null || !prop.CanRead)
                return "(property unavailable)";

            object value = prop.GetValue(null, null);
            return value == null ? "(null)" : value.ToString();
        }

        private static string GetNdkRevision()
        {
            string file = Path.Combine(NdkPath, "source.properties");

            if (!File.Exists(file))
                return "(unknown)";

            try
            {
                string line = File.ReadAllLines(file)
                    .FirstOrDefault(x =>
                        x.TrimStart().StartsWith(
                            "Pkg.Revision",
                            StringComparison.OrdinalIgnoreCase));

                if (string.IsNullOrEmpty(line))
                    return "(unknown)";

                int equals = line.IndexOf('=');
                return equals >= 0
                    ? line.Substring(equals + 1).Trim()
                    : line.Trim();
            }
            catch
            {
                return "(read failed)";
            }
        }

        private static string BuildValidationReport()
        {
            Type type = FindAndroidExternalToolsSettingsType();

            return
                "Unity: " + Application.unityVersion + "\n\n" +
                "Expected JDK:\n" + JdkPath + "\n" +
                "Exists: " + Directory.Exists(JdkPath) + "\n\n" +
                "Expected SDK:\n" + SdkPath + "\n" +
                "Exists: " + Directory.Exists(SdkPath) + "\n\n" +
                "Expected NDK:\n" + NdkPath + "\n" +
                "Exists: " + Directory.Exists(NdkPath) + "\n" +
                "NDK Revision: " + GetNdkRevision() + "\n\n" +
                "Unity current JDK:\n" +
                GetStaticStringProperty(type, "jdkRootPath") + "\n\n" +
                "Unity current SDK:\n" +
                GetStaticStringProperty(type, "sdkRootPath") + "\n\n" +
                "Unity current NDK:\n" +
                GetStaticStringProperty(type, "ndkRootPath");
        }
    }

    public sealed class HGAndroidEmbeddedToolsBuildGuard :
        IPreprocessBuildWithReport
    {
        public int callbackOrder => -10000;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.Android)
                return;

            string error;
            if (!HGAndroidEmbeddedToolsFix.RepairForBuild(out error))
            {
                throw new BuildFailedException(
                    "[HGSoft Android Tools] Android 빌드 도구 경로 자동 복구에 실패했어.\n\n" +
                    error);
            }
        }
    }
}
#endif
