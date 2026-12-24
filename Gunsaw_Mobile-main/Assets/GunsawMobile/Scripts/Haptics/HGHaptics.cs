using System;
using System.Collections.Generic;
using UnityEngine;

public static class HGHaptics
{
    public const string Version = "2.0";
    private const string PrefEnabled = "HG_Gunsaw_Haptics";
    private const string PrefIntensity = "HG_Gunsaw_Haptics_Intensity";

    internal const int CLICK = 1, THUD = 2, SPIN = 3, QUICK_RISE = 4, SLOW_RISE = 5, QUICK_FALL = 6, TICK = 7, LOW_TICK = 8;
    internal const int FX_CLICK = 0, FX_DOUBLE_CLICK = 1, FX_TICK = 2, FX_HEAVY_CLICK = 5;

    internal struct Prim
    {
        public int id; public float scale; public int delay;
        public Prim(int id, float scale, int delay = 0) { this.id = id; this.scale = scale; this.delay = delay; }
    }

    internal sealed class Cue
    {
        public readonly string id;
        public readonly int priority;
        public readonly float cooldown;
        public readonly Prim[] prims;
        public readonly int predefined;
        public readonly long[] timings;
        public readonly int[] amplitudes;
        public readonly bool rumble;
        public Cue(string id, int priority, float cooldown, Prim[] prims, int predefined, long[] timings, int[] amplitudes, bool rumble = false)
        {
            this.id = id; this.priority = priority; this.cooldown = cooldown; this.prims = prims; this.predefined = predefined;
            this.timings = timings; this.amplitudes = amplitudes; this.rumble = rumble;
        }
        public float Duration
        {
            get
            {
                long ms = 0;
                for (int i = 0; i < timings.Length; i++) ms += timings[i];
                return ms / 1000f;
            }
        }
    }

    private static Cue C(string id, int pr, float cd, Prim[] prims, int fx, long[] t, int[] a, bool rumble = false)
    {
        return new Cue(id, pr, cd, prims, fx, t, a, rumble);
    }
    private static Prim P(int id, float s, int d = 0) { return new Prim(id, s, d); }

