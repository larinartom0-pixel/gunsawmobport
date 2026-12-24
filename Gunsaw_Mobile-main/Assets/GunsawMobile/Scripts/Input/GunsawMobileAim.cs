using UnityEngine;
using UnityEngine.EventSystems;

public sealed class GunsawMobileAim : MonoBehaviour
{
    [Range(0f, 120f)] public float verticalFingerOffset = 34f;
    [Range(0.1f, 1f)] public float rightSideStart = 0.34f;
    private int fingerId = -1;

    private void Update()
    {
        if (GunsawRuntimeBridge.Player() == null)
        {
            fingerId = -1;
            return;
        }

        if (fingerId < 0)
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch t = Input.GetTouch(i);
                if (t.phase != TouchPhase.Began || t.position.x < Screen.width * rightSideStart) continue;
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(t.fingerId)) continue;
                fingerId = t.fingerId;
                SetAim(t.position);
                break;
            }
            return;
        }

        bool found = false;
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch t = Input.GetTouch(i);
            if (t.fingerId != fingerId) continue;
            found = true;
            if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
            {
                fingerId = -1;
                return;
            }
            SetAim(t.position);
            return;
        }
        if (!found) fingerId = -1;
    }

    private void SetAim(Vector2 p)
    {
        p.y += verticalFingerOffset;
        HGInput.SetVirtualMousePosition(p);
    }
}
