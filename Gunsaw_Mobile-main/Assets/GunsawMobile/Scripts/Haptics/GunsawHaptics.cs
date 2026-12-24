using System;
using System.Collections.Generic;
using UnityEngine;

public static class GunsawHaptics
{
    public static bool Enabled { get { return HGHaptics.Enabled; } }
    public static void SetEnabled(bool value) { HGHaptics.SetEnabled(value); }
    public static float Intensity { get { return HGHaptics.Intensity; } }
    public static void ControlPressed(KeyCode key) { HGHaptics.ControlPressed(key); }
    public static void UiTick() { HGHaptics.UiTick(); }
    public static void Confirm() { HGHaptics.Confirm(); }
    public static void Kick() { HGHaptics.Kick(); }
    public static void DryFire() { HGHaptics.DryFire(); }
    public static void ReloadStart() { HGHaptics.ReloadStart(); }
    public static void ReloadInsert() { HGHaptics.ReloadInsert(); }
    public static void ReloadComplete() { HGHaptics.ReloadComplete(); }
    public static void WeaponSwitch() { HGHaptics.WeaponSwitch(); }
    public static void Focus(bool on) { HGHaptics.Focus(on); }
    public static void LevitateStart() { HGHaptics.LevitateStart(); }
    public static void LevitateRelease() { HGHaptics.LevitateRelease(); }
    public static void HeartbeatPulse() { HGHaptics.HeartbeatPulse(); }
    public static void HeartbeatEcg(float rr) { HGHaptics.HeartbeatEcg(rr); }
    public static void OxygenPulse() { HGHaptics.OxygenPulse(); }
    public static void Death() { HGHaptics.Death(); }
    public static void Explosion(float strength) { HGHaptics.Explosion(strength); }
    public static void Gunshot(object preset) { HGHaptics.Gunshot(preset); }
    public static void Damage(float fraction) { HGHaptics.Damage(fraction); }
    public static void Landing(float downwardSpeed) { HGHaptics.Landing(downwardSpeed); }
}

public sealed class GunsawHapticsGameplayMonitor : MonoBehaviour
{
    private object body, weapon, previousWeapon, player, levit;
    private bool initialized, alive, grounded, reloading, focus, levitating;
    private float health, oxygen, lowestY, nextHeartbeat, nextOxygen, oldShake;
    private int ammo, weaponSlot;
    private Rigidbody2D rb;

    private void Update()
    {
        object newPlayer = GunsawRuntimeBridge.Player();
        object newBody = GunsawRuntimeBridge.PlayerBody();
        if (newPlayer == null || newBody == null) { initialized = false; body = weapon = player = levit = null; return; }
        player = newPlayer; body = newBody;
        weapon = GunsawRuntimeBridge.Get(body, "weapon");
        levit = GunsawRuntimeBridge.Get(player, "levit");
        Component bc = body as Component;
        rb = bc != null ? bc.GetComponent<Rigidbody2D>() : null;

        if (!initialized) { Snapshot(); initialized = true; return; }
        TrackWeapon();
        TrackBody();
        TrackModes();
        TrackShake();
        SnapshotValues();
    }

    private void TrackWeapon()
    {
        if (weapon == null) return;
        int nowAmmo = GunsawRuntimeBridge.Int(weapon, "ammo", ammo);
        bool nowReload = GunsawRuntimeBridge.Bool(weapon, "isReloading", reloading);
        int nowSlot = GunsawRuntimeBridge.Int(body, "currentWeapon", weaponSlot);
        bool weaponChanged = previousWeapon != null && !object.ReferenceEquals(previousWeapon, weapon);

        if (!weaponChanged)
        {
            if (nowAmmo < ammo) GunsawHaptics.Gunshot(GunsawRuntimeBridge.Get(weapon, "stats"));
            else if (nowAmmo > ammo && nowReload) GunsawHaptics.ReloadInsert();
            if (!reloading && nowReload) GunsawHaptics.ReloadStart();
            if (reloading && !nowReload) GunsawHaptics.ReloadComplete();
        }
        if (weaponChanged || nowSlot != weaponSlot) GunsawHaptics.WeaponSwitch();

        if (!nowReload && nowAmmo <= 0 &&
            (HGInput.GetKeyDown(KeyCode.Mouse0) || HGInput.GetMouseButtonDown(0)))
            GunsawHaptics.DryFire();
    }