    internal static readonly Cue Direction = C("dir", 1, .035f, new[] { P(LOW_TICK, .55f) }, FX_TICK, new long[] { 0, 8 }, new[] { 0, 60 });
    internal static readonly Cue Ui = C("ui", 1, .04f, new[] { P(TICK, .7f) }, FX_TICK, new long[] { 0, 8 }, new[] { 0, 72 });
    internal static readonly Cue ConfirmC = C("confirm", 3, .08f, new[] { P(CLICK, .6f), P(CLICK, 1f, 45) }, FX_DOUBLE_CLICK, new long[] { 0, 10, 40, 18 }, new[] { 0, 110, 0, 190 });
    internal static readonly Cue JumpC = C("jump", 3, .1f, new[] { P(QUICK_RISE, .55f), P(CLICK, .55f, 10) }, FX_CLICK, new long[] { 0, 10, 8, 22 }, new[] { 0, 90, 0, 165 });
    internal static readonly Cue KickC = C("kick", 5, .1f, new[] { P(THUD, 1f), P(CLICK, .5f, 30) }, FX_HEAVY_CLICK, new long[] { 0, 10, 6, 28, 12, 24 }, new[] { 0, 110, 0, 220, 0, 80 });
    internal static readonly Cue PistolC = C("pistol", 5, .06f, new[] { P(CLICK, 1f), P(THUD, .45f, 12) }, FX_HEAVY_CLICK, new long[] { 0, 12, 8, 26, 20, 16 }, new[] { 0, 160, 0, 236, 0, 70 });
    internal static readonly Cue RifleC = C("rifle", 5, .04f, new[] { P(CLICK, .9f), P(LOW_TICK, .6f, 14) }, FX_CLICK, new long[] { 0, 9, 6, 18, 14, 22 }, new[] { 0, 175, 0, 245, 0, 90 });
    internal static readonly Cue RifleSoftC = C("rifle", 5, .04f, new[] { P(CLICK, .6f), P(LOW_TICK, .4f, 14) }, FX_TICK, new long[] { 0, 8, 6, 14 }, new[] { 0, 120, 0, 175 });
    internal static readonly Cue ShotgunC = C("shotgun", 7, .13f, new[] { P(THUD, 1f), P(CLICK, 1f, 8), P(QUICK_FALL, .8f, 20) }, FX_HEAVY_CLICK, new long[] { 0, 16, 8, 46, 16, 70 }, new[] { 0, 220, 0, 255, 0, 120 });
    internal static readonly Cue HeavyGunC = C("heavy", 7, .12f, new[] { P(THUD, 1f), P(THUD, .7f, 35), P(QUICK_FALL, .6f, 20) }, FX_HEAVY_CLICK, new long[] { 0, 22, 10, 55, 18, 60 }, new[] { 0, 230, 0, 255, 0, 110 });
    internal static readonly Cue DryC = C("dry", 2, .15f, new[] { P(TICK, .5f), P(TICK, .8f, 30) }, FX_DOUBLE_CLICK, new long[] { 0, 7, 18, 7 }, new[] { 0, 60, 0, 95 });
    internal static readonly Cue ReloadStartC = C("reload_start", 2, .14f, new[] { P(TICK, .55f), P(CLICK, .5f, 40) }, FX_TICK, new long[] { 0, 9, 16, 13 }, new[] { 0, 62, 0, 108 });
    internal static readonly Cue ReloadInsertC = C("reload_insert", 2, .07f, new[] { P(CLICK, .65f) }, FX_CLICK, new long[] { 0, 8 }, new[] { 0, 120 });
    internal static readonly Cue ReloadDoneC = C("reload_done", 4, .12f, new[] { P(CLICK, .7f), P(THUD, .6f, 35) }, FX_HEAVY_CLICK, new long[] { 0, 10, 8, 20 }, new[] { 0, 95, 0, 180 });
    internal static readonly Cue SwitchC = C("switch", 2, .08f, new[] { P(TICK, .6f), P(CLICK, .55f, 28) }, FX_TICK, new long[] { 0, 7, 12, 7 }, new[] { 0, 70, 0, 106 });
    internal static readonly Cue DamageLightC = C("damage_l", 5, .13f, new[] { P(THUD, .6f) }, FX_CLICK, new long[] { 0, 18, 10, 20 }, new[] { 0, 105, 0, 155 });
    internal static readonly Cue DamageMediumC = C("damage_m", 6, .2f, new[] { P(THUD, .9f), P(QUICK_FALL, .6f, 15) }, FX_HEAVY_CLICK, new long[] { 0, 22, 10, 34, 18, 30 }, new[] { 0, 150, 0, 222, 0, 95 }, true);
    internal static readonly Cue DamageHeavyC = C("damage_h", 8, .3f, new[] { P(THUD, 1f), P(THUD, .8f, 40), P(QUICK_FALL, .8f, 20) }, FX_HEAVY_CLICK, new long[] { 0, 28, 10, 48, 16, 80 }, new[] { 0, 228, 0, 255, 0, 140 }, true);
    internal static readonly Cue LandingLightC = C("land_l", 3, .16f, new[] { P(LOW_TICK, .8f) }, FX_TICK, new long[] { 0, 15, 10, 20 }, new[] { 0, 82, 0, 136 });
    internal static readonly Cue LandingHeavyC = C("land_h", 6, .28f, new[] { P(THUD, 1f), P(QUICK_FALL, .7f, 25) }, FX_HEAVY_CLICK, new long[] { 0, 24, 10, 44, 20, 45 }, new[] { 0, 175, 0, 240, 0, 105 }, true);
    internal static readonly Cue ExplosionC = C("explosion", 9, .4f, new[] { P(THUD, 1f), P(THUD, 1f, 30), P(SPIN, .8f, 20), P(QUICK_FALL, 1f, 40) }, FX_HEAVY_CLICK,
        new long[] { 0, 30, 10, 60, 14, 50, 14, 80, 20, 60 }, new[] { 0, 200, 0, 255, 0, 230, 0, 160, 0, 80 }, true);
    internal static readonly Cue DeathC = C("death", 10, 1.1f, new[] { P(THUD, 1f), P(SLOW_RISE, .8f, 60), P(QUICK_FALL, 1f, 40), P(LOW_TICK, .4f, 160) }, FX_HEAVY_CLICK,
        new long[] { 0, 80, 30, 120, 40, 180, 60, 60 }, new[] { 0, 245, 0, 185, 0, 100, 0, 40 }, true);
    internal static readonly Cue FocusOnC = C("focus_on", 5, .2f, new[] { P(SLOW_RISE, .9f), P(CLICK, .7f, 20) }, FX_DOUBLE_CLICK, new long[] { 0, 10, 18, 18, 18, 30 }, new[] { 0, 62, 0, 128, 0, 210 });
    internal static readonly Cue FocusOffC = C("focus_off", 4, .2f, new[] { P(QUICK_FALL, .8f) }, FX_CLICK, new long[] { 0, 25, 18, 10 }, new[] { 0, 165, 0, 70 });
    internal static readonly Cue LevitStartC = C("levit_start", 4, .16f, new[] { P(QUICK_RISE, .7f), P(SPIN, .5f, 10) }, FX_CLICK, new long[] { 0, 12, 18, 18, 16, 25 }, new[] { 0, 68, 0, 128, 0, 194 });
    internal static readonly Cue LevitReleaseC = C("levit_release", 3, .14f, new[] { P(QUICK_FALL, .7f) }, FX_TICK, new long[] { 0, 18, 18, 8 }, new[] { 0, 135, 0, 62 });
    internal static readonly Cue OxygenC = C("oxygen", 5, .55f, new[] { P(LOW_TICK, .6f), P(LOW_TICK, .8f, 50), P(TICK, 1f, 50) }, FX_TICK, new long[] { 0, 18, 32, 18, 32, 25 }, new[] { 0, 95, 0, 120, 0, 165 });
    internal static readonly Cue AbilityC = C("ability", 6, .2f, new[] { P(QUICK_RISE, .8f), P(THUD, .9f, 15), P(CLICK, .6f, 30) }, FX_HEAVY_CLICK, new long[] { 0, 14, 10, 30, 16, 22 }, new[] { 0, 120, 0, 240, 0, 110 });

