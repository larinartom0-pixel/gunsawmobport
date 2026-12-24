using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class GunsawLanguageMenu : MonoBehaviour
{
    private GameObject panel;
    private RectTransform safeAreaRect;
    private Image englishImage;
    private Image koreanImage;
    private Image russianImage;
    private Text koreanLabel;
    private MonoBehaviour menuManager;
    private FieldInfo currentScreenField;
    private float nextLookup;
    private Rect lastSafeArea;
    private Vector2Int lastScreenSize;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (FindObjectOfType<GunsawLanguageMenu>() != null)
            return;

        GameObject go = new GameObject("HG Gunsaw Language Menu");
        DontDestroyOnLoad(go);
        go.AddComponent<GunsawLanguageMenu>();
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
        UpdateVisibility();
    }

    private void Update()
    {
        ApplySafeArea(false);
        UpdateVisibility();
        UpdateSelectionVisual();
        EnsureLanguageButtonFont();
    }

    private void UpdateVisibility()
    {
        if (panel == null)
            return;

        bool mobile = Application.isMobilePlatform || Input.touchSupported ||
                      PlayerPrefs.GetInt("gunsaw_force_mobile_ui", 0) != 0;
        bool levelSelectScene = SceneManager.GetActiveScene().name == "LevelSelect";
        bool titleScreen = GetMainMenuScreen() == 0;
        panel.SetActive(mobile && levelSelectScene && titleScreen && !HGModManagerDialog.IsOpen);
        bool block = HGModManagerDialog.IsOpen || HGPlazaNicknameDialog.IsOpen;
        if (menuManager != null && menuManager.enabled == block)
            menuManager.enabled = !block;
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
            "HG Language Canvas",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32030;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 1f;

        if (EventSystem.current == null)
        {
            GameObject es = new GameObject("HG Language EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            DontDestroyOnLoad(es);
        }

        GameObject safe = new GameObject("Safe Area", typeof(RectTransform));
        safe.transform.SetParent(canvasObject.transform, false);
        safeAreaRect = safe.GetComponent<RectTransform>();

        panel = new GameObject("Language Selector", typeof(RectTransform));
        panel.transform.SetParent(safeAreaRect, false);
        RectTransform panelRect = panel.GetComponent<RectTransform>();
        panelRect.anchorMin = panelRect.anchorMax = new Vector2(1f, 1f);
        panelRect.pivot = new Vector2(1f, 1f);
        panelRect.anchoredPosition = new Vector2(-30f, -32f);
        panelRect.sizeDelta = new Vector2(698f, 72f);

        CreateLanguageButton("MODS", new Vector2(-526f, 0f), delegate
        {
            HGModManagerDialog.Open();
            GunsawHaptics.Confirm();
        });

        russianImage = CreateLanguageButton("Русский", new Vector2(-4f, 0f), delegate
        {
            GunsawLocalizationRuntime.SetLanguage("ru");
            GunsawHaptics.Confirm();
        });

        englishImage = CreateLanguageButton("English", new Vector2(-352f, 0f), delegate
        {
            GunsawLocalizationRuntime.SetLanguage("en");
            GunsawHaptics.Confirm();
        });

        koreanImage = CreateLanguageButton("한국어", new Vector2(-178f, 0f), delegate
        {
            GunsawLocalizationRuntime.SetLanguage("ko");
            GunsawHaptics.Confirm();
        });

        panel.SetActive(false);
    }

    private Image CreateLanguageButton(string label, Vector2 pos, UnityEngine.Events.UnityAction callback)
    {
        GameObject go = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button));
        go.transform.SetParent(panel.transform, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = pos;
        rect.sizeDelta = new Vector2(164f, 64f);

        Image image = go.GetComponent<Image>();
        image.color = new Color(0.025f, 0.035f, 0.055f, 0.66f);

        Outline outline = go.GetComponent<Outline>();
        outline.effectColor = new Color(1f, 1f, 1f, 0.42f);
        outline.effectDistance = new Vector2(2f, -2f);

        Button button = go.GetComponent<Button>();
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.68f, 0.95f, 1f, 1f);
        colors.pressedColor = new Color(0.25f, 0.85f, 1f, 1f);
        colors.selectedColor = colors.highlightedColor;
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        button.onClick.AddListener(callback);

        GameObject labelGo = new GameObject("Label", typeof(RectTransform), typeof(Text), typeof(Outline));
        labelGo.transform.SetParent(go.transform, false);
        RectTransform labelRect = labelGo.GetComponent<RectTransform>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;

        Text text = labelGo.GetComponent<Text>();
        text.text = label;
        if (label == "한국어") koreanLabel = text;
        text.alignment = TextAnchor.MiddleCenter;
        Font korean = GunsawLocalizationRuntime.GetKoreanSystemFont();
        text.font = korean != null ? korean : Resources.GetBuiltinResource<Font>("Arial.ttf");
        text.fontSize = 25;
        text.fontStyle = FontStyle.Bold;
        text.color = Color.white;
        text.raycastTarget = false;

        Outline textOutline = labelGo.GetComponent<Outline>();
        textOutline.effectColor = new Color(0f, 0f, 0f, 0.86f);
        textOutline.effectDistance = new Vector2(2f, -2f);

        return image;
    }

    private void EnsureLanguageButtonFont()
    {
        if (koreanLabel == null)
            return;
        Font font = GunsawLocalizationRuntime.GetKoreanSystemFont();
        if (font != null && koreanLabel.font != font)
            koreanLabel.font = font;
    }

    private void UpdateSelectionVisual()
    {
        if (englishImage == null || koreanImage == null)
            return;

        string language = GunsawLocalizationRuntime.Language;
        Color normal = new Color(0.025f, 0.035f, 0.055f, 0.66f);
        Color selected = new Color(0.12f, 0.58f, 0.94f, 0.86f);
        englishImage.color = language == "en" ? selected : normal;
        koreanImage.color = language == "ko" ? selected : normal;
        if (russianImage != null) russianImage.color = language == "ru" ? selected : normal;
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
