using System;
using System.Collections.Generic;
using System.IO;
using LiteNetLib;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class HGPlazaLink : MonoBehaviour
{
    public const string PlazaScene = "LevelLoader";
    public static bool InPlaza => Requested && SceneManager.GetActiveScene().name == PlazaScene;

    private static readonly string[] Hosts = { "hgcompany.duckdns.org", "100.77.196.60" };
    private static readonly int[] Ports = { 19132, 7790 };
    private static readonly string[] Keys = { "CU-HG-MP-9.0.0", "CU-HG-MP-10.5.2", "CU-HG-MP-10.5.1", "CU-HG-MP-10.0.0", "CU-HG-MP" };
    private const int Protocol = 9000;
    private const byte ModePlaza = 2;
    private static readonly Vector2 CuAnchor = new Vector2(0f, -3.5f);

    private enum Msg : byte { Hello = 1, Welcome = 2, PlayerState = 3, PlayerStateRelay = 4, PlayerLeft = 5, SceneChange = 6, Chat = 7, Error = 8, Extension = 9 }

    public static HGPlazaLink Instance { get; private set; }
    public static bool Requested { get; private set; }
    public static string Status { get; private set; } = "";
    public static int PlayerCount => Instance == null ? 0 : Instance.puppets.Count;
    private static bool offlineDebug;

    private EventBasedNetListener listener;
    private NetManager manager;
    private NetPeer server;
    private int candidate;
    private bool welcomed;
    private int localId;
    private int authorityId = -1;
    private float lastForeignSeen = -100f;
    private bool joinSeenWhileAuthority;
    private float connectedAt;
    private float nextSend;
    private float retryAt;

    private Vector2 gsAnchor;
    private bool anchorSet;
    private float scale = 1f;

    private readonly Dictionary<int, HGCrossplayPuppet> puppets = new Dictionary<int, HGCrossplayPuppet>();

    public struct PlazaPlayer { public int Id; public string Name; public bool Gunsaw; public bool Local; }
    public struct PlazaChat { public string Sender; public string Text; public bool Local; public bool System; }

    private sealed class RosterEntry { public string Name; public bool Gunsaw; public float LastSeen; }
    private readonly Dictionary<int, RosterEntry> roster = new Dictionary<int, RosterEntry>();
    private static readonly Queue<PlazaChat> chatQueue = new Queue<PlazaChat>();
    private readonly List<KeyValuePair<string, float>> recentLocalChat = new List<KeyValuePair<string, float>>();

    public static bool Connected => Instance != null && Instance.welcomed && InPlaza;

    public static bool TryTakeChat(out PlazaChat chat)
    {
        if (chatQueue.Count > 0) { chat = chatQueue.Dequeue(); return true; }
        chat = default(PlazaChat);
        return false;
    }

    public static List<PlazaPlayer> Players()
    {
        var list = new List<PlazaPlayer>();
        if (Instance == null || !InPlaza) return list;
        list.Add(new PlazaPlayer { Id = Instance.localId, Name = HGPlazaNicknameDialog.PlazaName(), Gunsaw = true, Local = true });
        foreach (var pair in Instance.roster)
            if (pair.Key != Instance.localId)
                list.Add(new PlazaPlayer { Id = pair.Key, Name = pair.Value.Name ?? ("Player " + pair.Key), Gunsaw = pair.Value.Gunsaw });
        list.Sort((a, b) => a.Local != b.Local ? (a.Local ? -1 : 1) : a.Id.CompareTo(b.Id));
        return list;
    }

    public static bool SendChat(string text)
    {
        if (Instance == null || !Connected) return false;
        text = (text ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
        if (text.Length == 0) return false;
        if (text.Length > 200) text = text.Substring(0, 200);
        Instance.SendChatInternal(text);
        return true;
    }

    private void SendChatInternal(string text)
    {
        string me = HGPlazaNicknameDialog.PlazaName();
        EnqueueChat(me, text, true);
        recentLocalChat.Add(new KeyValuePair<string, float>(text, Time.unscaledTime));
        if (authorityId == localId)
        {
            SendExtension("DHOSTBCAST|CHAT|" + localId + "|" + Esc(me) + "|" + Esc(text));
            return;
        }
        SendExtension("CHAT|" + Esc(text));
    }

    private static void EnqueueChat(string sender, string text, bool local, bool system = false)
    {
        chatQueue.Enqueue(new PlazaChat { Sender = sender, Text = text, Local = local, System = system });
        while (chatQueue.Count > 64) chatQueue.Dequeue();
    }

    private void SendExtension(string payload)
    {
        Send(Build(w => { w.Write((byte)Msg.Extension); w.Write(payload ?? ""); }), DeliveryMethod.ReliableOrdered);
    }

    private static string Esc(string v) { return Uri.EscapeDataString(v ?? ""); }
    private static string Unesc(string v)
    {
        try { return Uri.UnescapeDataString(v ?? ""); }
        catch { return v ?? ""; }
    }

    private void SeePlayer(int id, string name, bool? gunsaw)
    {
        if (id == localId || id <= 0) return;
        RosterEntry e;
        if (!roster.TryGetValue(id, out e))
        {
            e = new RosterEntry();
            roster[id] = e;
            if (!string.IsNullOrEmpty(name))
                EnqueueChat("SYSTEM", name + (GunsawLocalizationRuntime.IsKorean ? " 님이 광장에 들어왔어요" : " joined the Plaza"), false, true);
        }
        if (!string.IsNullOrEmpty(name)) e.Name = name;
        if (gunsaw.HasValue) e.Gunsaw = gunsaw.Value;
        else if (!string.IsNullOrEmpty(name) && name.StartsWith(HGPlazaNicknameDialog.Prefix.Trim(), StringComparison.Ordinal)) e.Gunsaw = true;
        e.LastSeen = Time.unscaledTime;
    }

    private void ForgetPlayer(int id)
    {
        RosterEntry e;
        if (!roster.TryGetValue(id, out e)) return;
        roster.Remove(id);
        if (!string.IsNullOrEmpty(e.Name))
            EnqueueChat("SYSTEM", e.Name + (GunsawLocalizationRuntime.IsKorean ? " 님이 광장을 나갔어요" : " left the Plaza"), false, true);
    }

    private void HandleExtension(string payload)
    {
        if (payload.StartsWith("DAUTH|", StringComparison.Ordinal))
        {
            int a;
            if (int.TryParse(payload.Substring(6), out a)) authorityId = a;
            return;
        }
        if (payload.StartsWith("DSJOIN|", StringComparison.Ordinal) || payload.StartsWith("DSROSTER|", StringComparison.Ordinal))
        {
            bool join = payload[2] == 'J';
            int start = join ? 7 : 9;
            int split = payload.IndexOf('|', start);
            int id;
            if (split > start && int.TryParse(payload.Substring(start, split - start), out id))
                SeePlayer(id, Unesc(payload.Substring(split + 1)), null);
            if (join && authorityId == localId) joinSeenWhileAuthority = true;
            return;
        }
        if (payload.StartsWith("DSLEFT|", StringComparison.Ordinal))
        {
            int split = payload.IndexOf('|', 7);
            int id;
            if (split > 7 && int.TryParse(payload.Substring(7, split - 7), out id)) ForgetPlayer(id);
            return;
        }
        if (payload.StartsWith("DSREQ|", StringComparison.Ordinal))
        {
            int split = payload.IndexOf('|', 6);
            int sender;
            if (authorityId != localId || split <= 6 || !int.TryParse(payload.Substring(6, split - 6), out sender)) return;
            string[] q = payload.Substring(split + 1).Split('|');
            if (q.Length >= 2 && q[0] == "CHAT")
            {
                string text = Unesc(q[1]);
                RosterEntry e;
                string name = roster.TryGetValue(sender, out e) && !string.IsNullOrEmpty(e.Name) ? e.Name : "Player " + sender;
                if (sender == localId) name = HGPlazaNicknameDialog.PlazaName();
                if (sender != localId || !IsOwnEcho(text)) EnqueueChat(name, text, sender == localId);
                SendExtension("DHOSTBCAST|CHAT|" + sender + "|" + Esc(name) + "|" + Esc(text));
            }
            return;
        }
        string[] p = payload.Split('|');
        if (p.Length >= 4 && p[0] == "CHAT")
        {
            int id;
            int.TryParse(p[1], out id);
            string text = Unesc(p[3]);
            if (id == localId && IsOwnEcho(text)) return;
            EnqueueChat(Unesc(p[2]), text, id == localId);
            return;
        }
        if (p.Length >= 2 && p[0] == "SYS")
            EnqueueChat("SYSTEM", Unesc(p[1]), false, true);
    }

    private bool IsOwnEcho(string text)
    {
        for (int i = recentLocalChat.Count - 1; i >= 0; i--)
        {
            if (Time.unscaledTime - recentLocalChat[i].Value > 10f) { recentLocalChat.RemoveAt(i); continue; }
            if (recentLocalChat[i].Key == text) { recentLocalChat.RemoveAt(i); return true; }
        }
        return false;
    }
    private readonly List<HGXCPartState> scratch = new List<HGXCPartState>(32);

    private object cachedBody;
    private Transform hashRoot, poseRoot;
    private readonly List<KeyValuePair<uint, SpriteRenderer>> localParts = new List<KeyValuePair<uint, SpriteRenderer>>();
    private int localCharIndex;
    private SpriteRenderer template;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (Instance != null) return;
        var go = new GameObject("HG Plaza Link");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<HGPlazaLink>();
    }

    public static void Enter()
    {
        if (string.IsNullOrEmpty(PlayerPrefs.GetString("charPrefab")))
            PlayerPrefs.SetString("charPrefab", "Enemies/BaseEnemy");
        Requested = true;
        Status = "HG 광장 연결 준비 중…";
        if (SceneLoader.main != null) SceneLoader.main.levelEditString = PlazaLevelJson();
        SceneManager.LoadScene(PlazaScene);
    }

    public static void Leave()
    {
        Requested = false;
        if (Instance != null) Instance.Shutdown("");
    }

    private void Awake()
    {
        Instance = this;
        SceneManager.activeSceneChanged += (a, b) =>
        {
            if (b.name != PlazaScene && Requested) Leave();
            StopPlazaMusic();
            ResetBodyCache();
            ClearPuppets();
            anchorSet = false;
        };
    }

    private void Update()
    {
        if (offlineDebug)
        {
            foreach (var p in puppets.Values) p.Tick();
            return;
        }
        if (!Requested || SceneManager.GetActiveScene().name != PlazaScene)
        {
            if (manager != null) Shutdown("");
            StopPlazaMusic();
            return;
        }
        UpdatePlazaMusic();
        if (manager == null)
        {
            if (Time.unscaledTime >= retryAt) StartConnect();
            return;
        }

        manager.PollEvents();
        if (!welcomed) return;

        CaptureLocalBody();
        if (Time.unscaledTime >= nextSend && hashRoot != null)
        {
            nextSend = Time.unscaledTime + 1f / 15f;
            SendPose();
        }

        List<int> expired = null;
        foreach (var pair in puppets)
        {
            pair.Value.Tick();
            if (pair.Value.IsTimedOut) (expired ?? (expired = new List<int>())).Add(pair.Key);
        }
        if (expired != null) foreach (int id in expired) RemovePuppet(id);
        if (expired != null) expired.Clear();
        foreach (var pair in roster)
            if (Time.unscaledTime - pair.Value.LastSeen > 12f) (expired ?? (expired = new List<int>())).Add(pair.Key);
        if (expired != null) foreach (int id in expired) ForgetPlayer(id);

        if (authorityId == localId && Time.unscaledTime - connectedAt > 1f &&
            (joinSeenWhileAuthority || Time.unscaledTime - lastForeignSeen < 5f))
        {
            Shutdown("광장 재연결 중…");
            retryAt = Time.unscaledTime + 0.2f;
        }
    }

    private static string PlazaLevelJson()
    {
        var parts = new List<LevelPart>();
        LevelPart Tile(string path, float x, float y, float w, float h)
        {
            var part = new LevelPart(new Vector2(x, y), 0f, path) { size = new Vector2(w, h), team = "" };
            parts.Add(part);
            return part;
        }
        const float halfW = 32f, floorY = -4f, ceilY = 14f;
        Tile("Building/WhiteTileBackground", 0f, (floorY + ceilY) * 0.5f, halfW * 2f, ceilY - floorY);
        Tile("Building/WhiteTile", 0f, floorY - 5f, halfW * 2f + 4f, 10f);
        Tile("Building/WhiteTile", 0f, ceilY + 1f, halfW * 2f + 4f, 2f);
        Tile("Building/WhiteTile", -halfW - 1f, (floorY + ceilY) * 0.5f, 2f, ceilY - floorY + 4f);
        Tile("Building/WhiteTile", halfW + 1f, (floorY + ceilY) * 0.5f, 2f, ceilY - floorY + 4f);
        for (float x = -24f; x <= 24f; x += 12f)
            parts.Add(new LevelPart(new Vector2(x, ceilY - 0.5f), 0f, "Building/Lamp") { team = "" });
        parts.Add(new LevelPart(new Vector2(0f, floorY + 1.5f), 0f, "Building/PlayerSpawn") { id = 1, team = "" });
        var level = new Level { lightIntensity = 1f, lightColor = new Color(0.9f, 0.9f, 0.95f, 1f), hasBackground = false, parts = parts.ToArray() };
        return JsonUtility.ToJson(level);
    }

#if UNITY_EDITOR
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void DebugPlazaBoot()
    {
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-hgPlaza") < 0) return;
        if (SceneLoader.main == null)
        {
            var sl = Instantiate(Resources.Load<GameObject>("Base/SceneLoader"));
            SceneLoader.main = sl.GetComponent<SceneLoader>();
        }
        SceneLoader.main.levelEditString = PlazaLevelJson();
        Requested = true;
        offlineDebug = true;
    }
#endif

    private AudioSource plazaMusic;
    private bool gameMusicStopped;

    private void UpdatePlazaMusic()
    {
        if (!gameMusicStopped)
        {
            foreach (var mm in FindObjectsOfType<MusicManager>()) StopMusicObject(mm);
            foreach (var nm in FindObjectsOfType<NewMusicManager>()) StopMusicObject(nm);
            gameMusicStopped = Time.timeSinceLevelLoad > 0.5f;
        }
        if (plazaMusic == null)
        {
            AudioClip clip = Resources.Load<AudioClip>("HGPlaza/Seven");
            if (clip == null) return;
            plazaMusic = gameObject.AddComponent<AudioSource>();
            plazaMusic.clip = clip;
            plazaMusic.loop = true;
            plazaMusic.spatialBlend = 0f;
            plazaMusic.ignoreListenerPause = true;
            plazaMusic.bypassReverbZones = true;
            plazaMusic.volume = 0f;
            plazaMusic.Play();
        }
        float vol = PlayerPrefs.HasKey("musicVol") ? PlayerPrefs.GetFloat("musicVol") : 0.7f;
        if (NewMusicManager.main != null) vol = NewMusicManager.main.desiredVolume;
        plazaMusic.volume = Mathf.MoveTowards(plazaMusic.volume, vol, Time.unscaledDeltaTime * 0.5f);
    }

    private static void StopMusicObject(MonoBehaviour m)
    {
        if (m == null) return;
        m.enabled = false;
        foreach (AudioSource a in m.GetComponentsInChildren<AudioSource>(true)) a.Stop();
    }

    private void StopPlazaMusic()
    {
        gameMusicStopped = false;
        if (plazaMusic == null) return;
        Destroy(plazaMusic);
        plazaMusic = null;
    }

    private void StartConnect()
    {
        try
        {
            listener = new EventBasedNetListener();
            listener.PeerConnectedEvent += peer => { server = peer; SendHello(); Status = "HG 광장 인증 중…"; };
            listener.PeerDisconnectedEvent += (peer, info) =>
            {
                bool wasWelcomed = welcomed;
                CloseTransport();
                if (!Requested) return;
                if (!wasWelcomed) candidate++;
                if (candidate >= Hosts.Length * Ports.Length * Keys.Length)
                {
                    candidate = 0;
                    Status = "HG 광장 서버에 연결할 수 없습니다 (" + info.Reason + ")";
                    retryAt = Time.unscaledTime + 10f;
                }
                else retryAt = Time.unscaledTime + (wasWelcomed ? 2f : 0.1f);
            };
            listener.NetworkReceiveEvent += (peer, reader, channel, method) =>
            {
                byte[] bytes = reader.GetRemainingBytes();
                reader.Recycle();
                try { Handle(bytes); }
                catch (Exception ex) { Debug.LogWarning("[HG Plaza] packet: " + ex.Message); }
            };
            manager = new NetManager(listener)
            {
                AutoRecycle = false,
                IPv6Enabled = false,
                DisconnectTimeout = 4500,
                UpdateTime = 15,
                ChannelsCount = 2,
                UnconnectedMessagesEnabled = false,
                NatPunchEnabled = false,
                BroadcastReceiveEnabled = false
            };
            if (!manager.Start()) throw new InvalidOperationException("socket start failed");

            int keyIndex = candidate % Keys.Length;
            int portIndex = (candidate / Keys.Length) % Ports.Length;
            int hostIndex = (candidate / (Keys.Length * Ports.Length)) % Hosts.Length;
            Status = "HG 광장 서버에 연결 중… (" + (candidate + 1) + ")";
            server = manager.Connect(Hosts[hostIndex], Ports[portIndex], Keys[keyIndex]);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[HG Plaza] connect: " + ex.Message);
            CloseTransport();
            candidate++;
            retryAt = Time.unscaledTime + 1f;
        }
    }

    private void Shutdown(string status)
    {
        if (server != null) { try { server.Disconnect(); } catch { } }
        CloseTransport();
        ClearPuppets();
        Status = status;
    }

    private void CloseTransport()
    {
        try { if (manager != null) manager.Stop(); } catch { }
        manager = null;
        server = null;
        welcomed = false;
        authorityId = -1;
        roster.Clear();
        joinSeenWhileAuthority = false;
    }

    private void Send(byte[] data, DeliveryMethod method)
    {
        if (server != null) server.Send(data, method);
    }

    private static byte[] Build(Action<BinaryWriter> write)
    {
        using (var ms = new MemoryStream(512))
        using (var w = new BinaryWriter(ms))
        {
            write(w);
            w.Flush();
            return ms.ToArray();
        }
    }

    private static string Clip(string s, int max) { s = s ?? ""; return s.Length > max ? s.Substring(0, max) : s; }

    private void SendHello()
    {
        string name = HGPlazaNicknameDialog.PlazaName();
        Send(Build(w =>
        {
            w.Write((byte)Msg.Hello);
            w.Write(Protocol);
            w.Write(Clip(name.Trim(), 24));
            w.Write(ModePlaza);
            w.Write(Clip("Gunsaw" + Application.platform, 32));
        }), DeliveryMethod.ReliableOrdered);
    }

    private void Handle(byte[] bytes)
    {
        using (var r = new BinaryReader(new MemoryStream(bytes, false)))
        {
            var type = (Msg)r.ReadByte();
            switch (type)
            {
                case Msg.Welcome:
                {
                    int protocol = r.ReadInt32();
                    localId = r.ReadInt32();
                    r.ReadInt32();
                    byte mode = r.ReadByte();
                    if (protocol != Protocol || mode != ModePlaza)
                    {
                        Status = "광장 프로토콜이 다릅니다";
                        Requested = false;
                        return;
                    }
                    welcomed = true;
                    candidate = 0;
                    connectedAt = Time.unscaledTime;
                    Status = "HG 광장 연결됨";
                    break;
                }
                case Msg.PlayerStateRelay:
                {
                    int id = r.ReadInt32();
                    string name = r.ReadString();
                    if (id == localId) return;
                    long start = r.BaseStream.Position;
                    bool gunsaw = false;
                    try
                    {
                        r.BaseStream.Position = start + 20;
                        if (r.ReadByte() > 0) gunsaw = r.ReadUInt32() == HGCrossplay.GunsawMarker;
                    }
                    catch (EndOfStreamException) { }
                    r.BaseStream.Position = start;
                    SeePlayer(id, name, gunsaw);
                    ApplyRemote(id, name, r);
                    break;
                }
                case Msg.PlayerLeft:
                {
                    int left = r.ReadInt32();
                    RemovePuppet(left);
                    ForgetPlayer(left);
                    break;
                }
                case Msg.Extension:
                {
                    HandleExtension(r.ReadString());
                    break;
                }
                case Msg.Error:
                    Status = "HG 광장: " + r.ReadString();
                    break;
            }
        }
    }

    private void ApplyRemote(int id, string name, BinaryReader r)
    {
        Vector2 rootPos = new Vector2(r.ReadSingle(), r.ReadSingle());
        float rootRot = r.ReadSingle();
        Vector2 rootScale = new Vector2(r.ReadSingle(), r.ReadSingle());
        int count = Mathf.Min(r.ReadByte(), 32);
        scratch.Clear();
        uint firstHash = 0;
        short markerChar = 0;
        for (int i = 0; i < count; i++)
        {
            uint hash = r.ReadUInt32();
            short ox = r.ReadInt16(), oy = r.ReadInt16(), rot = r.ReadInt16(), sx = r.ReadInt16(), sy = r.ReadInt16();
            byte flags = r.ReadByte();
            short sorting = r.ReadInt16();
            if (i == 0) { firstHash = hash; markerChar = ox; }
            if (i == 0 && hash == HGCrossplay.GunsawMarker) continue;
            scratch.Add(new HGXCPartState
            {
                Hash = hash,
                OffsetX = ox / 100f, OffsetY = oy / 100f, Rotation = rot / 100f,
                ScaleX = sx / 1000f, ScaleY = sy / 1000f,
                Flags = flags, SortingOrder = sorting
            });
        }

        bool gunsaw = firstHash == HGCrossplay.GunsawMarker;
        if (!gunsaw) lastForeignSeen = Time.unscaledTime;
        HGXCManifest manifest = HGCrossplay.Manifest(gunsaw ? HGCrossplay.GameGunsaw : HGCrossplay.GameCU);
        HGXCCharacter character = manifest != null ? manifest.Get(gunsaw ? markerChar : 0) : null;
        if (character == null || !anchorSet) return;

        HGCrossplayPuppet puppet;
        if (!puppets.TryGetValue(id, out puppet) || puppet.Character != character)
        {
            if (puppet != null) puppet.Destroy();
            puppet = new HGCrossplayPuppet(name, character, template, 0);
            puppets[id] = puppet;
        }
        puppet.PlayerName = name;

        Vector2 local = gsAnchor + (rootPos - CuAnchor) / scale;
        Vector2 localRootScale = rootScale / scale;
        puppet.Apply(local, rootRot, localRootScale, scratch, rootScale, 0);
    }

    private void RemovePuppet(int id)
    {
        HGCrossplayPuppet p;
        if (puppets.TryGetValue(id, out p)) { p.Destroy(); puppets.Remove(id); }
    }

    private void ClearPuppets()
    {
        foreach (var p in puppets.Values) p.Destroy();
        puppets.Clear();
    }

    public static bool IsSharedPart(string path)
    {
        return path != null && path.StartsWith("Limbs#", StringComparison.Ordinal);
    }

    private void ResetBodyCache()
    {
        cachedBody = null;
        hashRoot = poseRoot = null;
        localParts.Clear();
    }

    private void CaptureLocalBody()
    {
        PlayerScript player = PlayerScript.player;
        BodyScript body = player != null ? player.bodyScript : null;
        if (body == null || !body.gameObject.activeInHierarchy) { ResetBodyCache(); return; }
        if (ReferenceEquals(cachedBody, body) && hashRoot != null) return;

        cachedBody = body;
        hashRoot = body.transform;
        poseRoot = body.mainTorso != null ? body.mainTorso.transform : hashRoot;
        string key = System.IO.Path.GetFileName(PlayerPrefs.GetString("charPrefab", "Enemies/BaseEnemy"));

        HGXCManifest gs = HGCrossplay.Manifest(HGCrossplay.GameGunsaw);
        HGXCManifest cu = HGCrossplay.Manifest(HGCrossplay.GameCU);
        localCharIndex = gs != null ? Mathf.Max(0, gs.IndexOf(key)) : 0;
        HGXCCharacter mine = gs != null ? gs.Get(gs.IndexOf("BaseEnemy")) : null;
        HGXCCharacter cuChar = cu != null ? cu.Get(0) : null;
        scale = mine != null && cuChar != null && mine.height > 0.01f ? cuChar.height / mine.height : 1f;

        localParts.Clear();
        template = null;
        SpriteRenderer[] renderers = hashRoot.GetComponentsInChildren<SpriteRenderer>(true);
        Array.Sort(renderers, (a, b) => string.CompareOrdinal(HGCrossplay.PartPath(hashRoot, a.transform), HGCrossplay.PartPath(hashRoot, b.transform)));
        var used = new HashSet<uint>();
        foreach (SpriteRenderer sr in renderers)
        {
            if (sr == null || sr.sprite == null) continue;
            string path = HGCrossplay.PartPath(hashRoot, sr.transform);
            if (!IsSharedPart(path)) continue;
            uint hash = HGCrossplay.StableHash(key + ":" + path);
            if (!used.Add(hash)) continue;
            localParts.Add(new KeyValuePair<uint, SpriteRenderer>(hash, sr));
            if (template == null && sr.enabled) template = sr;
        }

        if (!anchorSet)
        {
            gsAnchor = poseRoot.position;
            anchorSet = true;
        }
    }

    private void SendPose()
    {
        Vector2 p = poseRoot.position;
        Vector2 cuPos = CuAnchor + (p - gsAnchor) * scale;
        Send(Build(w =>
        {
            w.Write((byte)Msg.PlayerState);
            w.Write(cuPos.x); w.Write(cuPos.y);
            w.Write(0f);
            w.Write(scale); w.Write(scale);
            int n = 0;
            foreach (var kv in localParts) if (kv.Value != null && kv.Value.enabled && kv.Value.gameObject.activeInHierarchy) n++;
            n = Mathf.Min(n, 31);
            w.Write((byte)(n + 1));
            w.Write(HGCrossplay.GunsawMarker);
            w.Write((short)localCharIndex); w.Write((short)HGCrossplay.ProtocolVersion);
            w.Write((short)0); w.Write((short)0); w.Write((short)0); w.Write((byte)0); w.Write((short)0);
            int written = 0;
            foreach (var kv in localParts)
            {
                if (written >= n) break;
                SpriteRenderer sr = kv.Value;
                if (sr == null || !sr.enabled || !sr.gameObject.activeInHierarchy) continue;
                Transform t = sr.transform;
                Vector2 off = (Vector2)t.position - p;
                Vector3 ls = t.lossyScale * scale;
                w.Write(kv.Key);
                w.Write(Q(off.x, 100f)); w.Write(Q(off.y, 100f));
                w.Write(Q(Mathf.DeltaAngle(0f, t.eulerAngles.z), 100f));
                w.Write(Q(ls.x, 1000f)); w.Write(Q(ls.y, 1000f));
                w.Write((byte)((sr.flipX ? 1 : 0) | (sr.flipY ? 2 : 0) | 4));
                w.Write((short)Mathf.Clamp(sr.sortingOrder, short.MinValue, short.MaxValue));
                written++;
            }
        }), DeliveryMethod.Unreliable);
    }

    private static short Q(float v, float m)
    {
        return (short)Mathf.Clamp(Mathf.RoundToInt(v * m), short.MinValue, short.MaxValue);
    }

    public static void DebugSpawnRestPuppets()
    {
        if (Instance == null) return;
        Instance.CaptureLocalBody();
        if (Instance.poseRoot == null) { Debug.LogWarning("[HG Plaza] debug puppets: no local player"); return; }
        Vector2 basePos = Instance.poseRoot.position;
        var empty = new List<HGXCPartState>();
        int id = 100000;
        HGXCManifest cu = HGCrossplay.Manifest(HGCrossplay.GameCU);
        HGXCManifest gs = HGCrossplay.Manifest(HGCrossplay.GameGunsaw);
        float x = -2.0f;
        if (cu != null)
        {
            var p = new HGCrossplayPuppet("CU Player", cu.Get(0), Instance.template, 0);
            p.Apply(basePos + new Vector2(x, 0f), 0f, Vector2.one / Instance.scale, empty, Vector2.one, 0);
            Instance.puppets[id++] = p;
            x -= 1.8f;
        }
        if (gs != null)
            for (int i = 0; i < gs.characters.Length; i++, x -= 1.25f)
            {
                var p = new HGCrossplayPuppet(gs.characters[i].key, gs.characters[i], Instance.template, 0);
                p.Apply(basePos + new Vector2(x, 0f), 0f, Vector2.one, empty, Vector2.one, 0);
                Instance.puppets[id++] = p;
            }
        Requested = true;
        offlineDebug = true;
    }

    private void OnGUI()
    {
        if (!Requested || SceneManager.GetActiveScene().name != PlazaScene) return;
        var style = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = Mathf.RoundToInt(Mathf.Clamp(Screen.height / 42f, 14f, 28f)),
            fontStyle = FontStyle.Bold
        };
        style.normal.textColor = Color.white;
        Camera cam = Camera.main;
        if (cam != null)
        {
            foreach (var p in puppets.Values)
            {
                if (p.Root == null) continue;
                Bounds b = p.Bounds();
                Vector3 s = cam.WorldToScreenPoint(new Vector3(b.center.x, b.max.y + 0.3f, 0f));
                if (s.z < 0f) continue;
                string tag = p.Character != null && HGCrossplay.Manifest(HGCrossplay.GameCU) != null &&
                             p.Character == HGCrossplay.Manifest(HGCrossplay.GameCU).Get(0) ? "[C:U] " : "";
                GUI.Label(new Rect(s.x - 130f, Screen.height - s.y - 16f, 260f, 32f), tag + p.PlayerName, style);
            }
        }
        if (welcomed) return;
        var top = new GUIStyle(style) { alignment = TextAnchor.UpperCenter, fontSize = Mathf.RoundToInt(style.fontSize * 0.8f) };
        GUI.Label(new Rect(0f, Screen.height * 0.12f, Screen.width, 40f), Status, top);
    }
}
