using UnityEngine;

public sealed class GunsawRecoveryBootstrapNotice : MonoBehaviour
{
    private GUIStyle titleStyle;
    private GUIStyle bodyStyle;

    private void Awake()
    {
        DontDestroyOnLoad(gameObject);
    }

    private void OnGUI()
    {
        EnsureStyles();

        float width = Mathf.Min(Screen.width - 48f, 860f);
        Rect box = new Rect(
            (Screen.width - width) * 0.5f,
            Mathf.Max(30f, Screen.height * 0.18f),
            width,
            Mathf.Min(430f, Screen.height * 0.64f));

        GUI.Box(box, GUIContent.none);

        Rect title = new Rect(
            box.x + 28f,
            box.y + 24f,
            box.width - 56f,
            60f);

        GUI.Label(title, "Gunsaw Mobile - Recovery Bootstrap", titleStyle);

        Rect body = new Rect(
            box.x + 28f,
            box.y + 94f,
            box.width - 56f,
            box.height - 118f);

        GUI.Label(
            body,
            "이 APK는 빌드 파이프라인 확인용 임시 Scene으로 실행됐어.\n\n" +
            "현재 Unity 프로젝트에 원본 Gunsaw에서 추출된 .unity Scene이 없기 때문에 " +
            "게임 맵을 자동으로 복원할 수는 없어.\n\n" +
            "AssetRipper 등으로 실제 Scene을 Assets 폴더에 추가하면 HGSoft 빌드 도구가 " +
            "다음 컴파일/빌드 때 자동으로 Scene을 찾아 Build Settings에 등록해.",
            bodyStyle);
    }

    private void EnsureStyles()
    {
        if (titleStyle == null)
        {
            titleStyle = new GUIStyle(GUI.skin.label);
            titleStyle.fontSize = Mathf.RoundToInt(
                Mathf.Clamp(Screen.height * 0.038f, 22f, 42f));
            titleStyle.fontStyle = FontStyle.Bold;
            titleStyle.alignment = TextAnchor.MiddleCenter;
            titleStyle.wordWrap = true;
        }

        if (bodyStyle == null)
        {
            bodyStyle = new GUIStyle(GUI.skin.label);
            bodyStyle.fontSize = Mathf.RoundToInt(
                Mathf.Clamp(Screen.height * 0.025f, 16f, 28f));
            bodyStyle.alignment = TextAnchor.UpperLeft;
            bodyStyle.wordWrap = true;
        }
    }
}
