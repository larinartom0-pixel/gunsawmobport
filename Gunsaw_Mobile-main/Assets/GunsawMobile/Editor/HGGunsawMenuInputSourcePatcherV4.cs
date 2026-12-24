#if UNITY_EDITOR
using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace HGSoft.GunsawMobile.Editor
{
    [InitializeOnLoad]
    public static class HGGunsawMenuInputSourcePatcherV4
    {
        private const string MainMenuPath = "Assets/Scripts/Assembly-CSharp/MainMenuManager.cs";
        private const string MissionManagerPath = "Assets/Scripts/Assembly-CSharp/MissionManager.cs";
        private const string ViolencePath = "Assets/Scripts/Assembly-CSharp/ViolenceScreen.cs";

        static HGGunsawMenuInputSourcePatcherV4()
        {
            EditorApplication.delayCall += AutoPatch;
        }

        [MenuItem("HGSoft/Gunsaw Mobile/Build/Apply Menu Touch Input Patch (FIX4)", priority = -90)]
        public static void PatchMenu()
        {
            int count = PatchAll();
            EditorUtility.DisplayDialog(
                "Gunsaw Mobile - Menu Input FIX4",
                "수정된 원본 스크립트: " + count + "개\n\nLevelSelect의 A/D/SPACE 입력이 HGInput의 모바일 D패드/SELECT 버튼을 받도록 연결했어.",
                "OK");
        }

        private static void AutoPatch()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += AutoPatch;
                return;
            }

            try { PatchAll(); }
            catch (Exception ex) { Debug.LogWarning("[HG Gunsaw Menu FIX4] " + ex.Message); }
        }

        private static int PatchAll()
        {
            int changed = 0;
            changed += PatchKeyboardFile(MainMenuPath, false);
            changed += PatchKeyboardFile(MissionManagerPath, true);
            changed += PatchViolenceScreen(ViolencePath);

            if (changed > 0)
            {
                AssetDatabase.Refresh();
            }
            return changed;
        }

        private static int PatchKeyboardFile(string assetPath, bool missionManager)
        {
            string fullPath = ToFullPath(assetPath);
            if (!File.Exists(fullPath))
                return 0;

            string before = File.ReadAllText(fullPath);
            string after = before;

            after = Regex.Replace(after,
                @"(?<![A-Za-z0-9_])Input\.GetKeyDown\(",
                "HGInput.GetKeyDown(");
            after = Regex.Replace(after,
                @"(?<![A-Za-z0-9_])Input\.GetKey\(",
                "HGInput.GetKey(");

            if (missionManager &&
                after.Contains("if (HGInput.GetKeyDown(KeyCode.Return))") &&
                !after.Contains("HGInput.GetKeyDown(KeyCode.Return) || HGInput.GetKeyDown(KeyCode.Space)"))
            {
                after = after.Replace(
                    "if (HGInput.GetKeyDown(KeyCode.Return))",
                    "if (HGInput.GetKeyDown(KeyCode.Return) || HGInput.GetKeyDown(KeyCode.Space))");
            }

            if (after == before)
                return 0;

            File.WriteAllText(fullPath, after);
            return 1;
        }

        private static int PatchViolenceScreen(string assetPath)
        {
            string fullPath = ToFullPath(assetPath);
            if (!File.Exists(fullPath))
                return 0;

            string before = File.ReadAllText(fullPath);
            string after = before;
            if (after.Contains("if (Input.anyKeyDown)") &&
                !after.Contains("Input.touchCount > 0"))
            {
                after = after.Replace(
                    "if (Input.anyKeyDown)",
                    "if (Input.anyKeyDown || Input.touchCount > 0)");
            }

            if (after == before)
                return 0;

            File.WriteAllText(fullPath, after);
            return 1;
        }

        private static string ToFullPath(string assetPath)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            return Path.Combine(projectRoot, assetPath.Replace('/', Path.DirectorySeparatorChar));
        }
    }
}
#endif
