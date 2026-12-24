using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class HGPlazaNicknameDialog : MonoBehaviour
{
    public const string NamePref = "HGPlaza.Name";
    public const string Prefix = "[Gunsaw] ";
    public const int MaxNickLength = 24 - 9;

    private static HGPlazaNicknameDialog instance;
    public static bool IsOpen { get { return instance != null && instance.open; } }

    private bool open;
    private string nicknameDraft = string.Empty;

    private GUIStyle boxStyle;
    private GUIStyle titleStyle;
    private GUIStyle buttonStyle;
    private GUIStyle fieldStyle;
    private GUIStyle hintStyle;
    private GUISkin skin;
    private Texture2D boxTex, buttonTex, buttonHoverTex;

    public static void Open()
    {
        Ensure();
        instance.nicknameDraft = SavedNickname();
        instance.open = true;
        GUIUtility.keyboardControl = 0;
    }

    public static void Close()
    {
        if (instance == null) return;
        instance.open = false;
        GUIUtility.keyboardControl = 0;
    }

    public static string SavedNickname()
    {
        return Normalize(PlayerPrefs.GetString(NamePref, ""));
    }

    public static string PlazaName()
    {
        return Prefix + SavedNickname();
    }

    private static void Ensure()
    {
        if (instance != null) return;
        GameObject go = new GameObject("HG Plaza Nickname Dialog");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<HGPlazaNicknameDialog>();
    }

    private void Update()
    {
        if (!open) return;
        if (Input.GetKeyDown(KeyCode.Escape)) Close();
        if (SceneManager.GetActiveScene().name != "LevelSelect") Close();
    }

    private void OnGUI()
    {
        if (!open) return;
        EnsureStyles();
        GUI.depth = -32762;

        Rect safe = Screen.safeArea;
        float scale = Mathf.Clamp(Screen.height / 1080f, 0.70f, 1.65f);
        float panelW = Mathf.Clamp(620f * scale, 430f, safe.width * 0.90f);
        float panelH = Mathf.Clamp(360f * scale, 300f, safe.height * 0.76f);
        Rect panel = new Rect(
            safe.x + (safe.width - panelW) * 0.5f,
            Screen.height - safe.yMax + (safe.height - panelH) * 0.5f,
            panelW, panelH);

        Event e = Event.current;
        if (e != null && e.type == EventType.MouseDown && !panel.Contains(e.mousePosition)) e.Use();

        Color old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.62f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = old;

        GUI.Box(panel, GUIContent.none, boxStyle);
        bool ko = GunsawLocalizationRuntime.IsKorean;
        titleStyle.fontSize = Mathf.RoundToInt(Mathf.Clamp(32f * scale, 25f, 46f));
        buttonStyle.fontSize = Mathf.RoundToInt(Mathf.Clamp(26f * scale, 21f, 38f));
        fieldStyle.fontSize = Mathf.RoundToInt(Mathf.Clamp(27f * scale, 22f, 40f));
        hintStyle.fontSize = Mathf.RoundToInt(Mathf.Clamp(20f * scale, 16f, 30f));

        Rect title = new Rect(panel.x + panelW * 0.07f, panel.y + panelH * 0.06f, panelW * 0.86f, panelH * 0.17f);
        GUI.Label(title, ko ? "닉네임 설정" : "Nickname Settings", titleStyle);

        Rect input = new Rect(panel.x + panelW * 0.10f, panel.y + panelH * 0.30f,
            panelW * 0.80f, Mathf.Clamp(72f * scale, 60f, 92f));
        GUI.SetNextControlName("HG_PLAZA_NICKNAME");
        nicknameDraft = GUI.TextField(input, nicknameDraft ?? string.Empty, MaxNickLength, fieldStyle);

        Rect hint = new Rect(panel.x + panelW * 0.07f, input.yMax + panelH * 0.03f, panelW * 0.86f, panelH * 0.12f);
        GUI.Label(hint, (ko ? "광장 표시: " : "Shown as: ") + Prefix + Normalize(nicknameDraft), hintStyle);

        float buttonH = Mathf.Clamp(70f * scale, 60f, 92f);
        float playW = Mathf.Clamp(220f * scale, 180f, panelW * 0.42f);
        float closeW = Mathf.Clamp(110f * scale, 92f, panelW * 0.23f);
        float gap = Mathf.Clamp(20f * scale, 14f, 32f);
        float totalW = playW + gap + closeW;
        float bx = panel.center.x - totalW * 0.5f;
        float by = panel.y + panelH * 0.72f;

        if (GUI.Button(new Rect(bx, by, playW, buttonH), ko ? "플레이" : "PLAY", buttonStyle)) Play();
        if (GUI.Button(new Rect(bx + playW + gap, by, closeW, buttonH), "X", buttonStyle)) Close();
    }

    private void Play()
    {
        string nick = Normalize(nicknameDraft);
        PlayerPrefs.SetString(NamePref, nick);
        PlayerPrefs.Save();
        nicknameDraft = nick;
        open = false;
        GUIUtility.keyboardControl = 0;
        HGPlazaLink.Enter();
    }

    private void EnsureStyles()
    {
        if (skin == GUI.skin && boxStyle != null) return;
        skin = GUI.skin;
        boxTex = Solid(new Color(0.05f, 0.06f, 0.08f, 0.96f));
        buttonTex = Solid(new Color(0.16f, 0.19f, 0.24f, 1f));
        buttonHoverTex = Solid(new Color(0.24f, 0.28f, 0.34f, 1f));

        boxStyle = new GUIStyle(GUI.skin.box);
        boxStyle.normal.background = boxTex;
        titleStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        titleStyle.normal.textColor = Color.white;
        hintStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Clip };
        hintStyle.normal.textColor = new Color(0.75f, 0.8f, 0.85f, 1f);
        buttonStyle = new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        buttonStyle.normal.background = buttonTex;
        buttonStyle.hover.background = buttonHoverTex;
        buttonStyle.active.background = buttonHoverTex;
        buttonStyle.normal.textColor = buttonStyle.hover.textColor = buttonStyle.active.textColor = Color.white;
        fieldStyle = new GUIStyle(GUI.skin.textField) { alignment = TextAnchor.MiddleLeft, wordWrap = false };
    }

    private static Texture2D Solid(Color c)
    {
        var t = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
        t.SetPixel(0, 0, c);
        t.Apply();
        return t;
    }

    private static string Normalize(string value)
    {
        value = string.IsNullOrWhiteSpace(value) ? SystemInfo.deviceName : value.Trim();
        if (string.IsNullOrWhiteSpace(value) || value == SystemInfo.unsupportedIdentifier) value = "Player";
        if (value.StartsWith(Prefix.Trim())) value = value.Substring(Prefix.Trim().Length).Trim();
        if (string.IsNullOrWhiteSpace(value)) value = "Player";
        if (value.Length > MaxNickLength) value = value.Substring(0, MaxNickLength);
        return value;
    }
}