    public static bool Enabled
    {
        get
        {
            if (!PlayerPrefs.HasKey(PrefEnabled)) PlayerPrefs.SetInt(PrefEnabled, 1);
            return PlayerPrefs.GetInt(PrefEnabled, 1) != 0;
        }
    }

    public static void SetEnabled(bool value)
    {
        PlayerPrefs.SetInt(PrefEnabled, value ? 1 : 0);
        PlayerPrefs.Save();
        if (value) Confirm();
        else HGHapticsBackend.CancelAll();
    }

    public static float Intensity
    {
        get { return Mathf.Clamp(PlayerPrefs.GetFloat(PrefIntensity, 1f), .35f, 1.35f); }
    }

    public static int Tier { get { return HGHapticsBackend.Tier; } }

    public static void ControlPressed(KeyCode key)
    {
        if (key == KeyCode.A || key == KeyCode.D || key == KeyCode.W || key == KeyCode.S ||
            key == KeyCode.LeftArrow || key == KeyCode.RightArrow || key == KeyCode.UpArrow || key == KeyCode.DownArrow)
            Play(Direction);
        else if (key == KeyCode.Space) Play(JumpC);
        else Play(Ui);
    }

    public static void UiTick() { Play(Ui); }
    public static void Confirm() { Play(ConfirmC); }
    public static void Kick() { Play(KickC); }
    public static void DryFire() { Play(DryC); }
    public static void ReloadStart() { Play(ReloadStartC); }
    public static void ReloadInsert() { Play(ReloadInsertC); }
    public static void ReloadComplete() { Play(ReloadDoneC); }
    public static void WeaponSwitch() { Play(SwitchC); }
    public static void Focus(bool on) { Play(on ? FocusOnC : FocusOffC); }
    public static void LevitateStart() { Play(LevitStartC); }
    public static void LevitateRelease() { Play(LevitReleaseC); }
    public static void HeartbeatPulse() { HeartbeatEcg(.75f); }
    public static void OxygenPulse() { Play(OxygenC); }
    public static void Death() { Play(DeathC, 1f, true); }
    public static void Explosion(float strength) { Play(ExplosionC, Mathf.Clamp(strength, .45f, 1.2f)); }
    public static void Ability() { Play(AbilityC); }

