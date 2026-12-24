using System;
using System.Collections.Generic;
using UnityEngine;

public static class HGCrossplay
{
    public const int ProtocolVersion = 1;
    public const string GameCU = "CU";
    public const string GameGunsaw = "Gunsaw";

    public static readonly uint GunsawMarker = StableHash("HGXC|GUNSAW|1");

    public static uint StableHash(string text)
    {
        unchecked
        {
            uint hash = 2166136261;
            for (int i = 0; i < text.Length; i++)
            {
                hash ^= text[i];
                hash *= 16777619;
            }
            return hash;
        }
    }

    public static string PartPath(Transform root, Transform node)
    {
        if (node == root) return ".";
        var names = new List<string>();
        for (Transform c = node; c != null && c != root; c = c.parent)
            names.Add(c.name + "#" + c.GetSiblingIndex());
        names.Reverse();
        return string.Join("/", names.ToArray());
    }

    private static readonly Dictionary<string, HGXCManifest> Manifests = new Dictionary<string, HGXCManifest>();

    public static HGXCManifest Manifest(string game)
    {
        HGXCManifest m;
        if (Manifests.TryGetValue(game, out m)) return m;
        m = null;
        try
        {
            TextAsset text = Resources.Load<TextAsset>("HGCrossplay/" + game + "/manifest");
            if (text != null)
            {
                m = JsonUtility.FromJson<HGXCManifest>(text.text);
                if (m != null) m.Prepare(game);
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[HG Crossplay] manifest " + game + ": " + ex.Message);
        }
        Manifests[game] = m;
        return m;
    }
}

[Serializable]
public sealed class HGXCManifest
{
    public int version;
    public string game;
    public HGXCCharacter[] characters = new HGXCCharacter[0];

    public void Prepare(string folder)
    {
        if (characters == null) characters = new HGXCCharacter[0];
        foreach (HGXCCharacter c in characters) c.Prepare(folder);
    }

    public HGXCCharacter Get(int index)
    {
        return index >= 0 && index < characters.Length ? characters[index] : (characters.Length > 0 ? characters[0] : null);
    }

    public int IndexOf(string key)
    {
        for (int i = 0; i < characters.Length; i++)
            if (string.Equals(characters[i].key, key, StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }
}

[Serializable]
public sealed class HGXCCharacter
{
    public string key;
    public float height = 1.8f;
    public HGXCPart[] parts = new HGXCPart[0];

    [NonSerialized] private string folder;
    [NonSerialized] private Dictionary<uint, HGXCPart> byHash;

    public void Prepare(string folderName)
    {
        folder = folderName;
        byHash = new Dictionary<uint, HGXCPart>();
        if (parts == null) parts = new HGXCPart[0];
        foreach (HGXCPart p in parts) byHash[unchecked((uint)p.hash)] = p;
    }

    public bool TryGetPart(uint hash, out HGXCPart part)
    {
        part = null;
        return byHash != null && byHash.TryGetValue(hash, out part);
    }

    public Sprite SpriteFor(HGXCPart part)
    {
        if (part == null) return null;
        if (part.cachedSprite != null) return part.cachedSprite;
        Texture2D tex = Resources.Load<Texture2D>("HGCrossplay/" + folder + "/" + System.IO.Path.GetFileNameWithoutExtension(part.sprite));
        if (tex == null) return null;
        tex.filterMode = FilterMode.Point;
        part.cachedSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height),
            new Vector2(part.pivotX, part.pivotY), part.ppu > 0f ? part.ppu : 100f, 0, SpriteMeshType.FullRect);
        part.cachedSprite.name = "hgxc_" + part.sprite;
        return part.cachedSprite;
    }
}

[Serializable]
public sealed class HGXCPart
{
    public long hash;
    public string path;
    public string sprite;
    public float pivotX = 0.5f;
    public float pivotY = 0.5f;
    public float ppu = 100f;
    public int sorting;
    public float r = 1f, g = 1f, b = 1f, a = 1f;
    public float restX, restY, restRot, restScaleX = 1f, restScaleY = 1f;
    public bool restEnabled = true;

    [NonSerialized] public Sprite cachedSprite;
}

public sealed class HGCrossplayPuppet
{
    private readonly GameObject root;
    private readonly Dictionary<uint, Transform> parts = new Dictionary<uint, Transform>();
    private readonly Dictionary<uint, SpriteRenderer> renderers = new Dictionary<uint, SpriteRenderer>();
    private Vector2 targetPosition;
    private float targetRotation;
    private Vector2 targetScale = Vector2.one;
    private float lastPacketTime;

