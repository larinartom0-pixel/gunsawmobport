using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class HGTouchButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    public KeyCode key;
    public Image image;
    public Text label;
    public float pressedScale = 0.90f;

    private bool pressed;
    private RectTransform rect;
    private Color idleColor;
    private Color downColor;

    public void Configure(KeyCode code, Color idle, Color down)
    {
        key = code;
        idleColor = idle;
        downColor = down;
        rect = transform as RectTransform;
        if (image == null) image = GetComponent<Image>();
        Apply(false);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (pressed) return;
        pressed = true;
        HGInput.BeginUiPointer(eventData.pointerId);
        HGInput.SetVirtualKey(key, true);
        GunsawHaptics.ControlPressed(key);
        Apply(true);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        Release(eventData.pointerId);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (pressed && eventData.dragging) Release(eventData.pointerId);
    }

    private void OnDisable()
    {
        if (pressed)
        {
            pressed = false;
            HGInput.SetVirtualKey(key, false);
        }
        Apply(false);
    }

    private void Release(int pointerId)
    {
        if (!pressed) return;
        pressed = false;
        HGInput.SetVirtualKey(key, false);
        HGInput.EndUiPointer(pointerId);
        Apply(false);
    }

    private void Apply(bool down)
    {
        if (rect == null) rect = transform as RectTransform;
        if (image != null) image.color = down ? downColor : idleColor;
        if (rect != null) rect.localScale = Vector3.one * (down ? pressedScale : 1f);
        if (label != null) label.color = down ? Color.white : new Color(1f, 1f, 1f, 0.88f);
    }
}
