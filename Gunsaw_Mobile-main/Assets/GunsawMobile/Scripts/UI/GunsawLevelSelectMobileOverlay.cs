using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class GunsawLevelSelectMobileOverlay : MonoBehaviour
{
    private RectTransform safeAreaRect;
    private GameObject controlsPanel;
    private Rect lastSafeArea;
    private Vector2Int lastScreenSize;
    private MonoBehaviour menuManager;
    private FieldInfo currentScreenField;
    private float nextLookup;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (FindObjectOfType<GunsawLevelSelectMobileOverlay>() != null)
            return;

        GameObject go = new GameObject("HG Gunsaw LevelSelect Mobile Overlay");
        DontDestroyOnLoad(go);
        go.AddComponent<GunsawLevelSelectMobileOverlay>();
    }

    private void Awake()
    {
        DontDestroyOnLoad(gameObject);
        BuildCanvas();
        ApplySafeArea(true);
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        menuManager = null;
        currentScreenField = null;
        nextLookup = 0f;
        UpdateVisibility(true);
    }

    private void Update()
    {
        ApplySafeArea(false);
        UpdateVisibility(false);
    }

    private void UpdateVisibility(bool force)
    {
        if (controlsPanel == null)
            return;

        bool mobile = Application.isMobilePlatform || Input.touchSupported ||
                      PlayerPrefs.GetInt("gunsaw_force_mobile_ui", 0) != 0;
        bool levelSelectScene = SceneManager.GetActiveScene().name == "LevelSelect";

        if (!mobile || !levelSelectScene)
        {
            if (controlsPanel.activeSelf)
                controlsPanel.SetActive(false);
            return;
        }

        int screen = GetMainMenuScreen();
        bool shouldShow = (screen == 1 || screen == 3) && !HGPlazaNicknameDialog.IsOpen;
        bool block = HGPlazaNicknameDialog.IsOpen || HGModManagerDialog.IsOpen;
        if (menuManager != null && menuManager.enabled == block)
            menuManager.enabled = !block;
        if (force || controlsPanel.activeSelf != shouldShow)
            controlsPanel.SetActive(shouldShow);
    }

    private int GetMainMenuScreen()
    {
        if ((menuManager == null || currentScreenField == null) &&
            Time.unscaledTime >= nextLookup)
        {
            nextLookup = Time.unscaledTime + 0.25f;
            MonoBehaviour[] behaviours = FindObjectsOfType<MonoBehaviour>();
            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour b = behaviours[i];
                if (b == null || b.GetType().Name != "MainMenuManager")
                    continue;

                FieldInfo f = b.GetType().GetField(
                    "currentScreen",
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (f != null)
                {
                    menuManager = b;
                    currentScreenField = f;
                    break;
                }
            }
        }

        if (menuManager == null || currentScreenField == null)
            return -1;

        try { return Convert.ToInt32(currentScreenField.GetValue(menuManager)); }
        catch { return -1; }
    }

    private void BuildCanvas()
    {
        GameObject canvasObject = new GameObject(
            "HG LevelSelect Mobile Canvas",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32020;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 1f;

        if (EventSystem.current == null)
        {
            GameObject es = new GameObject("HG LevelSelect EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            DontDestroyOnLoad(es);
        }

        GameObject safe = new GameObject("Safe Area", typeof(RectTransform));
        safe.transform.SetParent(canvasObject.transform, false);
        safeAreaRect = safe.GetComponent<RectTransform>();

        controlsPanel = new GameObject("Level Select Controls", typeof(RectTransform));
        controlsPanel.transform.SetParent(safeAreaRect, false);
        RectTransform panel = controlsPanel.GetComponent<RectTransform>();
        panel.anchorMin = Vector2.zero;
        panel.anchorMax = Vector2.one;
        panel.offsetMin = panel.offsetMax = Vector2.zero;

        CreateDpad("◀", KeyCode.A, new Vector2(150f, 105f), new Vector2(126f, 112f), 42);
        CreateDpad("▼", KeyCode.S, new Vector2(290f, 105f), new Vector2(126f, 112f), 40);
        CreateDpad("▶", KeyCode.D, new Vector2(430f, 105f), new Vector2(126f, 112f), 42);
        CreateDpad("▲", KeyCode.W, new Vector2(290f, 240f), new Vector2(126f, 112f), 42);

        CreateKey("SELECT", KeyCode.Space, new Vector2(1f, 0f),
            new Vector2(-78f, 212f), new Vector2(128f, 100f), 22);
        CreateKey("BACK", KeyCode.Escape, new Vector2(1f, 0f),
            new Vector2(-78f, 92f), new Vector2(128f, 100f), 22);

        GameObject plaza = CreateButtonShell("HG Plaza", new Vector2(178f, 70f));
        ConfigureRect(plaza.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-30f, -196f), new Vector2(178f, 70f));
        Button plazaButton = plaza.AddComponent<Button>();
        plazaButton.targetGraphic = plaza.GetComponent<Image>();
        plazaButton.onClick.AddListener(HGPlazaNicknameDialog.Open);
        CreateLabel(plaza.transform, "HG 광장", 26);

        controlsPanel.SetActive(false);
    }

    private void CreateDpad(string label, KeyCode key, Vector2 pos, Vector2 size, int fontSize)
    {
        GameObject go = CreateButtonShell(label, size);
        ConfigureRect(go.GetComponent<RectTransform>(), Vector2.zero, pos, size);
        HGGunsawKeyButton button = go.AddComponent<HGGunsawKeyButton>();
        button.key = key;
        button.visual = go.GetComponent<HGGunsawControlVisual>();
        CreateLabel(go.transform, label, fontSize);
    }

    private void CreateKey(string label, KeyCode key, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize)
    {
        GameObject go = CreateButtonShell(label, size);
        ConfigureRect(go.GetComponent<RectTransform>(), anchor, pos, size);
        HGGunsawKeyButton button = go.AddComponent<HGGunsawKeyButton>();
        button.key = key;
        button.visual = go.GetComponent<HGGunsawControlVisual>();
        CreateLabel(go.transform, label, fontSize);
    }

    private GameObject CreateButtonShell(string name, Vector2 size)
    {
        GameObject go = new GameObject(
            name,
            typeof(RectTransform), typeof(Image), typeof(Outline), typeof(HGGunsawControlVisual));
        go.transform.SetParent(controlsPanel.transform, false);

        RectTransform rect = go.GetComponent<RectTransform>();
        rect.sizeDelta = size;

        Image image = go.GetComponent<Image>();
        image.color = new Color(0.025f, 0.035f, 0.055f, 0.48f);
        image.raycastTarget = true;

        Outline outline = go.GetComponent<Outline>();
        outline.effectColor = new Color(1f, 1f, 1f, 0.36f);
        outline.effectDistance = new Vector2(2f, -2f);

        HGGunsawControlVisual visual = go.GetComponent<HGGunsawControlVisual>();
        visual.image = image;
        visual.outline = outline;
        return go;
    }

    private static void ConfigureRect(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(anchor.x > 0.5f ? 1f : 0f, anchor.y > 0.5f ? 1f : 0f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void CreateLabel(Transform parent, string value, int fontSize)
    {
        GameObject textObject = new GameObject("Label", typeof(RectTransform), typeof(Text), typeof(Outline));
        textObject.transform.SetParent(parent, false);
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;

        Text text = textObject.GetComponent<Text>();
        text.text = value;
        text.alignment = TextAnchor.MiddleCenter;
        text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        text.fontSize = fontSize;
        text.fontStyle = FontStyle.Bold;
        text.color = new Color(1f, 1f, 1f, 0.98f);
        text.raycastTarget = false;

        Outline outline = textObject.GetComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.82f);
        outline.effectDistance = new Vector2(2f, -2f);
    }

    private void ApplySafeArea(bool force)
    {
        if (safeAreaRect == null || Screen.width <= 0 || Screen.height <= 0)
            return;

        Rect area = Screen.safeArea;
        Vector2Int size = new Vector2Int(Screen.width, Screen.height);
        if (!force && area == lastSafeArea && size == lastScreenSize)
            return;

        lastSafeArea = area;
        lastScreenSize = size;

        Vector2 min = area.position;
        Vector2 max = area.position + area.size;
        min.x /= Screen.width;
        min.y /= Screen.height;
        max.x /= Screen.width;
        max.y /= Screen.height;
        safeAreaRect.anchorMin = min;
        safeAreaRect.anchorMax = max;
        safeAreaRect.offsetMin = safeAreaRect.offsetMax = Vector2.zero;
    }
}
