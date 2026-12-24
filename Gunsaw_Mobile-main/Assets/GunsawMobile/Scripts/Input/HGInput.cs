using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

public static class HGInput
{
    private static readonly HashSet<KeyCode> VirtualHeld = new HashSet<KeyCode>();
    private static readonly Dictionary<KeyCode, int> VirtualDownFrame = new Dictionary<KeyCode, int>();
    private static readonly Dictionary<KeyCode, int> VirtualUpFrame = new Dictionary<KeyCode, int>();
    private static readonly HashSet<int> UiPointerIds = new HashSet<int>();

    private static Vector3 virtualMousePosition;
    private static bool hasVirtualMouse;
    private static Vector2 virtualMove;
    private static float uiBlockUntil;

    public static bool IsUiPointerBlocked
    {
        get
        {
            if (UiPointerIds.Count > 0 || Time.unscaledTime < uiBlockUntil)
                return true;

            if (Input.touchCount > 0 && EventSystem.current != null)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch t = Input.GetTouch(i);
                    if (EventSystem.current.IsPointerOverGameObject(t.fingerId))
                        return true;
                }
            }
            return false;
        }
    }

    public static Vector3 mousePosition
    {
        get
        {
            if (hasVirtualMouse) return virtualMousePosition;
            if (!Application.isMobilePlatform && Input.mousePresent)
                return Input.mousePosition;
            return new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f);
        }
    }

    public static void BeginUiPointer(int pointerId)
    {
        UiPointerIds.Add(pointerId);
        uiBlockUntil = Mathf.Max(uiBlockUntil, Time.unscaledTime + 0.25f);
    }

    public static void EndUiPointer(int pointerId)
    {
        UiPointerIds.Remove(pointerId);
        uiBlockUntil = Mathf.Max(uiBlockUntil, Time.unscaledTime + 0.25f);
    }

    public static bool IsUiPointer(int pointerId)
    {
        return UiPointerIds.Contains(pointerId);
    }

    public static bool IsVirtualKeyHeld(KeyCode key)
    {
        return VirtualHeld.Contains(key);
    }

    public static Vector2 VirtualMove
    {
        get { return virtualMove; }
    }

    public static void CancelAllUiPointers()
    {
        UiPointerIds.Clear();
        uiBlockUntil = Mathf.Max(uiBlockUntil, Time.unscaledTime + 0.25f);
    }

    public static Func<KeyCode, bool> KeyFilter;

    private static bool Filtered(KeyCode key)
    {
        Func<KeyCode, bool> f = KeyFilter;
        if (f == null) return false;
        try { return f(key); }
        catch (Exception) { return false; }
    }

    public static bool GetKey(KeyCode key)
    {
        if (Filtered(key)) return false;
        if (VirtualHeld.Contains(key))
        {
            int down;
            if (!VirtualDownFrame.TryGetValue(key, out down) || down <= Time.frameCount) return true;
        }
        if (IsMouseKey(key) && IsUiPointerBlocked) return false;
        return Input.GetKey(key);
    }

    public static bool GetKeyDown(KeyCode key)
    {
        if (Filtered(key)) return false;
        int f;
        if (VirtualDownFrame.TryGetValue(key, out f) && f == Time.frameCount) return true;
        if (IsMouseKey(key) && IsUiPointerBlocked) return false;
        return Input.GetKeyDown(key);
    }

    public static bool GetKeyUp(KeyCode key)
    {
        if (Filtered(key)) return false;
        int f;
        if (VirtualUpFrame.TryGetValue(key, out f) && f == Time.frameCount) return true;
        if (IsMouseKey(key) && IsUiPointerBlocked) return false;
        return Input.GetKeyUp(key);
    }

    public static bool GetMouseButton(int button) { return GetKey(MouseKey(button)); }
    public static bool GetMouseButtonDown(int button) { return GetKeyDown(MouseKey(button)); }
    public static bool GetMouseButtonUp(int button) { return GetKeyUp(MouseKey(button)); }

    public static float GetAxisRaw(string axisName)
    {
        if (string.Equals(axisName, "Horizontal", StringComparison.OrdinalIgnoreCase))
        {
            if (Mathf.Abs(virtualMove.x) > 0.001f) return virtualMove.x;
            float v = 0f;
            if (VirtualHeld.Contains(KeyCode.A) || VirtualHeld.Contains(KeyCode.LeftArrow)) v -= 1f;
            if (VirtualHeld.Contains(KeyCode.D) || VirtualHeld.Contains(KeyCode.RightArrow)) v += 1f;
            if (Mathf.Abs(v) > 0.001f) return Mathf.Clamp(v, -1f, 1f);
        }
        else if (string.Equals(axisName, "Vertical", StringComparison.OrdinalIgnoreCase))
        {
            if (Mathf.Abs(virtualMove.y) > 0.001f) return virtualMove.y;
            float v = 0f;
            if (VirtualHeld.Contains(KeyCode.S) || VirtualHeld.Contains(KeyCode.DownArrow)) v -= 1f;
            if (VirtualHeld.Contains(KeyCode.W) || VirtualHeld.Contains(KeyCode.UpArrow)) v += 1f;
            if (Mathf.Abs(v) > 0.001f) return Mathf.Clamp(v, -1f, 1f);
        }
        try { return Input.GetAxisRaw(axisName); } catch { return 0f; }
    }

    public static float GetAxis(string axisName)
    {
        float v = GetAxisRaw(axisName);
        if (Mathf.Abs(v) > 0.001f) return v;
        try { return Input.GetAxis(axisName); } catch { return 0f; }
    }

    public static void SetVirtualKey(KeyCode key, bool pressed)
    {
        if (key == KeyCode.None) return;
        if (pressed)
        {
            if (VirtualHeld.Add(key)) VirtualDownFrame[key] = Time.frameCount + 1;
        }
        else if (VirtualHeld.Remove(key))
        {
            VirtualUpFrame[key] = Time.frameCount + 1;
        }
    }

    public static void SetVirtualMousePosition(Vector2 position)
    {
        virtualMousePosition = new Vector3(
            Mathf.Clamp(position.x, 0f, Mathf.Max(0f, Screen.width)),
            Mathf.Clamp(position.y, 0f, Mathf.Max(0f, Screen.height)), 0f);
        hasVirtualMouse = true;
    }

    public static void SetVirtualMove(Vector2 move)
    {
        virtualMove = Vector2.ClampMagnitude(move, 1f);
        const float keyThreshold = 0.24f;
        SetVirtualKey(KeyCode.A, virtualMove.x < -keyThreshold);
        SetVirtualKey(KeyCode.D, virtualMove.x > keyThreshold);
        SetVirtualKey(KeyCode.S, virtualMove.y < -keyThreshold);
        SetVirtualKey(KeyCode.W, virtualMove.y > keyThreshold);
    }

    public static void PulseVirtualKey(KeyCode key, int frames = 2)
    {
        HGInputDriver.Pulse(key, Mathf.Max(1, frames));
    }

    public static void ReleaseAll()
    {
        virtualMove = Vector2.zero;
        if (VirtualHeld.Count > 0)
        {
            KeyCode[] keys = new KeyCode[VirtualHeld.Count];
            VirtualHeld.CopyTo(keys);
            for (int i = 0; i < keys.Length; i++) SetVirtualKey(keys[i], false);
        }
        CancelAllUiPointers();
    }

    internal static void PruneOldEdges()
    {
        Prune(VirtualDownFrame);
        Prune(VirtualUpFrame);
    }

    private static void Prune(Dictionary<KeyCode, int> dict)
    {
        if (dict.Count == 0) return;
        List<KeyCode> remove = null;
        foreach (KeyValuePair<KeyCode, int> p in dict)
        {
            if (p.Value < Time.frameCount - 1)
            {
                if (remove == null) remove = new List<KeyCode>();
                remove.Add(p.Key);
            }
        }
        if (remove == null) return;
        for (int i = 0; i < remove.Count; i++) dict.Remove(remove[i]);
    }

    private static bool IsMouseKey(KeyCode key)
    {
        return key == KeyCode.Mouse0 || key == KeyCode.Mouse1 || key == KeyCode.Mouse2;
    }

    private static KeyCode MouseKey(int button)
    {
        return button == 0 ? KeyCode.Mouse0 : button == 1 ? KeyCode.Mouse1 : button == 2 ? KeyCode.Mouse2 : KeyCode.None;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (UnityEngine.Object.FindObjectOfType<HGInputDriver>() != null) return;
        GameObject go = new GameObject("HG Android Input Driver");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<HGInputDriver>();
    }
}