    private static readonly Dictionary<int, Cue> heartbeatCache = new Dictionary<int, Cue>();

    public static void HeartbeatEcg(float rr)
    {
        rr = Mathf.Clamp(rr, .33f, 1.2f);
        int key = Mathf.RoundToInt(rr * 50f);
        Cue beat;
        if (!heartbeatCache.TryGetValue(key, out beat))
        {
            rr = key / 50f;
            float qt = .40f * Mathf.Sqrt(rr);
            long p = 40, pr = (long)Mathf.Lerp(70f, 110f, (rr - .33f) / .87f);
            long r = 24, sw = 16, tw = 45;
            long st = (long)Mathf.Max(40f, qt * 1000f - r - sw - tw * 3);
            beat = C("heartbeat", 4, Mathf.Max(.2f, rr * .8f),
                new[] { P(LOW_TICK, .35f), P(THUD, 1f, (int)(pr)), P(LOW_TICK, .5f, (int)(st + sw)) }, -1,
                new long[] { 0, p, pr, r, sw, st, tw, tw, tw },
                new[] { 0, 46, 0, 255, 120, 0, 60, 118, 54 }, true);
            heartbeatCache[key] = beat;
        }
        Play(beat);
    }

    private static int rapidShots;
    private static float lastShotAt;

    public static void Gunshot(object preset)
    {
        string name = GunsawRuntimeBridge.String(preset, "name", "").ToLowerInvariant();
        int bullets = GunsawRuntimeBridge.Int(preset, "bulletAmount", 1);
        float recoil = GunsawRuntimeBridge.Float(preset, "recoil", 0f);
        float delay = GunsawRuntimeBridge.Float(preset, "fireDelay", .2f);
        float now = Time.unscaledTime;
        rapidShots = now - lastShotAt < .2f ? rapidShots + 1 : 0;
        lastShotAt = now;
        float kick = Mathf.Clamp(.75f + recoil * .2f, .7f, 1.2f);

        if (name.Contains("shotgun") || bullets >= 5) Play(ShotgunC, kick);
        else if (recoil >= 1.4f || name.Contains("sniper") || name.Contains("rocket") || name.Contains("launcher")) Play(HeavyGunC, kick);
        else if (name.Contains("rifle") || name.Contains("smg") || name.Contains("minigun") || delay <= .12f)
            Play((rapidShots & 1) == 0 ? RifleC : RifleSoftC, kick);
        else Play(PistolC, kick);
    }

    public static void Damage(float fraction)
    {
        if (fraction >= .28f) Play(DamageHeavyC, Mathf.Clamp01(.8f + fraction));
        else if (fraction >= .10f) Play(DamageMediumC, Mathf.Clamp01(.7f + fraction));
        else if (fraction > .01f) Play(DamageLightC, .8f);
    }

    public static void Landing(float downwardSpeed)
    {
        if (downwardSpeed >= 10f) Play(LandingHeavyC, Mathf.Clamp(downwardSpeed / 14f, .7f, 1.2f));
        else if (downwardSpeed >= 4.5f) Play(LandingLightC, .85f);
    }

    private static readonly Dictionary<string, float> lastByCue = new Dictionary<string, float>();
    private static float protectedUntil, lastAnyAt = -1f;
    private static int protectedPriority;
    private const float MinGap = .028f;

