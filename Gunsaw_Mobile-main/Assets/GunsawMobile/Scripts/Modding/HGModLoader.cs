using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class HGModLoader : MonoBehaviour
{
    [Serializable]
    public sealed class Manifest
    {
        public string id, name, version, author, description;
    }

    public sealed class Mod
    {
        public string id, name, version, author, description, path;
        public bool enabled;
        public readonly Dictionary<string, List<string>> languageFiles = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, string> sprites = new Dictionary<string, string>(StringComparer.Ordinal);
        public int dllCount;
        public string Summary
        {
            get
            {
                var parts = new List<string>();
                foreach (var pair in languageFiles) parts.Add((GunsawLocalizationRuntime.IsKorean ? "언어 " : "Language ") + pair.Key);
                if (sprites.Count > 0) parts.Add((GunsawLocalizationRuntime.IsKorean ? "스프라이트 " : "Sprites ") + sprites.Count);
                if (dllCount > 0) parts.Add(GunsawLocalizationRuntime.IsKorean ? "PC 전용 DLL " + dllCount + "개 (실행 안 됨)" : dllCount + " PC-only DLL (not run)");
                if (parts.Count == 0) parts.Add(GunsawLocalizationRuntime.IsKorean ? "지원되는 내용 없음" : "No supported content");
                return string.Join(" · ", parts.ToArray());
            }
        }
    }

    private const long MaxZipBytes = 256L * 1024 * 1024;
    private const int MaxEntries = 8000;

    public static string Root { get { return Path.Combine(Application.persistentDataPath, "HGMods"); } }
    public static readonly List<Mod> Mods = new List<Mod>();
    public static int Revision { get; private set; }

    private static HGModLoader instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        if (instance != null) return;
        var go = new GameObject("HG Mod Loader");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<HGModLoader>();
        Refresh();
    }

    public static void Refresh()
    {
        Mods.Clear();
        try
        {
            Directory.CreateDirectory(Root);
            string[] dirs = Directory.GetDirectories(Root);
            Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
            foreach (string dir in dirs)
            {
                Mod mod = Read(dir);
                if (mod != null) Mods.Add(mod);
            }
        }
        catch (Exception ex) { Debug.LogWarning("[HG Mods] scan failed: " + ex.Message); }
        Revision++;
        spriteCache.Clear();
        GunsawLocalizationRuntime.ReloadCatalog();
    }

    private static Mod Read(string dir)
    {
        try
        {
            var mod = new Mod { id = Path.GetFileName(dir), path = dir };
            string json = Path.Combine(dir, "mod.json");
            if (File.Exists(json))
            {
                Manifest m = JsonUtility.FromJson<Manifest>(File.ReadAllText(json));
                if (m != null)
                {
                    mod.name = m.name; mod.version = m.version; mod.author = m.author; mod.description = m.description;
                }
            }
            if (string.IsNullOrEmpty(mod.name)) mod.name = mod.id;
            mod.enabled = PlayerPrefs.GetInt("HGMod.Enabled." + mod.id, 1) != 0;

            foreach (string file in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
            {
                string rel = file.Substring(dir.Length).Replace('\\', '/').TrimStart('/');
                string lower = rel.ToLowerInvariant();
                if (lower.EndsWith(".dll") || lower.EndsWith(".exe")) { mod.dllCount++; continue; }
                if (lower.EndsWith(".txt"))
                {
                    string[] seg = rel.Split('/');
                    for (int i = 0; i < seg.Length - 3; i++)
                    {
                        if (!seg[i].Equals("Translation", StringComparison.OrdinalIgnoreCase) ||
                            !seg[i + 2].Equals("Text", StringComparison.OrdinalIgnoreCase)) continue;
                        if (Path.GetFileName(file).StartsWith("_", StringComparison.Ordinal)) break;
                        string lang = NormalizeLanguage(seg[i + 1]);
                        List<string> list;
                        if (!mod.languageFiles.TryGetValue(lang, out list)) mod.languageFiles[lang] = list = new List<string>();
                        list.Add(file);
                        break;
                    }
                    continue;
                }
                if (lower.EndsWith(".png") && (lower.StartsWith("sprites/") || lower.Contains("/sprites/")))
                    mod.sprites[Path.GetFileNameWithoutExtension(file)] = file;
            }
            foreach (var list in mod.languageFiles.Values) list.Sort(StringComparer.OrdinalIgnoreCase);
            return mod;
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[HG Mods] " + dir + ": " + ex.Message);
            return null;
        }
    }

    public static string NormalizeLanguage(string code)
    {
        code = (code ?? "").Trim();
        string lower = code.ToLowerInvariant();
        if (lower == "kr" || lower == "ko-kr" || lower == "korean") return "ko";
        if (lower == "ru-ru" || lower == "russian") return "ru";
        if (lower == "en-us" || lower == "english") return "en";
        return lower;
    }

    public static List<string> LanguageFiles(string language)
    {
        var result = new List<string>();
        foreach (Mod mod in Mods)
        {
            List<string> files;
            if (mod.enabled && mod.languageFiles.TryGetValue(language, out files)) result.AddRange(files);
        }
        return result;
    }

    private static List<string> extraCache;
    private static int extraRevision = -1;

    public static List<string> ExtraLanguages()
    {
        if (extraCache != null && extraRevision == Revision) return extraCache;
        extraRevision = Revision;
        var result = extraCache = new List<string>();
        foreach (Mod mod in Mods)
            if (mod.enabled)
                foreach (string lang in mod.languageFiles.Keys)
                    if (lang != "en" && lang != "ko" && lang != "ru" && !result.Contains(lang)) result.Add(lang);
        result.Sort(StringComparer.Ordinal);
        return result;
    }

    public static void SetEnabled(Mod mod, bool value)
    {
        if (mod == null) return;
        mod.enabled = value;
        PlayerPrefs.SetInt("HGMod.Enabled." + mod.id, value ? 1 : 0);
        PlayerPrefs.Save();
        Revision++;
        spriteCache.Clear();
        restoreSprites = !value;
        GunsawLocalizationRuntime.ReloadCatalog();
    }

    public static void Remove(Mod mod)
    {
        if (mod == null) return;
        try { if (Directory.Exists(mod.path)) Directory.Delete(mod.path, true); }
        catch (Exception ex) { Debug.LogWarning("[HG Mods] remove: " + ex.Message); }
        restoreSprites = true;
        Refresh();
    }

    public static bool InstallZip(string zipPath, out string message)
    {
        string dest = null;
        try
        {
            if (!File.Exists(zipPath)) { message = "ZIP not found"; return false; }
            if (new FileInfo(zipPath).Length > MaxZipBytes) { message = "ZIP > 256 MB"; return false; }
            string stem = Safe(Path.GetFileNameWithoutExtension(zipPath));
            dest = Path.Combine(Root, stem);
            int n = 2;
            while (Directory.Exists(dest)) dest = Path.Combine(Root, stem + "_" + n++);
            Directory.CreateDirectory(dest);
            string full = Path.GetFullPath(dest) + Path.DirectorySeparatorChar;
            long total = 0;
            using (FileStream fs = new FileStream(zipPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (ZipArchive zip = new ZipArchive(fs, ZipArchiveMode.Read, false))
            {
                if (zip.Entries.Count > MaxEntries) throw new InvalidDataException("too many files");
                foreach (ZipArchiveEntry e in zip.Entries)
                {
                    if (string.IsNullOrEmpty(e.Name)) continue;
                    total += Math.Max(0, e.Length);
                    if (total > MaxZipBytes) throw new InvalidDataException("unpacked size > 256 MB");
                    string target = Path.GetFullPath(Path.Combine(dest, e.FullName.Replace('\\', '/')));
                    if (!target.StartsWith(full, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("unsafe path " + e.FullName);
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    using (Stream input = e.Open())
                    using (FileStream output = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None))
                        input.CopyTo(output);
                }
            }
            Refresh();
            Mod mod = Mods.Find(m => m.path == dest);
            message = (GunsawLocalizationRuntime.IsKorean ? "설치함: " : "Installed: ") + (mod != null ? mod.name + " (" + mod.Summary + ")" : stem);
            return true;
        }
        catch (Exception ex)
        {
            try { if (dest != null && Directory.Exists(dest)) Directory.Delete(dest, true); } catch { }
            message = (GunsawLocalizationRuntime.IsKorean ? "설치 실패: " : "Install failed: ") + ex.Message;
            return false;
        }
    }

    private static string Safe(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "mod";
        foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return s.Trim();
    }

    private static readonly Dictionary<int, Sprite> spriteCache = new Dictionary<int, Sprite>();
    private static readonly Dictionary<int, Sprite> originals = new Dictionary<int, Sprite>();
    private static readonly HashSet<int> replacementIds = new HashSet<int>();
    private static bool restoreSprites;
    private float nextSpriteScan;

    private void OnEnable() { SceneManager.sceneLoaded += OnSceneLoaded; }
    private void OnDisable() { SceneManager.sceneLoaded -= OnSceneLoaded; }
    private void OnSceneLoaded(Scene s, LoadSceneMode m) { nextSpriteScan = 0f; originals.Clear(); }

    private void LateUpdate()
    {
        if (Time.unscaledTime < nextSpriteScan) return;
        nextSpriteScan = Time.unscaledTime + 0.5f;
        bool any = false;
        foreach (Mod mod in Mods) if (mod.enabled && mod.sprites.Count > 0) { any = true; break; }
        if (!any && !restoreSprites) return;
        try
        {
            foreach (SpriteRenderer r in FindObjectsOfType<SpriteRenderer>()) r.sprite = Swap(r.GetInstanceID(), r.sprite);
            foreach (Image img in FindObjectsOfType<Image>()) img.sprite = Swap(img.GetInstanceID(), img.sprite);
        }
        catch (Exception ex) { Debug.LogWarning("[HG Mods] sprites: " + ex.Message); }
        restoreSprites = false;
    }

    private static Sprite Swap(int ownerId, Sprite current)
    {
        if (current == null) return current;
        int id = current.GetInstanceID();
        if (replacementIds.Contains(id))
        {
            Sprite original;
            if (restoreSprites && originals.TryGetValue(ownerId, out original) && Replacement(original) != current) return original;
            return current;
        }
        Sprite repl = Replacement(current);
        if (repl == null) return current;
        originals[ownerId] = current;
        return repl;
    }

    private static Sprite Replacement(Sprite original)
    {
        if (original == null) return null;
        int id = original.GetInstanceID();
        Sprite cached;
        if (spriteCache.TryGetValue(id, out cached)) return cached;
        string file = null;
        for (int i = Mods.Count - 1; i >= 0 && file == null; i--)
            if (Mods[i].enabled) Mods[i].sprites.TryGetValue(original.name, out file);
        Sprite result = null;
        if (file != null)
        {
            try
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = original.texture != null ? original.texture.filterMode : FilterMode.Point };
                if (tex.LoadImage(File.ReadAllBytes(file)))
                {
                    tex.wrapMode = TextureWrapMode.Clamp;
                    Rect src = original.rect;
                    Vector2 pivot = new Vector2(original.pivot.x / Mathf.Max(1f, src.width), original.pivot.y / Mathf.Max(1f, src.height));
                    float ppu = original.pixelsPerUnit * (tex.width / Mathf.Max(1f, src.width));
                    result = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, ppu, 0, SpriteMeshType.FullRect);
                    result.name = original.name;
                    replacementIds.Add(result.GetInstanceID());
                }
            }
            catch (Exception ex) { Debug.LogWarning("[HG Mods] sprite " + original.name + ": " + ex.Message); }
        }
        spriteCache[id] = result;
        return result;
    }
}
