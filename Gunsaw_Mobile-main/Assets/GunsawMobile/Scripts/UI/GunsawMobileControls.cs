using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class HGGunsawControlVisual : MonoBehaviour
{
    public Image image;
    public Outline outline;
    public Color idleColor = new Color(.025f, .035f, .055f, .56f);
    public Color pressedColor = new Color(.08f, .78f, 1f, .94f);
    public Color idleOutlineColor = new Color(1f, 1f, 1f, .38f);
    public Color pressedOutlineColor = new Color(.65f, .96f, 1f, 1f);
    private RectTransform rect;
    private bool pressed;

    private void Awake()
    {
        rect = transform as RectTransform;
        if (image == null) image = GetComponent<Image>();
        if (outline == null) outline = GetComponent<Outline>();
    }

    private void Update()
    {
        if (image != null) image.color = Color.Lerp(image.color, pressed ? pressedColor : idleColor, Time.unscaledDeltaTime * 18f);
        if (rect != null) rect.localScale = Vector3.Lerp(rect.localScale, Vector3.one * (pressed ? .92f : 1f), Time.unscaledDeltaTime * 20f);
        if (outline != null) outline.effectColor = Color.Lerp(outline.effectColor,
            pressed ? pressedOutlineColor : idleOutlineColor, Time.unscaledDeltaTime * 18f);
    }

    public void SetPressed(bool value) { pressed = value; }
    private void OnDisable() { pressed = false; if (rect != null) rect.localScale = Vector3.one; }
}

public sealed class HGGunsawJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, ICancelHandler
{
    public RectTransform knob;
    public HGGunsawControlVisual visual;
    public float radius = 92f;
    public float deadZone = .13f;
    private RectTransform rect;
    private int pointer = int.MinValue;
    private int lastSector = -1;
    private Vector2 homePosition;
    private bool hasHome;

    private void Awake() { rect = transform as RectTransform; }
    public void OnPointerDown(PointerEventData e) { pointer = e.pointerId; HGInput.BeginUiPointer(pointer); MoveBaseToPointer(e); Apply(e); if (visual != null) visual.SetPressed(true); e.Use(); }
    public void OnDrag(PointerEventData e) { if (e.pointerId == pointer) Apply(e); e.Use(); }
    public void OnPointerUp(PointerEventData e) { if (e.pointerId == pointer) Release(); e.Use(); }
    public void OnCancel(BaseEventData e) { Release(); e.Use(); }

    private void Apply(PointerEventData e)
    {
        Vector2 local;
        if (rect == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, e.position, e.pressEventCamera, out local)) return;
        Vector2 move = Vector2.ClampMagnitude(local / Mathf.Max(1f, radius), 1f);
        if (move.magnitude < deadZone) move = Vector2.zero;
        if (knob != null) knob.anchoredPosition = move * radius;
        HGInput.SetVirtualMove(move);
        if (Mathf.Abs(move.x) > .2f) GunsawMobileAssist.Face(move.x > 0f ? 1 : -1);
        int sector = move == Vector2.zero ? -1 : Mathf.RoundToInt((Mathf.Atan2(move.y, move.x) * Mathf.Rad2Deg + 360f) / 45f) & 7;
        if (sector != lastSector && sector >= 0) GunsawHaptics.UiTick();
        lastSector = sector;
    }

    private void MoveBaseToPointer(PointerEventData e)
    {
        if (rect == null) return;
        if (!hasHome) { homePosition = rect.anchoredPosition; hasHome = true; }
        RectTransform parent = rect.parent as RectTransform;
        Vector3 world;
        if (parent != null && RectTransformUtility.ScreenPointToWorldPointInRectangle(parent, e.position, e.pressEventCamera, out world))
            rect.position = world;
    }

    private void Release()
    {
        HGInput.SetVirtualMove(Vector2.zero);
        if (knob != null) knob.anchoredPosition = Vector2.zero;
        if (rect != null && hasHome) rect.anchoredPosition = homePosition;
        if (visual != null) visual.SetPressed(false);
        if (pointer != int.MinValue) HGInput.EndUiPointer(pointer);
        pointer = int.MinValue;
        lastSector = -1;
    }

    private void OnDisable() { Release(); }
}

public sealed class HGGunsawFireStick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, ICancelHandler
{
    public RectTransform knob;
    public HGGunsawControlVisual visual;
    public float radius = 92f;
    public float cancelZone = .24f;
    public float fireThreshold = .92f;
    private RectTransform rect;
    private int pointer = int.MinValue;
    private Vector2 lastDirection = Vector2.right;
    private Vector2 currentMove;
    private bool dragged;
    private bool firing;
    private Vector2 homePosition;
    private bool hasHome;

