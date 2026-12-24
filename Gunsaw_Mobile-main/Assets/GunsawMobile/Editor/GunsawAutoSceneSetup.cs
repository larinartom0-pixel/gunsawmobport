#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HGSoft.GunsawMobile.Editor
{
    [InitializeOnLoad]
    public static class GunsawAutoSceneSetup
    {
        public const string BootstrapScenePath =
            "Assets/GunsawMobile/Generated/GunsawMobile_Bootstrap.unity";

        private const string GeneratedDir =
            "Assets/GunsawMobile/Generated";

        private const string SessionKey =
            "HGSoft.GunsawMobile.AutoSceneSetup.V2.Done";

        static GunsawAutoSceneSetup()
        {
            EditorApplication.delayCall += AutoSetupOnce;
        }

        private static void AutoSetupOnce()
        {
            if (SessionState.GetBool(SessionKey, false))
                return;

            SessionState.SetBool(SessionKey, true);

            try
            {
                EnsureBuildScenes(true, false);
            }
            catch (Exception ex)
            {
                Debug.LogError("[HGSoft Auto Scene V2] 자동 Scene 설정 실패:\n" + ex);
            }
        }

        [MenuItem("HGSoft/Gunsaw Mobile/Build/Auto Configure Build Scenes", priority = 119)]
        public static void ConfigureFromMenu()
        {
            string[] scenes = EnsureBuildScenes(true, true);

            EditorUtility.DisplayDialog(
                "Gunsaw Mobile - Auto Build Scenes",
                "Build Settings 자동 설정 완료\n\n" +
                "활성 Scene: " + scenes.Length + "\n" +
                string.Join("\n", scenes),
                "OK");
        }

        [MenuItem("HGSoft/Gunsaw Mobile/Build/Create or Repair Bootstrap Scene", priority = 120)]
        public static void RepairBootstrapFromMenu()
        {
            try
            {
                EnsureGeneratedDirectory();
                EnsureBootstrapScene();

                EditorUtility.DisplayDialog(
                    "Gunsaw Mobile - Bootstrap",
                    "Bootstrap Scene 생성/복구 완료:\n" + BootstrapScenePath,
                    "OK");
            }
            catch (Exception ex)
            {
                Debug.LogError("[HGSoft Auto Scene V2] Bootstrap 생성 실패:\n" + ex);
                EditorUtility.DisplayDialog(
                    "Gunsaw Mobile - Bootstrap Failed",
                    ex.ToString(),
                    "OK");
            }
        }

        public static string[] EnsureBuildScenes(bool allowBootstrap, bool log)
        {
            AssetDatabase.Refresh();

            List<string> realScenes = FindProjectScenes(false);

            if (realScenes.Count > 0)
            {
                SetBuildScenes(realScenes);

                if (log)
                {
                }

                return realScenes.ToArray();
            }

            if (!allowBootstrap)
                return new string[0];

            EnsureGeneratedDirectory();
            EnsureBootstrapScene();

            List<string> bootstrap = new List<string> { BootstrapScenePath };
            SetBuildScenes(bootstrap);

            Debug.LogWarning(
                "[HGSoft Auto Scene V2] 실제 추출된 .unity Scene이 없어서 " +
                "임시 Bootstrap Scene을 사용해.\n" +
                "APK 빌드 파이프라인 확인용이며 원본 Gunsaw 맵은 아니야.\n" +
                "실제 .unity Scene을 Assets에 넣으면 다음 빌드부터 자동으로 그 Scene들을 등록해.");

            return bootstrap.ToArray();
        }

        public static bool HasRealScenes()
        {
            return FindProjectScenes(false).Count > 0;
        }

        private static List<string> FindProjectScenes(bool includeBootstrap)
        {
            string[] guids = AssetDatabase.FindAssets("t:Scene", new[] { "Assets" });
            var paths = new List<string>();

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path))
                    continue;

                path = path.Replace('\\', '/');

                if (!path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (!includeBootstrap &&
                    string.Equals(path, BootstrapScenePath, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (path.StartsWith(
                    GeneratedDir + "/RecoveredUntitled_",
                    StringComparison.OrdinalIgnoreCase))
                    continue;

                paths.Add(path);
            }

            return paths
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(ScenePriority)
                .ThenBy(p => p, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static int ScenePriority(string path)
        {
            string file = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();

            if (file.Contains("warning")) return 0;
            if (file.Contains("menu")) return 1;
            if (file.Contains("title")) return 1;
            if (file.Contains("tutorial")) return 2;
            if (file.Contains("levelselect")) return 3;
            if (file.Contains("campaign")) return 10;
            if (file.Contains("level")) return 20;

            return 50;
        }

        private static void SetBuildScenes(List<string> paths)
        {
            EditorBuildSettings.scenes = paths
                .Select(path => new EditorBuildSettingsScene(path, true))
                .ToArray();

            AssetDatabase.SaveAssets();
        }

        private static void EnsureGeneratedDirectory()
        {
            if (!Directory.Exists(GeneratedDir))
                Directory.CreateDirectory(GeneratedDir);
        }

        private static void EnsureBootstrapScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(BootstrapScenePath) != null)
                return;

            EnsureGeneratedDirectory();

            Scene reusableEmptyUntitled = default(Scene);

            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene loaded = SceneManager.GetSceneAt(i);

                if (!loaded.IsValid() || !loaded.isLoaded)
                    continue;

                if (!string.IsNullOrEmpty(loaded.path))
                    continue;

                GameObject[] roots = loaded.GetRootGameObjects();

                if (roots.Length == 0 && !reusableEmptyUntitled.IsValid())
                {
                    reusableEmptyUntitled = loaded;
                    continue;
                }

                string backupPath = MakeUniqueRecoveryScenePath();

                if (!EditorSceneManager.SaveScene(loaded, backupPath, false))
                {
                    throw new InvalidOperationException(
                        "저장되지 않은 Untitled Scene을 자동 백업하지 못했어: " +
                        loaded.name);
                }

                Debug.LogWarning(
                    "[HGSoft Auto Scene V2] 저장되지 않은 Scene의 내용을 보호하기 위해 자동 저장했어:\n" +
                    backupPath);
            }

            Scene bootstrapScene;

            if (reusableEmptyUntitled.IsValid())
            {
                bootstrapScene = reusableEmptyUntitled;
            }
            else
            {
                bootstrapScene = EditorSceneManager.NewScene(
                    NewSceneSetup.EmptyScene,
                    NewSceneMode.Additive);
            }

            PopulateBootstrapScene(bootstrapScene);

            if (!EditorSceneManager.SaveScene(
                bootstrapScene,
                BootstrapScenePath,
                false))
            {
                throw new InvalidOperationException(
                    "Bootstrap Scene을 저장하지 못했어: " +
                    BootstrapScenePath);
            }

            if (!reusableEmptyUntitled.IsValid())
                EditorSceneManager.CloseScene(bootstrapScene, true);

            AssetDatabase.ImportAsset(BootstrapScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static void PopulateBootstrapScene(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects();

            if (roots.Any(go => go.name == "HGSoft Gunsaw Mobile Recovery Bootstrap"))
                return;

            GameObject cameraGo = roots.FirstOrDefault(
                go => go.CompareTag("MainCamera"));

            if (cameraGo == null)
            {
                cameraGo = new GameObject("Main Camera");
                Camera cam = cameraGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                cameraGo.tag = "MainCamera";
                SceneManager.MoveGameObjectToScene(cameraGo, scene);
            }
            else if (cameraGo.GetComponent<Camera>() == null)
            {
                Camera cam = cameraGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
            }

            GameObject bootstrap =
                new GameObject("HGSoft Gunsaw Mobile Recovery Bootstrap");

            bootstrap.AddComponent<GunsawRecoveryBootstrapNotice>();
            SceneManager.MoveGameObjectToScene(bootstrap, scene);
        }

        private static string MakeUniqueRecoveryScenePath()
        {
            string basePath =
                GeneratedDir + "/RecoveredUntitled_" +
                DateTime.Now.ToString("yyyyMMdd_HHmmss") +
                ".unity";

            return AssetDatabase.GenerateUniqueAssetPath(basePath);
        }
    }
}
#endif