    public HGXCCharacter Character { get; private set; }
    public string PlayerName;
    public Transform Root { get { return root != null ? root.transform : null; } }
    public bool IsTimedOut { get { return Time.unscaledTime - lastPacketTime > 12f; } }

    public HGCrossplayPuppet(string name, HGXCCharacter character, SpriteRenderer template, int sortingOffset)
    {
        Character = character;
        PlayerName = name;
        root = new GameObject("HGXCPuppet_" + (character != null ? character.key : "none"));
        if (template != null) root.layer = template.gameObject.layer;
        if (character == null) return;
        foreach (HGXCPart p in character.parts)
        {
            uint hash = unchecked((uint)p.hash);
            if (parts.ContainsKey(hash)) continue;
            var go = new GameObject("p_" + hash.ToString("X8"));
            go.layer = root.layer;
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = new Vector3(p.restX, p.restY, 0f);
            go.transform.localRotation = Quaternion.Euler(0f, 0f, p.restRot);
            go.transform.localScale = new Vector3(p.restScaleX, p.restScaleY, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = character.SpriteFor(p);
            sr.color = new Color(p.r, p.g, p.b, p.a);
            sr.sortingOrder = p.sorting + sortingOffset;
            sr.enabled = sr.sprite != null;
            if (template != null)
            {
                sr.sharedMaterial = template.sharedMaterial;
                sr.sortingLayerID = template.sortingLayerID;
            }
            parts[hash] = go.transform;
            renderers[hash] = sr;
        }
    }

    public void Apply(Vector2 rootPosition, float rootRotation, Vector2 rootScale, IList<HGXCPartState> states, Vector2 partScaleDivisor, int sortingOffset)
    {
        if (root == null) return;
        bool first = lastPacketTime <= 0f;
        targetPosition = rootPosition;
        targetRotation = rootRotation;
        targetScale = rootScale;
        lastPacketTime = Time.unscaledTime;
        if (first)
        {
            root.transform.position = targetPosition;
            root.transform.rotation = Quaternion.Euler(0f, 0f, targetRotation);
            root.transform.localScale = new Vector3(targetScale.x, targetScale.y, 1f);
        }
        float divX = Mathf.Abs(partScaleDivisor.x) < 0.0001f ? 1f : partScaleDivisor.x;
        float divY = Mathf.Abs(partScaleDivisor.y) < 0.0001f ? 1f : partScaleDivisor.y;
        if (states.Count > 0)
            foreach (SpriteRenderer r in renderers.Values)
                if (r != null) r.enabled = false;
        for (int i = 0; i < states.Count; i++)
        {
            HGXCPartState s = states[i];
            Transform t;
            if (!parts.TryGetValue(s.Hash, out t)) continue;
            t.localPosition = new Vector3(s.OffsetX, s.OffsetY, 0f);
            t.localRotation = Quaternion.Euler(0f, 0f, s.Rotation);
            t.localScale = new Vector3(s.ScaleX / divX, s.ScaleY / divY, 1f);
            SpriteRenderer r;
            if (renderers.TryGetValue(s.Hash, out r) && r != null)
            {
                r.flipX = (s.Flags & 1) != 0;
                r.flipY = (s.Flags & 2) != 0;
                r.enabled = (s.Flags & 4) != 0 && r.sprite != null;
                r.sortingOrder = s.SortingOrder + sortingOffset;
            }
        }
    }

    public void Tick()
    {
        if (root == null) return;
        float t = 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime);
        root.transform.position = Vector3.Lerp(root.transform.position, (Vector3)targetPosition, t);
        root.transform.rotation = Quaternion.Lerp(root.transform.rotation, Quaternion.Euler(0f, 0f, targetRotation), t);
        root.transform.localScale = Vector3.Lerp(root.transform.localScale, new Vector3(targetScale.x, targetScale.y, 1f), t);
    }

    public Bounds Bounds()
    {
        bool has = false;
        var b = new Bounds(root != null ? root.transform.position : Vector3.zero, Vector3.one);
        foreach (SpriteRenderer r in renderers.Values)
        {
            if (r == null || !r.enabled) continue;
            if (!has) { b = r.bounds; has = true; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }

    public void Destroy()
    {
        if (root != null) UnityEngine.Object.Destroy(root);
    }
}

public struct HGXCPartState
{
    public uint Hash;
    public float OffsetX, OffsetY, Rotation, ScaleX, ScaleY;
    public byte Flags;
    public short SortingOrder;
}