    internal static void Play(Cue cue, float strength = 1f, bool force = false)
    {
        if (!Enabled || !Application.isFocused) return;
        HGHapticsDriver.EnsureReady();
        float now = Time.unscaledTime;
        float last;
        if (!force)
        {
            if (lastByCue.TryGetValue(cue.id, out last) && now - last < cue.cooldown) return;
            if (now < protectedUntil && cue.priority < protectedPriority) return;
            if (now - lastAnyAt < MinGap && cue.priority <= protectedPriority) return;
        }
        lastByCue[cue.id] = now;
        lastAnyAt = now;
        protectedPriority = cue.priority;
        protectedUntil = now + Mathf.Clamp(cue.Duration * .7f, .03f, .6f);
        HGHapticsBackend.Play(cue, Mathf.Clamp(strength * Intensity, .2f, 1.35f));
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap() { HGHapticsDriver.EnsureReady(); }
}

public sealed class HGHapticsDriver : MonoBehaviour
{
    private static HGHapticsDriver instance;

    public static void EnsureReady()
    {
        if (instance != null) return;
        GameObject go = new GameObject("HG Haptics V2");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<HGHapticsDriver>();
        go.AddComponent<GunsawHapticsGameplayMonitor>();
    }

    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        DontDestroyOnLoad(gameObject);
        HGHapticsBackend.Initialize();
    }

    private void OnApplicationPause(bool paused) { if (paused) HGHapticsBackend.CancelAll(); }
    private void OnApplicationFocus(bool focused) { if (!focused) HGHapticsBackend.CancelAll(); }
}

internal static class HGHapticsBackend
{
    public static int Tier { get; private set; }
    private static bool initialized;

#if UNITY_ANDROID && !UNITY_EDITOR
    private static AndroidJavaObject vibrator, attributes;
    private static AndroidJavaClass effectClass;
    private static int sdkInt;
    private static bool amplitude;
    private static readonly HashSet<int> primitives = new HashSet<int>();
    private static readonly Dictionary<long, AndroidJavaObject> cache = new Dictionary<long, AndroidJavaObject>();
#endif

    public static void Initialize()
    {
        if (initialized) return;
        initialized = true;
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                sdkInt = version.GetStatic<int>("SDK_INT");
            using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            {
                AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                if (sdkInt >= 31)
                {
                    using (AndroidJavaObject manager = activity.Call<AndroidJavaObject>("getSystemService", "vibrator_manager"))
                        if (manager != null) vibrator = manager.Call<AndroidJavaObject>("getDefaultVibrator");
                }
                if (vibrator == null) vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
            }
            bool has = false;
            try { has = vibrator != null && vibrator.Call<bool>("hasVibrator"); } catch { }
            if (!has) { vibrator = null; Tier = 0; return; }

            Tier = 1;
            if (sdkInt >= 26)
            {
                effectClass = new AndroidJavaClass("android.os.VibrationEffect");
                try { amplitude = vibrator.Call<bool>("hasAmplitudeControl"); } catch { }
                if (amplitude) Tier = 2;
                try
                {
                    using (var builder = new AndroidJavaObject("android.media.AudioAttributes$Builder"))
                    {
                        builder.Call<AndroidJavaObject>("setUsage", 14).Dispose();
                        builder.Call<AndroidJavaObject>("setContentType", 4).Dispose();
                        attributes = builder.Call<AndroidJavaObject>("build");
                    }
                }
                catch { attributes = null; }
            }
            if (sdkInt >= 30)
            {
                int[] all = { HGHaptics.CLICK, HGHaptics.THUD, HGHaptics.SPIN, HGHaptics.QUICK_RISE, HGHaptics.SLOW_RISE, HGHaptics.QUICK_FALL, HGHaptics.TICK, HGHaptics.LOW_TICK };
                foreach (int id in all)
                {
                    try { if (vibrator.Call<bool>("areAllPrimitivesSupported", new[] { id })) primitives.Add(id); } catch { }
                }
                if (primitives.Contains(HGHaptics.CLICK) && primitives.Contains(HGHaptics.TICK)) Tier = 3;
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[HG Haptics V2] init failed: " + ex.Message);
            vibrator = null;
            Tier = 0;
        }
#endif
    }