public sealed class HGInputDriver : MonoBehaviour
{
    private sealed class PulseState { public KeyCode key; public int releaseFrame; }
    private static readonly List<PulseState> pulses = new List<PulseState>();
    private readonly List<RaycastResult> touchRaycastResults = new List<RaycastResult>(8);

    public static void Pulse(KeyCode key, int frames)
    {
        HGInput.SetVirtualKey(key, true);
        pulses.Add(new PulseState { key = key, releaseFrame = Time.frameCount + frames });
    }

    private void Awake()
    {
        Input.simulateMouseWithTouches = false;
        DontDestroyOnLoad(gameObject);
    }

    private void Update()
    {
        if (Input.simulateMouseWithTouches) Input.simulateMouseWithTouches = false;
        HGInput.PruneOldEdges();
        for (int i = pulses.Count - 1; i >= 0; i--)
        {
            if (Time.frameCount >= pulses[i].releaseFrame)
            {
                HGInput.SetVirtualKey(pulses[i].key, false);
                pulses.RemoveAt(i);
            }
        }
    }

    private void LateUpdate()
    {
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch touch = Input.GetTouch(i);
            if (touch.phase != TouchPhase.Began && touch.phase != TouchPhase.Moved) continue;
            if (HGInput.IsUiPointer(touch.fingerId) || IsOverUi(touch)) continue;
            HGInput.SetVirtualMousePosition(touch.position);
            if (touch.phase == TouchPhase.Began && IsWaitingForSwap())
                HGInput.PulseVirtualKey(KeyCode.Mouse0, 2);
        }
    }

    private static bool IsWaitingForSwap()
    {
        return PlayerScript.player != null &&
               PlayerScript.player.bodyScript != null &&
               !PlayerScript.player.bodyScript.isAlive &&
               GameManager.main != null;
    }

    private bool IsOverUi(Touch touch)
    {
        EventSystem system = EventSystem.current;
        if (system == null) return false;
        touchRaycastResults.Clear();
        PointerEventData data = new PointerEventData(system);
        data.pointerId = touch.fingerId;
        data.position = touch.position;
        system.RaycastAll(data, touchRaycastResults);
        return touchRaycastResults.Count > 0;
    }

    private void OnApplicationFocus(bool focused) { if (!focused) HGInput.ReleaseAll(); }
    private void OnApplicationPause(bool paused) { if (paused) HGInput.ReleaseAll(); }
}