    private void Awake() { rect = transform as RectTransform; }
    public void OnPointerDown(PointerEventData e)
    {
        pointer = e.pointerId;
        dragged = false;
        HGInput.BeginUiPointer(pointer);
        MoveBaseToPointer(e);
        Apply(e);
        if (visual != null) visual.SetPressed(true);
        e.Use();
    }
    public void OnDrag(PointerEventData e) { if (e.pointerId == pointer) { dragged = true; Apply(e); } e.Use(); }
    public void OnPointerUp(PointerEventData e)
    {
        if (e.pointerId == pointer)
        {
            Apply(e);
            Release(false);
        }
        e.Use();
    }
    public void OnCancel(BaseEventData e) { Release(false); e.Use(); }

    private void Apply(PointerEventData e)
    {
        Vector2 local;
        if (rect == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, e.position, e.pressEventCamera, out local)) return;
        Vector2 move = Vector2.ClampMagnitude(local / Mathf.Max(1f, radius), 1f);
        currentMove = move;
        if (move.magnitude >= cancelZone)
        {
            lastDirection = move.normalized;
            GunsawMobileAssist.AimDirection(lastDirection, 16f);
        }
        if (knob != null) knob.anchoredPosition = move * radius;
    }

    private void Update()
    {
        bool shouldFire = pointer != int.MinValue && dragged && currentMove.magnitude >= fireThreshold;
        if (shouldFire)
        {
            PlayerScript player = PlayerScript.player;
            if (player != null && player.bodyScript != null && player.bodyScript.isAlive)
                player.bodyScript.Shoot();
        }
        if (shouldFire && !firing) GunsawHaptics.ControlPressed(KeyCode.Mouse0);
        firing = shouldFire;
    }

    private void MoveBaseToPointer(PointerEventData e)
    {
        if (rect == null) return;
        if (!hasHome) { homePosition = rect.anchoredPosition; hasHome = true; }
        RectTransform parent = rect.parent as RectTransform;
        Vector3 world;
        if (parent != null && RectTransformUtility.ScreenPointToWorldPointInRectangle(parent, e.position, e.pressEventCamera, out world))
            rect.position = world;
    }

    private void Release(bool resetDirection)
    {
        if (knob != null) knob.anchoredPosition = Vector2.zero;
        if (rect != null && hasHome) rect.anchoredPosition = homePosition;
        if (visual != null) visual.SetPressed(false);
        if (pointer != int.MinValue) HGInput.EndUiPointer(pointer);
        pointer = int.MinValue;
        currentMove = Vector2.zero;
        dragged = false;
        firing = false;
        if (resetDirection) lastDirection = Vector2.right;
    }

    private void OnDisable() { Release(true); }
}

public sealed class HGGunsawKeyButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, ICancelHandler
{
    public KeyCode key;
    public HGGunsawControlVisual visual;
    private int pointer = int.MinValue;
    public void OnPointerDown(PointerEventData e) { pointer = e.pointerId; HGInput.BeginUiPointer(pointer); HGInput.SetVirtualKey(key, true); if (visual != null) visual.SetPressed(true); GunsawHaptics.ControlPressed(key); e.Use(); }
    public void OnPointerUp(PointerEventData e) { Release(); e.Use(); }
    public void OnPointerExit(PointerEventData e) { if (pointer == e.pointerId) Release(); }
    public void OnCancel(BaseEventData e) { Release(); e.Use(); }
    private void Release() { HGInput.SetVirtualKey(key, false); if (visual != null) visual.SetPressed(false); if (pointer != int.MinValue) HGInput.EndUiPointer(pointer); pointer = int.MinValue; }
    private void OnDisable() { Release(); }
}

public sealed class HGGunsawKickButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, ICancelHandler
{
    public HGGunsawControlVisual visual;
    private int pointer = int.MinValue;
    public void OnPointerDown(PointerEventData e) { pointer = e.pointerId; HGInput.BeginUiPointer(pointer); if (visual != null) visual.SetPressed(true); GunsawMobileAssist.KickBestTarget(); GunsawHaptics.Kick(); e.Use(); }
    public void OnPointerUp(PointerEventData e) { Release(); e.Use(); }
    public void OnCancel(BaseEventData e) { Release(); e.Use(); }
    private void Release() { if (visual != null) visual.SetPressed(false); if (pointer != int.MinValue) HGInput.EndUiPointer(pointer); pointer = int.MinValue; }
    private void OnDisable() { Release(); }
}

public sealed class HGGunsawUseButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, ICancelHandler
{
    public HGGunsawControlVisual visual;
    public float longPressSeconds = .38f;
    private int pointer = int.MinValue;
    private float downAt;
    private bool longDone;
    public void OnPointerDown(PointerEventData e) { pointer = e.pointerId; downAt = Time.unscaledTime; longDone = false; HGInput.BeginUiPointer(pointer); if (visual != null) visual.SetPressed(true); GunsawMobileAssist.SmartUse(false); GunsawHaptics.UiTick(); e.Use(); }
    private void Update() { if (pointer != int.MinValue && !longDone && Time.unscaledTime - downAt >= longPressSeconds) { longDone = true; GunsawMobileAssist.SmartUse(true); GunsawHaptics.Confirm(); } }
    public void OnPointerUp(PointerEventData e) { Release(); e.Use(); }
    public void OnCancel(BaseEventData e) { Release(); e.Use(); }
    private void Release() { if (visual != null) visual.SetPressed(false); if (pointer != int.MinValue) HGInput.EndUiPointer(pointer); pointer = int.MinValue; }
    private void OnDisable() { Release(); }
}