    public static void Play(HGHaptics.Cue cue, float strength)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        Initialize();
        if (vibrator == null) { if (Tier == 0) Handheld.Vibrate(); return; }
        try
        {
            if (sdkInt < 26)
            {
                vibrator.Call("vibrate", cue.timings, -1);
                return;
            }
            int step = Mathf.Clamp(Mathf.RoundToInt(strength * 10f), 2, 14);
            long key = ((long)cue.GetHashCode() << 8) | (uint)step;
            AndroidJavaObject effect;
            if (!cache.TryGetValue(key, out effect) || effect == null)
            {
                effect = Build(cue, step / 10f);
                if (effect == null) return;
                cache[key] = effect;
            }
            if (attributes != null) vibrator.Call("vibrate", effect, attributes);
            else vibrator.Call("vibrate", effect);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[HG Haptics V2] play failed (" + cue.id + "): " + ex.Message);
        }
#endif
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private static AndroidJavaObject Build(HGHaptics.Cue cue, float strength)
    {
        if (cue.rumble && amplitude) return Waveform(cue, strength);
        if (Tier >= 3 && cue.prims != null && cue.prims.Length > 0)
        {
            AndroidJavaObject composed = Compose(cue, strength);
            if (composed != null) return composed;
        }
        if (amplitude) return Waveform(cue, strength);
        if (sdkInt >= 29 && cue.predefined >= 0)
        {
            try { return effectClass.CallStatic<AndroidJavaObject>("createPredefined", cue.predefined); } catch { }
        }
        return effectClass.CallStatic<AndroidJavaObject>("createWaveform", cue.timings, -1);
    }

    private static int Substitute(int id)
    {
        if (primitives.Contains(id)) return id;
        switch (id)
        {
            case HGHaptics.THUD: return primitives.Contains(HGHaptics.CLICK) ? HGHaptics.CLICK : -1;
            case HGHaptics.LOW_TICK: return primitives.Contains(HGHaptics.TICK) ? HGHaptics.TICK : -1;
            case HGHaptics.SPIN: return primitives.Contains(HGHaptics.SLOW_RISE) ? HGHaptics.SLOW_RISE : -1;
            case HGHaptics.QUICK_FALL: return primitives.Contains(HGHaptics.TICK) ? HGHaptics.TICK : -1;
            case HGHaptics.QUICK_RISE:
            case HGHaptics.SLOW_RISE: return primitives.Contains(HGHaptics.TICK) ? HGHaptics.TICK : -1;
            default: return -1;
        }
    }

    private static AndroidJavaObject Compose(HGHaptics.Cue cue, float strength)
    {
        try
        {
            using (AndroidJavaObject composition = effectClass.CallStatic<AndroidJavaObject>("startComposition"))
            {
                int added = 0;
                foreach (HGHaptics.Prim p in cue.prims)
                {
                    int id = Substitute(p.id);
                    if (id < 0) continue;
                    float scale = Mathf.Clamp01(p.scale * strength);
                    if (id != p.id) scale *= .85f;
                    composition.Call<AndroidJavaObject>("addPrimitive", id, scale, Mathf.Max(0, p.delay)).Dispose();
                    added++;
                }
                if (added == 0) return null;
                return composition.Call<AndroidJavaObject>("compose");
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[HG Haptics V2] compose failed (" + cue.id + "): " + ex.Message);
            return null;
        }
    }

    private static AndroidJavaObject Waveform(HGHaptics.Cue cue, float strength)
    {
        int[] scaled = new int[cue.amplitudes.Length];
        for (int i = 0; i < scaled.Length; i++)
            scaled[i] = cue.amplitudes[i] <= 0 ? 0 : Mathf.Clamp(Mathf.RoundToInt(cue.amplitudes[i] * strength), 1, 255);
        return effectClass.CallStatic<AndroidJavaObject>("createWaveform", cue.timings, scaled, -1);
    }
#endif

    public static void CancelAll()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (vibrator != null) { try { vibrator.Call("cancel"); } catch { } }
#endif
    }
}