    private void TrackBody()
    {
        bool nowAlive = GunsawRuntimeBridge.Bool(body, "isAlive", alive);
        float nowHealth = GunsawRuntimeBridge.Float(body, "health", health);
        float maxHealth = Mathf.Max(1f, GunsawRuntimeBridge.Float(body, "maxHealth", 100f));
        bool nowGrounded = GunsawRuntimeBridge.Bool(body, "grounded", grounded);
        float vy = rb != null ? rb.velocity.y : 0f;

        if (!nowGrounded) lowestY = Mathf.Min(lowestY, vy);
        if (!grounded && nowGrounded) { GunsawHaptics.Landing(Mathf.Abs(lowestY)); lowestY = 0f; }
        else if (grounded && !nowGrounded) lowestY = vy;

        if (alive && !nowAlive) GunsawHaptics.Death();
        else if (nowAlive && nowHealth < health) GunsawHaptics.Damage((health - nowHealth) / maxHealth);

        float hpRatio = nowHealth / maxHealth;
        if (nowAlive && hpRatio < .30f && Time.unscaledTime >= nextHeartbeat)
        {
            float bpm = Mathf.Lerp(160f, 100f, Mathf.Clamp01(hpRatio / .30f));
            float rr = 60f / bpm;
            GunsawHaptics.HeartbeatEcg(rr);
            nextHeartbeat = Time.unscaledTime + rr;
        }

        float nowOxygen = GunsawRuntimeBridge.Float(body, "oxygen", oxygen);
        if (nowAlive && nowOxygen < 4f && Time.unscaledTime >= nextOxygen)
        {
            GunsawHaptics.OxygenPulse();
            nextOxygen = Time.unscaledTime + 1.15f;
        }
    }

    private void TrackModes()
    {
        bool nowFocus = GunsawRuntimeBridge.Bool(player, "inSlowmo", focus);
        if (nowFocus != focus) GunsawHaptics.Focus(nowFocus);

        bool nowLevitating = false;
        if (levit != null) nowLevitating = GunsawRuntimeBridge.Get(levit, "currentlyLevitating") != null;
        if (!levitating && nowLevitating) GunsawHaptics.LevitateStart();
        if (levitating && !nowLevitating) GunsawHaptics.LevitateRelease();
    }

    private MonoBehaviour shakeCam;
    private float nextShakeLookup;

    private void TrackShake()
    {
        if (shakeCam == null && Time.unscaledTime >= nextShakeLookup)
        {
            nextShakeLookup = Time.unscaledTime + 1f;
            shakeCam = GunsawRuntimeBridge.FindFirst("CameraFollow");
        }
        MonoBehaviour cam = shakeCam;
        if (cam == null) return;
        float shake = GunsawRuntimeBridge.Float(cam, "screenShakeAmount", 0f);
        if (shake > .28f && shake > oldShake + .15f) GunsawHaptics.Explosion(Mathf.Clamp(shake / 1.5f, .45f, 1f));
        oldShake = shake;
    }

    private void Snapshot()
    {
        alive = GunsawRuntimeBridge.Bool(body, "isAlive", true);
        grounded = GunsawRuntimeBridge.Bool(body, "grounded", false);
        health = GunsawRuntimeBridge.Float(body, "health", 100f);
        oxygen = GunsawRuntimeBridge.Float(body, "oxygen", 30f);
        weaponSlot = GunsawRuntimeBridge.Int(body, "currentWeapon", 0);
        focus = GunsawRuntimeBridge.Bool(player, "inSlowmo", false);
        if (weapon != null) { ammo = GunsawRuntimeBridge.Int(weapon, "ammo", 0); reloading = GunsawRuntimeBridge.Bool(weapon, "isReloading", false); previousWeapon = weapon; }
        levitating = levit != null && GunsawRuntimeBridge.Get(levit, "currentlyLevitating") != null;
        lowestY = rb != null ? rb.velocity.y : 0f;
    }

    private void SnapshotValues()
    {
        alive = GunsawRuntimeBridge.Bool(body, "isAlive", alive);
        grounded = GunsawRuntimeBridge.Bool(body, "grounded", grounded);
        health = GunsawRuntimeBridge.Float(body, "health", health);
        oxygen = GunsawRuntimeBridge.Float(body, "oxygen", oxygen);
        weaponSlot = GunsawRuntimeBridge.Int(body, "currentWeapon", weaponSlot);
        focus = GunsawRuntimeBridge.Bool(player, "inSlowmo", focus);
        if (weapon != null) { ammo = GunsawRuntimeBridge.Int(weapon, "ammo", ammo); reloading = GunsawRuntimeBridge.Bool(weapon, "isReloading", reloading); previousWeapon = weapon; }
        levitating = levit != null && GunsawRuntimeBridge.Get(levit, "currentlyLevitating") != null;
    }
}
