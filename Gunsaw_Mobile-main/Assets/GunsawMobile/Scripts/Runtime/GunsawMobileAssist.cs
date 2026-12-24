using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DefaultExecutionOrder(1000)]
public sealed class GunsawMobileAssist : MonoBehaviour
{
    static GunsawMobileAssist instance;
    float nextReload;
    float nextBind;
    float nextJumpAttempt;
    public static bool HoldingWall { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void InstallDefaultControlsBeforeSceneAwake()
    {
        SetDefault("MoveLeft", 97);
        SetDefault("MoveRight", 100);
        SetDefault("MoveUp", 119);
        SetDefault("MoveDown", 115);
        SetDefault("Jump", 32);
        SetDefault("Fire", 323);
        SetDefault("Levitate", 324);
        SetDefault("Reload", 114);
        SetDefault("Kick", 102);
        SetDefault("Switch1", 49);
        SetDefault("Switch2", 50);
        SetDefault("Switch3", 51);
        SetDefault("Slowmo", 113);
        SetDefault("Ragdoll", 120);
        SetDefault("Walk", 306);
        SetDefault("ViewAmmo", 9);
        SetDefault("Use", 101);
        SetDefault("EnterVehicle", 103);
        SetDefault("Restart", 48);
        SetDefault("ToggleUI", 283);
        SetDefault("ToggleTimer", 92);
        SetDefault("SkipSong", 107);
        SetDefault("Unarmed", 104);
        SetDefault("PickUp", 118);
        PlayerPrefs.Save();
    }

    static void SetDefault(string key, int value)
    {
        if (!PlayerPrefs.HasKey(key)) PlayerPrefs.SetInt(key, value);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (FindObjectOfType<GunsawMobileAssist>() != null) return;
        var g = new GameObject("Gunsaw Mobile Assist");
        DontDestroyOnLoad(g);
        g.AddComponent<GunsawMobileAssist>();
        g.AddComponent<GunsawMobileControls>();
    }

    void Awake() { instance = this; }

    void Update()
    {
        HoldingWall = false;
        AssistWallMovement();
        ContinuousJump();
        AutoReload();
        if (Time.unscaledTime >= nextBind)
        {
            nextBind = Time.unscaledTime + 0.75f;
            BindInventory();
        }
    }

    void ContinuousJump()
    {
        if (!HGInput.IsVirtualKeyHeld(KeyCode.Space) || Time.unscaledTime < nextJumpAttempt) return;
        BodyScript body = PlayerScript.player != null ? PlayerScript.player.bodyScript : null;
        if (body == null || !body.isAlive) return;

        nextJumpAttempt = Time.unscaledTime + 0.08f;
        body.Jump();
    }

    void AssistWallMovement()
    {
        BodyScript body = PlayerScript.player != null ? PlayerScript.player.bodyScript : null;
        if (body == null || !body.isAlive || body.grounded || !body.CanMove()) return;

        float moveX = HGInput.VirtualMove.x;
        if (Mathf.Abs(moveX) < 0.35f) return;
        int direction = moveX > 0f ? 1 : -1;
        Vector2 size = body.GetFullColliderSize() * 0.62f;
        float distance = Mathf.Max(0.22f, body.characterScale * 0.32f);
        RaycastHit2D hit = Physics2D.BoxCast(body.transform.position, size, 0f,
            Vector2.right * direction, distance, LayerMask.GetMask("Ground"));
        if (!hit || Mathf.Abs(hit.normal.x) < 0.55f) return;

        HoldingWall = true;
        if ((direction > 0) != body.isRight) body.SwitchDir(true);
        body.MobileHoldWall(direction);
    }

    void AutoReload()
    {
        if (Time.unscaledTime < nextReload) return;
        var body = GunsawRuntimeBridge.PlayerBody();
        if (body == null || !GunsawRuntimeBridge.Bool(body, "isAlive", false)) return;
        var weapon = GunsawRuntimeBridge.Get(body, "weapon");
        if (weapon == null) return;

        if (GunsawRuntimeBridge.Int(weapon, "ammo", 1) <= 0 &&
            !GunsawRuntimeBridge.Bool(weapon, "isReloading"))
        {
            nextReload = Time.unscaledTime + 0.4f;
            HGInput.PulseVirtualKey(KeyCode.R, 2);
        }
    }

    public static void Face(int dir)
    {
        if (instance == null) return;
        var body = GunsawRuntimeBridge.PlayerBody();
        bool wantRight = dir > 0;
        bool currentRight = GunsawRuntimeBridge.Bool(body, "isRight", wantRight);
        if (currentRight != wantRight) GunsawRuntimeBridge.Invoke(body, "SwitchDir");
    }

    public static void AimDirection(Vector2 direction, float distance)
    {
        Transform tr = GunsawRuntimeBridge.TransformOf(GunsawRuntimeBridge.PlayerBody());
        Camera cam = Camera.main;
        if (!tr || !cam) return;
        if (direction.sqrMagnitude < .001f)
            direction = GunsawRuntimeBridge.Bool(GunsawRuntimeBridge.PlayerBody(), "isRight", true) ? Vector2.right : Vector2.left;
        Vector3 world = tr.position + (Vector3)(direction.normalized * distance);
        HGInput.SetVirtualMousePosition(cam.WorldToScreenPoint(world));
    }

    public static void KickNearest() { KickBestTarget(); }

    public static void KickBestTarget()
    {
        var playerBody = GunsawRuntimeBridge.PlayerBody();
        var playerTransform = GunsawRuntimeBridge.TransformOf(playerBody);
        if (!playerTransform) { HGInput.PulseVirtualKey(KeyCode.F, 2); return; }

        string playerTeam = GunsawRuntimeBridge.String(playerBody, "team", "");
        bool facingRight = GunsawRuntimeBridge.Bool(playerBody, "isRight", true);
        Component best = null;
        float bestScore = float.MaxValue;

        foreach (var body in GunsawRuntimeBridge.FindAll("BodyScript"))
        {
            if ((object)body == playerBody) continue;
            if (!GunsawRuntimeBridge.Bool(body, "isAlive", true)) continue;

            string team = GunsawRuntimeBridge.String(body, "team", "");
            if (!string.IsNullOrEmpty(playerTeam) && team == playerTeam) continue;

            Vector2 delta = body.transform.position - playerTransform.position;
            float distance = delta.magnitude;
            if (distance > 3.15f || Mathf.Abs(delta.y) > 2.1f) continue;
            bool inFront = facingRight ? delta.x >= -.15f : delta.x <= .15f;
            float score = distance + Mathf.Abs(delta.y) * .35f + (inFront ? 0f : .72f);
            if (score < bestScore)
            {
                bestScore = score;
                best = body;
            }
        }

        if (best && Camera.main)
        {
            Rigidbody2D rb = best.GetComponent<Rigidbody2D>();
            Vector3 lead = rb != null ? (Vector3)(rb.velocity * .055f) : Vector3.zero;
            HGInput.SetVirtualMousePosition(Camera.main.WorldToScreenPoint(best.transform.position + lead));
            Face(best.transform.position.x >= playerTransform.position.x ? 1 : -1);
        }
        HGInput.PulseVirtualKey(KeyCode.F, 2);
    }

    public static void InteractAllOnce()
    {
        PulseBound("Use", KeyCode.E);
        PulseBound("PickUp", KeyCode.V);
        PulseBound("EnterVehicle", KeyCode.G);
    }

    static void PulseBound(string pref, KeyCode fallback)
    {
        KeyCode key = (KeyCode)PlayerPrefs.GetInt(pref, (int)fallback);
        if (key == KeyCode.None || key == KeyCode.Mouse0 || key == KeyCode.Mouse1) key = fallback;
        HGInput.PulseVirtualKey(key, 2);
        if (key != fallback) HGInput.PulseVirtualKey(fallback, 2);
    }

    public static void InteractNearestOnly()
    {
        var playerBody = GunsawRuntimeBridge.PlayerBody();
        var playerTransform = GunsawRuntimeBridge.TransformOf(playerBody);
        if (!playerTransform)
        {
            InteractAllOnce();
            return;
        }

        float bestDistance = float.MaxValue;
        int action = 0;
        Component aimTarget = null;

        foreach (var b in GunsawRuntimeBridge.FindAll("ButtonScript"))
        {
            float d = Vector2.Distance(playerTransform.position, b.transform.position);
            if (d <= 1.05f && d < bestDistance)
            {
                bestDistance = d;
                action = 1;
                aimTarget = b;
            }
        }

        MonoBehaviour pickup = null;
        foreach (var candidate in GunsawRuntimeBridge.FindAll("BodyWepPickup"))
        {
            if (candidate && candidate.transform == playerTransform)
            {
                pickup = candidate;
                break;
            }
        }
        if (pickup != null)
        {
            var drop = GunsawRuntimeBridge.Get(pickup, "curDrop") as Component;
            if (drop != null)
            {
                float d = Vector2.Distance(playerTransform.position, drop.transform.position);
                if (d <= 1.35f && d < bestDistance)
                {
                    bestDistance = d;
                    action = 2;
                    aimTarget = drop;
                }
            }
        }

        if (aimTarget && Camera.main)
            HGInput.SetVirtualMousePosition(Camera.main.WorldToScreenPoint(aimTarget.transform.position));

        if (action == 1) HGInput.PulseVirtualKey(KeyCode.E, 2);
        else if (action == 2) HGInput.PulseVirtualKey(KeyCode.V, 2);
        else InteractAllOnce();
    }

    public static void SmartUse(bool longPress)
    {
        if (longPress) InteractNearestOnly();
        else
        {
            AimAtNearestInteractable();
            InteractAllOnce();
        }
    }

    static void AimAtNearestInteractable()
    {
        var playerTransform = GunsawRuntimeBridge.TransformOf(GunsawRuntimeBridge.PlayerBody());
        if (!playerTransform || !Camera.main) return;
        Component best = null;
        float bestD = 1.6f;
        foreach (var b in GunsawRuntimeBridge.FindAll("ButtonScript"))
        {
            float d = Vector2.Distance(playerTransform.position, b.transform.position);
            if (d < bestD) { bestD = d; best = b; }
        }
        foreach (var w in GunsawRuntimeBridge.FindAll("DroppedWeapon"))
        {
            float d = Vector2.Distance(playerTransform.position, w.transform.position);
            if (d < bestD) { bestD = d; best = w; }
        }
        if (best) HGInput.SetVirtualMousePosition(Camera.main.WorldToScreenPoint(best.transform.position));
    }

    void BindInventory()
    {
        var player = GunsawRuntimeBridge.Player();
        var images = GunsawRuntimeBridge.Get(player, "weaponImgs") as Array;
        if (images == null) return;

        for (int i = 0; i < images.Length; i++)
        {
            var obj = images.GetValue(i);
            GameObject go = null;
            if (obj is GameObject) go = (GameObject)obj;
            else if (obj is Component) go = ((Component)obj).gameObject;
            if (!go) continue;

            var relay = go.GetComponent<GunsawWeaponSlotTap>();
            if (!relay)
            {
                relay = go.AddComponent<GunsawWeaponSlotTap>();
                var graphic = go.GetComponent<Graphic>();
                if (graphic)
                {
                    graphic.raycastTarget = true;
                    graphic.raycastPadding = new Vector4(-28f, -34f, -28f, -34f);
                }
            }
            relay.slot = i;
        }
    }
}

public sealed class GunsawWeaponSlotTap : MonoBehaviour, IPointerDownHandler
{
    public int slot;

    public void OnPointerDown(PointerEventData e)
    {
        HGInput.BeginUiPointer(e.pointerId);
        HGInput.EndUiPointer(e.pointerId);
        var body = GunsawRuntimeBridge.PlayerBody();
        if (body != null)
        {
            int currentSlot = GunsawRuntimeBridge.Int(body, "currentWeapon", -1);
            bool unarmed = GunsawRuntimeBridge.Bool(body, "unarmed", false);
            if (currentSlot == slot && !unarmed)
            {
                var weapon = GunsawRuntimeBridge.Get(body, "weapon");
                if (weapon != null) GunsawRuntimeBridge.Invoke(weapon, "ReloadWeapon");
            }
            else
            {
                GunsawRuntimeBridge.Invoke(body, "ChangeWeapon", slot);
            }
        }
    }
}
