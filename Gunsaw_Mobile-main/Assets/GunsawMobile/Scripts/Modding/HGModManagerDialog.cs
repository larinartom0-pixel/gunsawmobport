using System.IO;
using UnityEngine;

public sealed class HGModManagerDialog : MonoBehaviour
{
    private static HGModManagerDialog instance;
    public static bool IsOpen { get { return instance != null && instance.open; } }

    private bool open;
    private Vector2 scroll;
    private string message = "";
    private float messageUntil;
    private string pendingZip;
    private HGModLoader.Mod confirmDelete;

    private GUIStyle boxStyle, titleStyle, buttonStyle, labelStyle, smallStyle, rowStyle;
    private GUISkin skin;

    public static void Open()
    {
        if (instance == null)
        {
            var go = new GameObject("HG Mod Manager Dialog");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<HGModManagerDialog>();
        }
        HGModLoader.Refresh();
        instance.open = true;
        instance.confirmDelete = null;
    }

    public static void Close()
    {
        if (instance != null) instance.open = false;
    }

    private void Update()
    {
        if (pendingZip != null)
        {
            string zip = pendingZip;
            pendingZip = null;
            string msg;
            HGModLoader.InstallZip(zip, out msg);
            try { File.Delete(zip); } catch { }
            Show(msg);
        }
        if (open && Input.GetKeyDown(KeyCode.Escape)) Close();
    }

    private void Show(string text)
    {
        message = text;
        messageUntil = Time.unscaledTime + 6f;
    }

