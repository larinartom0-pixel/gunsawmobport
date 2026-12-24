using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class HGGunsawAbilityButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    private enum Ability { None, Spit, Tongue, Eat }

    public HGGunsawControlVisual visual;
    public Text label;

    private CanvasGroup group;
    private Ability ability;
    private BodyScript cachedBody;
    private VelvetScript velvet;
    private CrystalTongue tongue;
    private int pointer = int.MinValue;
    private bool held;
    private bool lastKorean;
    private KeyCode heldKey = KeyCode.None;

    private void Awake()
    {
        group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        Apply(Ability.None, true);
    }

    private void Update()
    {
        PlayerScript player = PlayerScript.player;
        BodyScript body = player != null ? player.bodyScript : null;
        if (body != cachedBody)
        {
            cachedBody = body;
            velvet = body != null ? body.GetComponent<VelvetScript>() : null;
            tongue = body != null ? body.GetComponent<CrystalTongue>() : null;
            Ability next = velvet != null ? Ability.Spit
                : tongue != null ? Ability.Tongue
                : body != null && body.GetComponent<AnglerScript>() != null ? Ability.Eat
                : Ability.None;
            if (next != ability) { Release(); Apply(next, false); }
        }
        if (GunsawLocalizationRuntime.IsKorean != lastKorean) Apply(ability, true);

        if (held && ability == Ability.Spit && velvet != null && body != null && body.IsConsc())
            velvet.Shoot();
    }

    private void Apply(Ability next, bool force)
    {
        if (!force && next == ability) return;
        ability = next;
        lastKorean = GunsawLocalizationRuntime.IsKorean;
        bool show = ability != Ability.None;
        if (group != null)
        {
            group.alpha = show ? 1f : 0f;
            group.blocksRaycasts = show;
            group.interactable = show;
        }
        if (label != null)
        {
            switch (ability)
            {
                case Ability.Spit: label.text = lastKorean ? "거미줄" : "SPIT"; break;
                case Ability.Tongue: label.text = lastKorean ? "혀" : "TONGUE"; break;
                case Ability.Eat: label.text = lastKorean ? "먹기" : "EAT"; break;
                default: label.text = ""; break;
            }
        }
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (ability == Ability.None) return;
        pointer = e.pointerId;
        HGInput.BeginUiPointer(pointer);
        held = true;
        if (visual != null) visual.SetPressed(true);
        HGHaptics.Ability();
        switch (ability)
        {
            case Ability.Tongue:
                if (tongue != null && cachedBody != null && cachedBody.IsConsc()) tongue.Tongue();
                break;
            case Ability.Eat:
                heldKey = PlayerKey("MoveDown", KeyCode.S);
                HGInput.SetVirtualKey(heldKey, true);
                break;
        }
        e.Use();
    }

    public void OnPointerUp(PointerEventData e) { Release(); e.Use(); }
    public void OnPointerExit(PointerEventData e) { if (pointer == e.pointerId) Release(); }
    private void OnDisable() { Release(); }

    private void Release()
    {
        held = false;
        if (heldKey != KeyCode.None) { HGInput.SetVirtualKey(heldKey, false); heldKey = KeyCode.None; }
        if (visual != null) visual.SetPressed(false);
        if (pointer != int.MinValue) HGInput.EndUiPointer(pointer);
        pointer = int.MinValue;
    }

    private static KeyCode PlayerKey(string name, KeyCode fallback)
    {
        PlayerScript player = PlayerScript.player;
        KeyCode key;
        if (player != null && player.keys != null && player.keys.TryGetValue(name, out key) && key != KeyCode.None) return key;
        return fallback;
    }
}