public sealed class HGGunsawFocusButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, ICancelHandler
{
    public HGGunsawControlVisual visual;
    private int pointer = int.MinValue;
    public void OnPointerDown(PointerEventData e) { pointer = e.pointerId; HGInput.BeginUiPointer(pointer); if (visual != null) visual.SetPressed(true); HGInput.PulseVirtualKey(KeyCode.Q, 2); GunsawHaptics.UiTick(); e.Use(); }
    public void OnPointerUp(PointerEventData e) { if (PlayerPrefs.GetInt("gunsaw_focus_hold", 0) != 0 && GunsawRuntimeBridge.Bool(GunsawRuntimeBridge.Player(), "inSlowmo", false)) HGInput.PulseVirtualKey(KeyCode.Q, 2); Release(); e.Use(); }
    public void OnCancel(BaseEventData e) { Release(); e.Use(); }
    private void Release() { if (visual != null) visual.SetPressed(false); if (pointer != int.MinValue) HGInput.EndUiPointer(pointer); pointer = int.MinValue; }
    private void OnDisable() { Release(); }
}

public sealed class HGGunsawTkButton : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, ICancelHandler
{
    public HGGunsawControlVisual visual;
    private int pointer = int.MinValue;
    private Vector2 aim;
    public void OnPointerDown(PointerEventData e)
    {
        pointer = e.pointerId;
        HGInput.BeginUiPointer(pointer);
        aim = HGInput.mousePosition;
        if (aim == Vector2.zero) aim = new Vector2(Screen.width * .65f, Screen.height * .5f);
        HGInput.SetVirtualKey(KeyCode.Mouse1, true);
        if (visual != null) visual.SetPressed(true);
        GunsawHaptics.LevitateStart();
        e.Use();
    }
    public void OnDrag(PointerEventData e) { if (e.pointerId == pointer) { aim += e.delta * 1.45f; HGInput.SetVirtualMousePosition(aim); } e.Use(); }
    public void OnPointerUp(PointerEventData e) { if (e.pointerId == pointer) Release(); e.Use(); }
    public void OnCancel(BaseEventData e) { Release(); e.Use(); }
    private void Release() { if (pointer != int.MinValue) GunsawHaptics.LevitateRelease(); HGInput.SetVirtualKey(KeyCode.Mouse1, false); if (visual != null) visual.SetPressed(false); if (pointer != int.MinValue) HGInput.EndUiPointer(pointer); pointer = int.MinValue; }
    private void OnDisable() { Release(); }
}

public sealed class GunsawMobileControls : MonoBehaviour
{
    private RectTransform safeAreaRect;
    private GameObject gameplayPanel;
    private GameObject menuSettingsButton;
    private GameObject settingsPanel;
    private Text hapticText;
    private Text focusText;
    private bool settingsOpen;
    private GameObject swapListButton;
    private GameObject swapListPanel;
    private RectTransform swapListEntries;
    private bool swapListOpen;
    private float nextSwapRefresh;
    private Rect lastSafeArea;
    private Vector2Int lastScreenSize;
    private static Sprite circle;

    private void Awake() { DontDestroyOnLoad(gameObject); BuildCanvas(); ApplySafeArea(true); }
    private void Update()
    {
        ApplySafeArea(false);
        bool mobile = Application.isMobilePlatform || Input.touchSupported || PlayerPrefs.GetInt("gunsaw_force_mobile_ui", 0) != 0;
        bool gameplay = GunsawRuntimeBridge.Player() != null;
        if (gameplayPanel != null) gameplayPanel.SetActive(mobile && gameplay && !settingsOpen);
        if (menuSettingsButton != null) menuSettingsButton.SetActive(mobile && !gameplay && !settingsOpen);
        if (settingsPanel != null) settingsPanel.SetActive(mobile && settingsOpen);
        UpdateSwapUi(mobile);
        RefreshSettingsText();
    }

