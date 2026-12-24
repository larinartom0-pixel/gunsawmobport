using UnityEngine;
using UnityEngine.EventSystems;

public sealed class GunsawTouchCombat : MonoBehaviour
{
    public float longPressSeconds = 0.34f;
    public float dragThresholdPixels = 18f;
    public float verticalAimOffset = 28f;

    private int finger = -1;
    private Vector2 start;
    private float began;
    private bool attackHold;
    private bool levitate;

    private void Update()
    {
        if (GunsawRuntimeBridge.Player() == null) { Cancel(); return; }

        if (finger < 0)
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch t = Input.GetTouch(i);
                if (t.phase != TouchPhase.Began) continue;
                if (HGInput.IsUiPointerBlocked) continue;
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(t.fingerId)) continue;
                Begin(t);
                break;
            }
            return;
        }

        bool found = false;
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch t = Input.GetTouch(i);
            if (t.fingerId != finger) continue;
            found = true;
            Process(t);
            break;
        }
        if (!found) Cancel();
    }

    private void Begin(Touch t)
    {
        finger = t.fingerId;
        start = t.position;
        began = Time.unscaledTime;
        attackHold = false;
        levitate = false;
        SetAim(t.position);
    }

    private void Process(Touch t)
    {
        if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) { End(t); return; }
        float moved = Vector2.Distance(start, t.position);

        if (!attackHold && !levitate)
        {
            if (moved >= dragThresholdPixels)
            {
                attackHold = true;
                HGInput.SetVirtualKey(KeyCode.Mouse0, true);
            }
            else if (Time.unscaledTime - began >= longPressSeconds)
            {
                levitate = true;
                HGInput.SetVirtualKey(KeyCode.Mouse0, false);
                HGInput.SetVirtualKey(KeyCode.Mouse1, true);
                GunsawHaptics.LevitateStart();
            }
        }
        if (attackHold || levitate) SetAim(t.position);
    }

    private void End(Touch t)
    {
        float held = Time.unscaledTime - began;
        float moved = Vector2.Distance(start, t.position);
        SetAim(t.position);
        if (!attackHold && !levitate && held < longPressSeconds && moved < dragThresholdPixels)
            HGInput.PulseVirtualKey(KeyCode.Mouse0, 2);

        if (levitate) GunsawHaptics.LevitateRelease();
        HGInput.SetVirtualKey(KeyCode.Mouse0, false);
        HGInput.SetVirtualKey(KeyCode.Mouse1, false);
        finger = -1;
        attackHold = levitate = false;
    }

    private void SetAim(Vector2 p)
    {
        p.y += verticalAimOffset;
        HGInput.SetVirtualMousePosition(p);
    }

    private void Cancel()
    {
        if (finger >= 0)
        {
            HGInput.SetVirtualKey(KeyCode.Mouse0, false);
            HGInput.SetVirtualKey(KeyCode.Mouse1, false);
        }
        finger = -1;
        attackHold = levitate = false;
    }
}