    private void OnGUI()
    {
        if (!open) return;
        EnsureStyles();
        GUI.depth = -32762;
        bool ko = GunsawLocalizationRuntime.IsKorean;

        Rect safe = Screen.safeArea;
        float s = Mathf.Clamp(Screen.height / 1080f, .7f, 1.65f);
        float w = Mathf.Min(safe.width * .9f, 1200f * s), h = safe.height * .86f;
        Rect panel = new Rect(safe.x + (safe.width - w) * .5f, Screen.height - safe.yMax + (safe.height - h) * .5f, w, h);

        Event e = Event.current;
        if (e != null && e.type == EventType.MouseDown && !panel.Contains(e.mousePosition)) e.Use();
        Color old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, .62f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = old;
        GUI.Box(panel, GUIContent.none, boxStyle);

        titleStyle.fontSize = Mathf.RoundToInt(34f * s);
        buttonStyle.fontSize = Mathf.RoundToInt(24f * s);
        labelStyle.fontSize = Mathf.RoundToInt(25f * s);
        smallStyle.fontSize = Mathf.RoundToInt(18f * s);

        float pad = 24f * s, bh = 64f * s;
        GUI.Label(new Rect(panel.x + pad, panel.y + pad, w - pad * 2, 50f * s), ko ? "모드" : "Mods", titleStyle);
        if (GUI.Button(new Rect(panel.xMax - pad - 90f * s, panel.y + pad, 90f * s, bh), "X", buttonStyle)) { Close(); return; }

        float ay = panel.y + pad + 70f * s;
        bool busy = HGAndroidHelper.FilePickerBusy;
        GUI.enabled = !busy;
        if (GUI.Button(new Rect(panel.x + pad, ay, 240f * s, bh), busy ? "…" : (ko ? "+ ZIP 설치" : "+ Install ZIP"), buttonStyle))
        {
            if (HGAndroidHelper.PickerAvailable)
                HGAndroidHelper.PickFile(Path.Combine(Application.temporaryCachePath, "HGModIncoming"), "application/zip",
                    path => { if (path != null) pendingZip = path; });
            else Show(ko ? "폴더에 직접 넣어줘: " + HGModLoader.Root : "Copy mods into: " + HGModLoader.Root);
        }
        GUI.enabled = true;
        if (GUI.Button(new Rect(panel.x + pad + 260f * s, ay, 220f * s, bh), ko ? "새로고침" : "Refresh", buttonStyle))
        {
            HGModLoader.Refresh();
            Show(ko ? "모드 " + HGModLoader.Mods.Count + "개" : HGModLoader.Mods.Count + " mod(s)");
        }

        float lx = panel.x + pad + 500f * s;
        foreach (string lang in HGModLoader.ExtraLanguages())
        {
            bool selected = GunsawLocalizationRuntime.Language == lang;
            if (GUI.Button(new Rect(lx, ay, 130f * s, bh), (selected ? "✓ " : "") + lang.ToUpperInvariant(), buttonStyle))
                GunsawLocalizationRuntime.SetLanguage(selected ? "en" : lang);
            lx += 140f * s;
            if (lx > panel.xMax - 140f * s) break;
        }

        float ly = ay + bh + 20f * s;
        float footer = 70f * s;
        Rect view = new Rect(panel.x + pad, ly, w - pad * 2, panel.yMax - ly - footer);
        float rowH = 120f * s;
        Rect content = new Rect(0, 0, view.width - 30f * s, Mathf.Max(view.height, HGModLoader.Mods.Count * (rowH + 10f * s)));
        scroll = GUI.BeginScrollView(view, scroll, content);
        if (HGModLoader.Mods.Count == 0)
            GUI.Label(new Rect(0, 0, content.width, 120f * s), ko
                ? "설치된 모드가 없어.\nPC 번역 패치 ZIP(XUnity AutoTranslator 형식)이나 Sprites/*.png 스킨 팩을 설치할 수 있어."
                : "No mods installed.\nInstall PC translation patch ZIPs (XUnity AutoTranslator layout) or Sprites/*.png skin packs.", labelStyle);
        float y = 0f;
        foreach (HGModLoader.Mod mod in HGModLoader.Mods.ToArray())
        {
            Rect row = new Rect(0, y, content.width, rowH);
            GUI.Box(row, GUIContent.none, rowStyle);
            string title = mod.name + (string.IsNullOrEmpty(mod.version) ? "" : "  v" + mod.version) +
                           (string.IsNullOrEmpty(mod.author) ? "" : "  ·  " + mod.author);
            GUI.Label(new Rect(row.x + 16f * s, row.y + 8f * s, row.width - 420f * s, 40f * s), title, labelStyle);
            GUI.Label(new Rect(row.x + 16f * s, row.y + 52f * s, row.width - 420f * s, 60f * s), mod.Summary, smallStyle);
            float bx = row.xMax - 390f * s;
            if (GUI.Button(new Rect(bx, row.y + 24f * s, 180f * s, bh), mod.enabled ? (ko ? "켜짐" : "ON") : (ko ? "꺼짐" : "OFF"), buttonStyle))
                HGModLoader.SetEnabled(mod, !mod.enabled);
            bool confirming = confirmDelete == mod;
            if (GUI.Button(new Rect(bx + 196f * s, row.y + 24f * s, 180f * s, bh), confirming ? (ko ? "정말 삭제" : "Confirm") : (ko ? "삭제" : "Delete"), buttonStyle))
            {
                if (confirming) { HGModLoader.Remove(mod); confirmDelete = null; Show(ko ? "삭제함: " + mod.name : "Deleted: " + mod.name); }
                else confirmDelete = mod;
            }
            y += rowH + 10f * s;
        }
        GUI.EndScrollView();

        string foot = Time.unscaledTime < messageUntil ? message : (ko ? "모드 폴더: " : "Mod folder: ") + HGModLoader.Root;
        GUI.Label(new Rect(panel.x + pad, panel.yMax - footer + 10f * s, w - pad * 2, footer - 20f * s), foot, smallStyle);
    }

    private void EnsureStyles()
    {
        if (skin == GUI.skin && boxStyle != null) return;
        skin = GUI.skin;
        boxStyle = new GUIStyle(GUI.skin.box);
        boxStyle.normal.background = Solid(new Color(.05f, .06f, .08f, .97f));
        rowStyle = new GUIStyle(GUI.skin.box);
        rowStyle.normal.background = Solid(new Color(.1f, .12f, .15f, 1f));
        titleStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold };
        titleStyle.normal.textColor = Color.white;
        labelStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft, wordWrap = true, fontStyle = FontStyle.Bold };
        labelStyle.normal.textColor = Color.white;
        smallStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft, wordWrap = true };
        smallStyle.normal.textColor = new Color(.75f, .8f, .85f, 1f);
        buttonStyle = new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        buttonStyle.normal.background = Solid(new Color(.16f, .19f, .24f, 1f));
        buttonStyle.hover.background = buttonStyle.active.background = Solid(new Color(.24f, .28f, .34f, 1f));
        buttonStyle.normal.textColor = buttonStyle.hover.textColor = buttonStyle.active.textColor = Color.white;
    }

    private static Texture2D Solid(Color c)
    {
        var t = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
        t.SetPixel(0, 0, c);
        t.Apply();
        return t;
    }
}
