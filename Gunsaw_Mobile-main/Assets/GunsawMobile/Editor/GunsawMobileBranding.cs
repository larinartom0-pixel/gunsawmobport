#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace HGSoft.GunsawMobile.Editor
{
    [InitializeOnLoad]
    public static class GunsawMobileBranding
    {
        public const string CompanyName = "HGSoft";
        public const string ProductName = "Gunsaw Mobile";
        public const string Version = "0.3-mobile-v3.0";
        public const string AndroidPackageName = "com.hgsoft.gunsaw.androidport";
        public const int AndroidVersionCode = 8;

        private const string SessionKey = "HGSoft.GunsawMobile.BrandingApplied";

        static GunsawMobileBranding()
        {
            EditorApplication.delayCall += ApplyOncePerEditorSession;
        }

        private static void ApplyOncePerEditorSession()
        {
            if (SessionState.GetBool(SessionKey, false))
                return;

            SessionState.SetBool(SessionKey, true);
            Apply(false);
        }

        [MenuItem("HGSoft/Gunsaw Mobile/Apply Player Settings")]
        public static void ApplyFromMenu()
        {
            Apply(true);
        }

        public static void ApplyFromCommandLine()
        {
            Apply(true);
        }

        private static void Apply(bool log)
        {
            bool changed = false;

            if (PlayerSettings.companyName != CompanyName)
            {
                PlayerSettings.companyName = CompanyName;
                changed = true;
            }

            if (PlayerSettings.productName != ProductName)
            {
                PlayerSettings.productName = ProductName;
                changed = true;
            }

            if (PlayerSettings.bundleVersion != Version)
            {
                PlayerSettings.bundleVersion = Version;
                changed = true;
            }

            string currentIdentifier = PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.Android);
            if (currentIdentifier != AndroidPackageName)
            {
                PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, AndroidPackageName);
                changed = true;
            }

            if (PlayerSettings.Android.bundleVersionCode != AndroidVersionCode)
            {
                PlayerSettings.Android.bundleVersionCode = AndroidVersionCode;
                changed = true;
            }

            if (changed)
            {
                AssetDatabase.SaveAssets();
            }

            if (log || changed)
            {
            }
        }
    }
}
#endif