    private void BuildCanvas()
    {
        GameObject canvasObject = new GameObject("HG Mobile Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        Canvas canvas = canvasObject.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 32000;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920f, 1080f); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; scaler.matchWidthOrHeight = 1f;
        if (EventSystem.current == null) { GameObject es = new GameObject("HG EventSystem", typeof(EventSystem), typeof(StandaloneInputModule)); DontDestroyOnLoad(es); }
        GameObject safe = new GameObject("Safe Area", typeof(RectTransform)); safe.transform.SetParent(canvasObject.transform, false); safeAreaRect = safe.GetComponent<RectTransform>();
        gameplayPanel = FullRect("Gameplay Controls", safeAreaRect);

        CreateJoystick(new Vector2(150f, 110f));
        CreateFireStick(new Vector2(-150f, 110f));
        CreateKey("JUMP", KeyCode.Space, new Vector2(-470f, 104f), new Vector2(132f, 82f), 22);
        CreateKick("KICK", new Vector2(-616f, 104f), new Vector2(132f, 82f));
        CreateUse("USE", new Vector2(-470f, 200f), new Vector2(132f, 82f));
        CreateTk("TK", new Vector2(-616f, 200f), new Vector2(132f, 82f));
        CreateFocus("FOCUS", new Vector2(-150f, 430f), new Vector2(146f, 78f));
        CreateKey("RAG", KeyCode.X, new Vector2(-762f, 104f), new Vector2(122f, 82f), 19);
        CreateAbility(new Vector2(-762f, 200f), new Vector2(122f, 82f));
        CreateKey("II", KeyCode.Escape, new Vector2(330f, -16f), new Vector2(84f, 64f), 30, new Vector2(0f, 1f));
        CreateSettingsButton("SET", gameplayPanel.transform, new Vector2(426f, -16f), new Vector2(84f, 64f), new Vector2(0f, 1f));

        menuSettingsButton = CreateSettingsButton("SETTINGS", safeAreaRect, new Vector2(-30f, -116f), new Vector2(178f, 64f), Vector2.one);
        BuildSettingsPanel();
        BuildSwapUi();
    }

    private void CreateJoystick(Vector2 pos)
    {
        Vector2 size = new Vector2(300f, 300f);
        GameObject go = CreateShell("Move Stick", size, gameplayPanel.transform, true);
        PlaceStick(go.GetComponent<RectTransform>(), Vector2.zero, pos, size);
        RectTransform knob = CreateKnob(go.transform, "Move Knob", 108f, new Color(.18f, .82f, 1f, .88f), new Color(.68f, .96f, 1f, 1f));
        HGGunsawJoystick stick = go.AddComponent<HGGunsawJoystick>(); stick.knob = knob; stick.radius = 105f; stick.visual = go.GetComponent<HGGunsawControlVisual>();
    }

    private void CreateFireStick(Vector2 pos)
    {
        Vector2 size = new Vector2(300f, 300f);
        GameObject go = CreateShell("Fire Stick", size, gameplayPanel.transform, true);
        PlaceStick(go.GetComponent<RectTransform>(), new Vector2(1f, 0f), pos, size);
        RectTransform knob = CreateKnob(go.transform, "Fire Knob", 108f, new Color(1f, .2f, .16f, .9f), new Color(1f, .72f, .68f, 1f));
        HGGunsawControlVisual visual = go.GetComponent<HGGunsawControlVisual>();
        visual.idleColor = new Color(.18f, .025f, .025f, .48f); visual.pressedColor = new Color(1f, .14f, .1f, .92f);
        visual.idleOutlineColor = new Color(1f, .35f, .3f, .55f); visual.pressedOutlineColor = new Color(1f, .78f, .74f, 1f);
        HGGunsawFireStick stick = go.AddComponent<HGGunsawFireStick>(); stick.knob = knob; stick.radius = 105f; stick.cancelZone = .24f; stick.fireThreshold = .92f; stick.visual = visual;
    }

    private void CreateKey(string label, KeyCode key, Vector2 pos, Vector2 size, int font, Vector2? anchor = null)
    {
        GameObject go = CreateShell(label, size, gameplayPanel.transform, false); Place(go.GetComponent<RectTransform>(), anchor ?? new Vector2(1f, 0f), pos, size);
        HGGunsawKeyButton b = go.AddComponent<HGGunsawKeyButton>(); b.key = key; b.visual = go.GetComponent<HGGunsawControlVisual>(); CreateLabel(go.transform, label, font, Color.white);
    }
    private void CreateAbility(Vector2 pos, Vector2 size)
    {
        GameObject go = CreateShell("ABILITY", size, gameplayPanel.transform, false);
        Place(go.GetComponent<RectTransform>(), new Vector2(1f, 0f), pos, size);
        HGGunsawControlVisual visual = go.GetComponent<HGGunsawControlVisual>();
        visual.idleColor = new Color(.16f, .05f, .2f, .5f); visual.pressedColor = new Color(.72f, .3f, 1f, .9f);
        visual.idleOutlineColor = new Color(.82f, .55f, 1f, .6f); visual.pressedOutlineColor = new Color(.95f, .85f, 1f, 1f);
        CreateLabel(go.transform, "", 19, new Color(.95f, .86f, 1f));
        HGGunsawAbilityButton b = go.AddComponent<HGGunsawAbilityButton>();
        b.visual = visual;
        b.label = go.GetComponentInChildren<Text>();
    }
    private void CreateKick(string label, Vector2 pos, Vector2 size) { GameObject go = CreateShell(label, size, gameplayPanel.transform, false); Place(go.GetComponent<RectTransform>(), new Vector2(1f, 0f), pos, size); HGGunsawKickButton b = go.AddComponent<HGGunsawKickButton>(); b.visual = go.GetComponent<HGGunsawControlVisual>(); CreateLabel(go.transform, label, 21, Color.white); }
    private void CreateUse(string label, Vector2 pos, Vector2 size) { GameObject go = CreateShell(label, size, gameplayPanel.transform, false); Place(go.GetComponent<RectTransform>(), new Vector2(1f, 0f), pos, size); HGGunsawUseButton b = go.AddComponent<HGGunsawUseButton>(); b.visual = go.GetComponent<HGGunsawControlVisual>(); CreateLabel(go.transform, label, 21, Color.white); }
    private void CreateFocus(string label, Vector2 pos, Vector2 size) { GameObject go = CreateShell(label, size, gameplayPanel.transform, false); Place(go.GetComponent<RectTransform>(), new Vector2(1f, 0f), pos, size); HGGunsawFocusButton b = go.AddComponent<HGGunsawFocusButton>(); b.visual = go.GetComponent<HGGunsawControlVisual>(); CreateLabel(go.transform, label, 19, Color.white); }
    private void CreateTk(string label, Vector2 pos, Vector2 size) { GameObject go = CreateShell(label, size, gameplayPanel.transform, false); Place(go.GetComponent<RectTransform>(), new Vector2(1f, 0f), pos, size); HGGunsawTkButton b = go.AddComponent<HGGunsawTkButton>(); b.visual = go.GetComponent<HGGunsawControlVisual>(); CreateLabel(go.transform, label, 24, new Color(.75f, .92f, 1f)); }

    private GameObject CreateSettingsButton(string label, Transform parent, Vector2 pos, Vector2 size, Vector2 anchor)
    {
        GameObject go = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button)); go.transform.SetParent(parent, false); Place(go.GetComponent<RectTransform>(), anchor, pos, size);
        go.GetComponent<Image>().color = new Color(.025f, .035f, .055f, .78f); go.GetComponent<Outline>().effectColor = new Color(1f, 1f, 1f, .42f);
        CreateLabel(go.transform, label, 18, Color.white); go.GetComponent<Button>().onClick.AddListener(delegate { settingsOpen = true; GunsawHaptics.UiTick(); }); return go;
    }

    private void BuildSettingsPanel()
    {
        settingsPanel = FullRect("Mobile Settings", safeAreaRect);
        Image shade = settingsPanel.AddComponent<Image>(); shade.color = new Color(0f, 0f, 0f, .84f); shade.raycastTarget = true;
        GameObject card = new GameObject("Card", typeof(RectTransform), typeof(Image), typeof(Outline)); card.transform.SetParent(settingsPanel.transform, false); RectTransform r = card.GetComponent<RectTransform>(); r.anchorMin = r.anchorMax = new Vector2(.5f, .5f); r.pivot = new Vector2(.5f, .5f); r.sizeDelta = new Vector2(680f, 520f);
        card.GetComponent<Image>().color = new Color(.025f, .045f, .075f, .98f); card.GetComponent<Outline>().effectColor = new Color(.2f, .85f, 1f, .85f); card.GetComponent<Outline>().effectDistance = new Vector2(3f, -3f);
        Text title = CreateLabel(card.transform, "MOBILE SETTINGS / 모바일 설정", 30, Color.white); RectTransform tr = title.rectTransform; tr.anchorMin = tr.anchorMax = new Vector2(.5f, 1f); tr.pivot = new Vector2(.5f, 1f); tr.anchoredPosition = new Vector2(0f, -34f); tr.sizeDelta = new Vector2(620f, 64f);
        hapticText = CreateOption(card.transform, new Vector2(0f, 92f), delegate { GunsawHaptics.SetEnabled(!GunsawHaptics.Enabled); });
        focusText = CreateOption(card.transform, new Vector2(0f, -4f), delegate { PlayerPrefs.SetInt("gunsaw_focus_hold", PlayerPrefs.GetInt("gunsaw_focus_hold", 0) == 0 ? 1 : 0); PlayerPrefs.Save(); GunsawHaptics.Confirm(); });
        Text vsync = CreateOption(card.transform, new Vector2(0f, -100f), null); vsync.text = "VSYNC: ON";
        GameObject close = CreateOptionObject(card.transform, new Vector2(0f, -202f), delegate { settingsOpen = false; GunsawHaptics.Confirm(); }); Text closeText = close.GetComponentInChildren<Text>(); closeText.text = "CLOSE / 닫기";
        settingsPanel.SetActive(false);
    }

    private void BuildSwapUi()
    {
        swapListButton = new GameObject("Swap List Button", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button));
        swapListButton.transform.SetParent(safeAreaRect, false);
        RectTransform buttonRect = swapListButton.GetComponent<RectTransform>();
        buttonRect.anchorMin = buttonRect.anchorMax = new Vector2(.5f, 0f);
        buttonRect.pivot = new Vector2(.5f, 0f);
        buttonRect.anchoredPosition = new Vector2(0f, 72f);
        buttonRect.sizeDelta = new Vector2(270f, 82f);
        swapListButton.GetComponent<Image>().color = new Color(.08f, .12f, .17f, .96f);
        swapListButton.GetComponent<Outline>().effectColor = new Color(.25f, .9f, 1f, .9f);
        CreateLabel(swapListButton.transform, "SWAP LIST", 22, Color.white);
        swapListButton.GetComponent<Button>().onClick.AddListener(OpenSwapList);

        swapListPanel = FullRect("Mobile Swap List", safeAreaRect);
        Image shade = swapListPanel.AddComponent<Image>();
        shade.color = new Color(0f, 0f, 0f, .8f);
        shade.raycastTarget = true;

        GameObject card = new GameObject("Swap Card", typeof(RectTransform), typeof(Image), typeof(Outline));
        card.transform.SetParent(swapListPanel.transform, false);
        RectTransform cardRect = card.GetComponent<RectTransform>();
        cardRect.anchorMin = cardRect.anchorMax = cardRect.pivot = new Vector2(.5f, .5f);
        cardRect.sizeDelta = new Vector2(620f, 650f);
        card.GetComponent<Image>().color = new Color(.025f, .045f, .07f, .98f);
        card.GetComponent<Outline>().effectColor = new Color(.2f, .85f, 1f, .85f);

        Text title = CreateLabel(card.transform, "SWAP LIST / 스왑 목록", 28, Color.white);
        RectTransform titleRect = title.rectTransform;
        titleRect.anchorMin = titleRect.anchorMax = new Vector2(.5f, 1f);
        titleRect.pivot = new Vector2(.5f, 1f);
        titleRect.anchoredPosition = new Vector2(0f, -24f);
        titleRect.sizeDelta = new Vector2(560f, 60f);

        GameObject entries = new GameObject("Entries", typeof(RectTransform));
        entries.transform.SetParent(card.transform, false);
        swapListEntries = entries.GetComponent<RectTransform>();
        swapListEntries.anchorMin = Vector2.zero;
        swapListEntries.anchorMax = Vector2.one;
        swapListEntries.offsetMin = new Vector2(30f, 92f);
        swapListEntries.offsetMax = new Vector2(-30f, -94f);

        GameObject close = CreateOptionObject(card.transform, new Vector2(0f, -274f), CloseSwapList);
        close.GetComponent<RectTransform>().sizeDelta = new Vector2(300f, 64f);
        close.GetComponentInChildren<Text>().text = "CLOSE / 닫기";
        swapListButton.SetActive(false);
        swapListPanel.SetActive(false);
    }

    private bool cachedNoVisibleTargets;
    private float nextVisibleCheck;
    private Text swapButtonText;

    private void UpdateSwapUi(bool mobile)
    {
        bool waiting = IsWaitingForSwap();
        if (!waiting) swapListOpen = false;

        if (!waiting) cachedNoVisibleTargets = false;
        else if (Time.unscaledTime >= nextVisibleCheck)
        {
            nextVisibleCheck = Time.unscaledTime + .25f;
            cachedNoVisibleTargets = FindSwapTargets(true).Count == 0;
        }
        bool noVisibleTargets = waiting && cachedNoVisibleTargets;
        if (swapListButton != null)
        {
            bool outOfSwaps = waiting && GameManager.main.swapAmount < 1;
            if (swapButtonText == null) swapButtonText = swapListButton.GetComponentInChildren<Text>();
            swapButtonText.text = outOfSwaps
                ? (GunsawLocalizationRuntime.IsKorean ? "재구성" : "REFORM")
                : (GunsawLocalizationRuntime.IsKorean ? "스왑 목록" : "SWAP LIST");
            swapListButton.SetActive(mobile && !settingsOpen && !swapListOpen && noVisibleTargets);
        }
        if (swapListPanel != null)
            swapListPanel.SetActive(mobile && !settingsOpen && swapListOpen && waiting);

        if (swapListOpen && waiting && Time.unscaledTime >= nextSwapRefresh)
        {
            nextSwapRefresh = Time.unscaledTime + .5f;
            RefreshSwapEntries();
        }
    }

    private static bool IsWaitingForSwap()
    {
        return PlayerScript.player != null && PlayerScript.player.bodyScript != null &&
               !PlayerScript.player.bodyScript.isAlive && GameManager.main != null &&
               GameManager.main.gameType == 0;
    }

    private static System.Collections.Generic.List<BodyScript> FindSwapTargets(bool visibleOnly)
    {
        var result = new System.Collections.Generic.List<BodyScript>();
        if (!IsWaitingForSwap()) return result;
        if (GameManager.main.swapAmount < 1) return result;
        BodyScript current = PlayerScript.player.bodyScript;
        Camera cam = Camera.main;
        BodyScript[] bodies = UnityEngine.Object.FindObjectsOfType<BodyScript>();
        for (int i = 0; i < bodies.Length; i++)
        {
            BodyScript body = bodies[i];
            if (body == null || body == current || !body.swappable || !body.isAlive) continue;
            if (visibleOnly)
            {
                if (cam == null) continue;
                Vector3 view = cam.WorldToViewportPoint(SwapTargetPosition(body));
                if (view.z <= 0f || view.x < 0f || view.x > 1f || view.y < 0f || view.y > 1f) continue;
            }
            result.Add(body);
        }
        result.Sort(delegate(BodyScript a, BodyScript b)
        {
            Vector3 origin = SwapTargetPosition(current);
            float da = (SwapTargetPosition(a) - origin).sqrMagnitude;
            float db = (SwapTargetPosition(b) - origin).sqrMagnitude;
            return da.CompareTo(db);
        });
        return result;
    }

    private void OpenSwapList()
    {
        if (IsWaitingForSwap() && GameManager.main.swapAmount < 1)
        {
            HGInput.PulseVirtualKey(KeyCode.R, 2);
            swapListOpen = false;
            GunsawHaptics.Confirm();
            return;
        }
        swapListOpen = true;
        nextSwapRefresh = 0f;
        swapListKey = "";
        GunsawHaptics.Confirm();
    }

    private void CloseSwapList()
    {
        swapListOpen = false;
        GunsawHaptics.UiTick();
    }

    private string swapListKey = "";

    private void RefreshSwapEntries()
    {
        if (swapListEntries == null) return;
        var targets = FindSwapTargets(false);
        var key = new System.Text.StringBuilder();
        for (int i = 0; i < Mathf.Min(6, targets.Count); i++) key.Append(targets[i].GetInstanceID()).Append(',');
        if (key.ToString() == swapListKey && swapListEntries.childCount > 0) return;
        swapListKey = key.ToString();
        for (int i = swapListEntries.childCount - 1; i >= 0; i--)
            UnityEngine.Object.Destroy(swapListEntries.GetChild(i).gameObject);

        int count = Mathf.Min(6, targets.Count);
        if (count == 0)
        {
            CreateSwapEntry(GunsawLocalizationRuntime.IsKorean ? "재구성" : "REFORM", 0f, delegate
            {
                HGInput.PulseVirtualKey(KeyCode.R, 2);
                swapListOpen = false;
                GunsawHaptics.Confirm();
            });
            return;
        }

        float startY = count <= 4 ? 130f : 180f;
        for (int i = 0; i < count; i++)
        {
            BodyScript target = targets[i];
            string label = string.IsNullOrEmpty(target.characterName) ? "TARGET " + (i + 1) : target.characterName;
            float y = startY - i * 70f;
            CreateSwapEntry(label, y, delegate { SelectSwapTarget(target); });
        }
    }

    private void CreateSwapEntry(string label, float y, UnityEngine.Events.UnityAction callback)
    {
        GameObject entry = new GameObject("Swap Entry", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button));
        entry.transform.SetParent(swapListEntries, false);
        RectTransform r = entry.GetComponent<RectTransform>();
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f);
        r.anchoredPosition = new Vector2(0f, y);
        r.sizeDelta = new Vector2(500f, 58f);
        entry.GetComponent<Image>().color = new Color(.06f, .12f, .18f, .96f);
        entry.GetComponent<Outline>().effectColor = new Color(.4f, .9f, 1f, .7f);
        CreateLabel(entry.transform, label, 20, Color.white);
        entry.GetComponent<Button>().onClick.AddListener(callback);
    }

    private void SelectSwapTarget(BodyScript target)
    {
        if (target == null || !target.isAlive || !target.swappable || !IsWaitingForSwap()) return;
        GameManager gm = GameManager.main;
        if (gm.swapAmount < 1 || target.limbs == null || target.limbs.Count == 0 || target.limbs[0] == null)
        {
            if (Camera.main == null) return;
            HGInput.SetVirtualMousePosition(Camera.main.WorldToScreenPoint(SwapTargetPosition(target)));
            HGInput.PulseVirtualKey(KeyCode.Mouse0, 2);
        }
        else
        {
            if (MissionManager.main != null && !target.wasAlly) MissionManager.main.EnemyKilled();
            gm.Switch(target.limbs[0]);
            gm.swapAmount--;
        }
        swapListOpen = false;
        GunsawHaptics.Confirm();
    }

    private static Vector3 SwapTargetPosition(BodyScript body)
    {
        return body != null && body.mainTorso != null ? body.mainTorso.transform.position : body.transform.position;
    }

    private Text CreateOption(Transform parent, Vector2 pos, UnityEngine.Events.UnityAction callback) { return CreateOptionObject(parent, pos, callback).GetComponentInChildren<Text>(); }
    private GameObject CreateOptionObject(Transform parent, Vector2 pos, UnityEngine.Events.UnityAction callback)
    {
        GameObject go = new GameObject("Option", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button)); go.transform.SetParent(parent, false); RectTransform r = go.GetComponent<RectTransform>(); r.anchorMin = r.anchorMax = new Vector2(.5f, .5f); r.pivot = new Vector2(.5f, .5f); r.anchoredPosition = pos; r.sizeDelta = new Vector2(520f, 76f);
        go.GetComponent<Image>().color = new Color(.07f, .12f, .18f, .95f); go.GetComponent<Outline>().effectColor = new Color(.5f, .9f, 1f, .65f); Text text = CreateLabel(go.transform, string.Empty, 24, Color.white); if (callback != null) go.GetComponent<Button>().onClick.AddListener(callback); else go.GetComponent<Button>().interactable = false; return go;
    }

    private void RefreshSettingsText()
    {
        if (hapticText != null) hapticText.text = (GunsawLocalizationRuntime.IsKorean ? "햅틱 피드백: " : "HAPTIC FEEDBACK: ") + (GunsawHaptics.Enabled ? "ON" : "OFF");
        if (focusText != null) focusText.text = (GunsawLocalizationRuntime.IsKorean ? "집중 조작: " : "FOCUS MODE: ") + (PlayerPrefs.GetInt("gunsaw_focus_hold", 0) != 0 ? (GunsawLocalizationRuntime.IsKorean ? "누르고 있기" : "HOLD") : (GunsawLocalizationRuntime.IsKorean ? "토글" : "TOGGLE"));
    }

    private static GameObject FullRect(string name, Transform parent) { GameObject go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false); RectTransform r = go.GetComponent<RectTransform>(); r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; return go; }
    private static GameObject CreateShell(string name, Vector2 size, Transform parent, bool stick)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(HGGunsawControlVisual)); go.transform.SetParent(parent, false);
        Image image = go.GetComponent<Image>(); image.sprite = stick ? Circle() : null; image.color = new Color(.025f, .035f, .055f, stick ? .42f : .68f); image.raycastTarget = true;
        Outline outline = go.GetComponent<Outline>(); outline.effectColor = new Color(1f, 1f, 1f, .38f); outline.effectDistance = new Vector2(2f, -2f);
        HGGunsawControlVisual visual = go.GetComponent<HGGunsawControlVisual>(); visual.image = image; visual.outline = outline; return go;
    }
    private static RectTransform CreateKnob(Transform parent, string name, float size, Color color, Color outlineColor) { GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline)); go.transform.SetParent(parent, false); RectTransform r = go.GetComponent<RectTransform>(); r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f); r.sizeDelta = new Vector2(size, size); Image i = go.GetComponent<Image>(); i.sprite = Circle(); i.color = color; i.raycastTarget = false; go.GetComponent<Outline>().effectColor = outlineColor; return r; }
    private static void PlaceStick(RectTransform r, Vector2 anchor, Vector2 edgePosition, Vector2 size) { r.anchorMin = r.anchorMax = anchor; r.pivot = new Vector2(.5f, .5f); float x = anchor.x > .5f ? edgePosition.x - size.x * .5f : edgePosition.x + size.x * .5f; float y = edgePosition.y + size.y * .5f; r.anchoredPosition = new Vector2(x, y); r.sizeDelta = size; }
    private static void Place(RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size) { r.anchorMin = r.anchorMax = anchor; r.pivot = new Vector2(anchor.x > .5f ? 1f : 0f, anchor.y > .5f ? 1f : 0f); r.anchoredPosition = pos; r.sizeDelta = size; }
    private static Text CreateLabel(Transform parent, string value, int fontSize, Color color)
    {
        GameObject go = new GameObject("Label", typeof(RectTransform), typeof(Text), typeof(Outline)); go.transform.SetParent(parent, false); RectTransform r = go.GetComponent<RectTransform>(); r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        Text t = go.GetComponent<Text>(); t.text = value; t.alignment = TextAnchor.MiddleCenter; Font ko = GunsawLocalizationRuntime.GetKoreanSystemFont(); t.font = ko != null ? ko : Resources.GetBuiltinResource<Font>("Arial.ttf"); t.fontSize = fontSize; t.fontStyle = FontStyle.Bold; t.color = color; t.raycastTarget = false;
        Outline o = go.GetComponent<Outline>(); o.effectColor = new Color(0f, 0f, 0f, .84f); o.effectDistance = new Vector2(2f, -2f); return t;
    }
    private static Sprite Circle()
    {
        if (circle != null) return circle; const int n = 96; Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false); Vector2 c = new Vector2((n - 1) * .5f, (n - 1) * .5f);
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float a = Mathf.Clamp01((n * .5f - Vector2.Distance(new Vector2(x, y), c)) / 2f); tex.SetPixel(x, y, new Color(1f, 1f, 1f, a)); }
        tex.Apply(); circle = Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(.5f, .5f), 100f); return circle;
    }
    private void ApplySafeArea(bool force)
    {
        if (safeAreaRect == null || Screen.width <= 0 || Screen.height <= 0) return; Rect area = Screen.safeArea; Vector2Int size = new Vector2Int(Screen.width, Screen.height); if (!force && area == lastSafeArea && size == lastScreenSize) return; lastSafeArea = area; lastScreenSize = size;
        Vector2 min = area.position; Vector2 max = area.position + area.size; min.x /= Screen.width; min.y /= Screen.height; max.x /= Screen.width; max.y /= Screen.height; safeAreaRect.anchorMin = min; safeAreaRect.anchorMax = max; safeAreaRect.offsetMin = safeAreaRect.offsetMax = Vector2.zero;
    }
}
