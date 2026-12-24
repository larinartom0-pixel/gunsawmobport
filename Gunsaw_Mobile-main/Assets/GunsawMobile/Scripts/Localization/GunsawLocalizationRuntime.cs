using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[Serializable]
public sealed class GunsawTranslationEntry
{
    public string category;
    public string english;
    public string korean;
    public string note;
}

[Serializable]
public sealed class GunsawTranslationCatalog
{
    public string game;
    public string language;
    public string version;
    public int entry_count;
    public GunsawTranslationEntry[] translations;
}

public sealed class GunsawLocalizationRuntime : MonoBehaviour
{
    public const string LanguagePref = "HG_Gunsaw_Language";

    private static GunsawLocalizationRuntime instance;
    private readonly Dictionary<string, string> enToKo = new Dictionary<string, string>(StringComparer.Ordinal);
    private readonly Dictionary<string, string> koToEn = new Dictionary<string, string>(StringComparer.Ordinal);
    private readonly List<KeyValuePair<string, string>> prefixes = new List<KeyValuePair<string, string>>();
    private readonly List<KeyValuePair<Regex, string>> regexRules = new List<KeyValuePair<Regex, string>>();
    private string loadedLanguage;
    private static readonly Regex TagRegex = new Regex("<[^<>]+>", RegexOptions.CultureInvariant);

    private readonly Dictionary<int, string> tmpEnglish = new Dictionary<int, string>();
    private readonly Dictionary<int, string> tmpApplied = new Dictionary<int, string>();
    private readonly Dictionary<int, string> uiEnglish = new Dictionary<int, string>();
    private readonly Dictionary<int, string> uiApplied = new Dictionary<int, string>();

    private Font koreanSystemFont;
    private TMP_FontAsset koreanTmpFallback;
    private float nextRefresh;

    public static bool IsKorean
    {
        get { return PlayerPrefs.GetString(LanguagePref, "en") == "ko"; }
    }

    public static string Language
    {
        get
        {
            string code = PlayerPrefs.GetString(LanguagePref, "en");
            if (code == "ko" || code == "ru") return code;
            return code != "en" && HGModLoader.ExtraLanguages().Contains(code) ? code : "en";
        }
    }

    public static bool IsRussian { get { return Language == "ru"; } }
    public static bool IsTranslated { get { return Language != "en"; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null)
            return;

        GunsawLocalizationRuntime existing = FindObjectOfType<GunsawLocalizationRuntime>();
        if (existing != null)
        {
            instance = existing;
            return;
        }

        GameObject go = new GameObject("HG Gunsaw Localization");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GunsawLocalizationRuntime>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
        LoadCatalog();
        SceneManager.sceneLoaded += OnSceneLoaded;
        TMPro_EventManager.TEXT_CHANGED_EVENT.Add(OnTmpTextChanged);
        Canvas.willRenderCanvases += FlushChangedTexts;
        nextRefresh = 0f;
        fullScan = true;
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(OnTmpTextChanged);
        Canvas.willRenderCanvases -= FlushChangedTexts;
    }

    private bool inTextChanged;
    private bool fullScan;

    private readonly HashSet<TMP_Text> changedTexts = new HashSet<TMP_Text>();
    private readonly List<TMP_Text> changedBuffer = new List<TMP_Text>();

    private void OnTmpTextChanged(UnityEngine.Object obj)
    {
        if (inTextChanged || !IsTranslated) return;
        TMP_Text text = obj as TMP_Text;
        if (text != null) changedTexts.Add(text);
    }

    private void FlushChangedTexts()
    {
        if (changedTexts.Count == 0) return;
        changedBuffer.Clear();
        changedBuffer.AddRange(changedTexts);
        changedTexts.Clear();
        inTextChanged = true;
        try
        {
            foreach (TMP_Text text in changedBuffer)
            {
                if (text == null) continue;
                try
                {
                    string before = text.text;
                    ApplyTmp(text, true);
                    if (!ReferenceEquals(before, text.text) && before != text.text && text.isActiveAndEnabled)
                        text.ForceMeshUpdate();
                }
                catch (Exception) { }
            }
        }
        finally
        {
            inTextChanged = false;
            changedBuffer.Clear();
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        nextRefresh = 0f;
        fullScan = true;
        tmpEnglish.Clear(); tmpApplied.Clear(); uiEnglish.Clear(); uiApplied.Clear();
    }

    private void LateUpdate()
    {
        if (Time.unscaledTime < nextRefresh)
            return;
        nextRefresh = Time.unscaledTime + 0.4f;
        ApplyVisibleText();
    }

    public static void SetLanguage(string language)
    {
        string code = HGModLoader.NormalizeLanguage(language);
        if (code != "ko" && code != "ru" && !HGModLoader.ExtraLanguages().Contains(code)) code = "en";
        if (instance != null && code != instance.loadedLanguage)
            instance.RevertAll();
        PlayerPrefs.SetString(LanguagePref, code);
        PlayerPrefs.Save();

        if (instance != null)
        {
            instance.LoadCatalog();
            instance.nextRefresh = 0f;
            instance.fullScan = true;
            instance.ApplyVisibleText();
        }
    }

    public static string Translate(string source)
    {
        if (instance == null || !IsTranslated)
            return source;
        return instance.TranslateCore(source);
    }

    public static Font GetKoreanSystemFont()
    {
        if (instance == null)
            return null;
        instance.EnsureKoreanFont();
        return instance.koreanSystemFont;
    }

    public static void ReloadCatalog()
    {
        if (instance == null) return;
        instance.RevertAll();
        instance.loadedLanguage = null;
        instance.LoadCatalog();
        instance.nextRefresh = 0f;
        instance.fullScan = true;
    }

    private void LoadCatalog()
    {
        string language = Language;
        if (language == loadedLanguage) return;
        loadedLanguage = language;
        enToKo.Clear(); koToEn.Clear(); prefixes.Clear(); regexRules.Clear();
        foreach (string file in HGModLoader.LanguageFiles(language))
        {
            try { LoadAutoTranslatorLines(System.IO.File.ReadAllText(file)); }
            catch (Exception ex) { Debug.LogWarning("[HG Gunsaw Language] mod file " + file + ": " + ex.Message); }
        }
        if (language == "ko")
        {
            LoadCatalog("GunsawKR");
            LoadCatalog("GunsawMPKR");
            LoadAutoTranslatorText("HGLang/ko_github");
        }
        else if (language == "ru")
        {
            LoadAutoTranslatorText("HGLang/ru");
        }
        prefixes.Sort(delegate(KeyValuePair<string, string> a, KeyValuePair<string, string> b)
        {
            return b.Key.Length.CompareTo(a.Key.Length);
        });
    }

    private void AddEntry(string english, string translated)
    {
        if (string.IsNullOrEmpty(english) || string.IsNullOrEmpty(translated) || enToKo.ContainsKey(english)) return;
        enToKo[english] = translated;
        if (!koToEn.ContainsKey(translated)) koToEn[translated] = english;
        if (english.Length >= 3 &&
            (english.EndsWith(" ", StringComparison.Ordinal) ||
             english.EndsWith(":", StringComparison.Ordinal) ||
             english.EndsWith(": ", StringComparison.Ordinal)))
            prefixes.Add(new KeyValuePair<string, string>(english, translated));
    }

    private void LoadAutoTranslatorText(string resource)
    {
        TextAsset asset = Resources.Load<TextAsset>(resource);
        if (asset == null) { Debug.LogWarning("[HG Gunsaw Language] Resources/" + resource + " not found."); return; }
        LoadAutoTranslatorLines(asset.text);
    }

    private void LoadAutoTranslatorLines(string text)
    {
        string[] lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].TrimEnd('\r');
            if (line.Length == 0 || line.TrimStart().StartsWith("//", StringComparison.Ordinal)) continue;
            int split = -1;
            for (int c = 0; c < line.Length; c++)
            {
                if (line[c] == '\\') { c++; continue; }
                if (line[c] == '=') { split = c; break; }
            }
            if (split <= 0) continue;
            string key = line.Substring(0, split);
            string value = Unescape(line.Substring(split + 1));
            if (key.StartsWith("r:\"", StringComparison.Ordinal) && key.EndsWith("\"", StringComparison.Ordinal) && key.Length > 3)
            {
                try { regexRules.Add(new KeyValuePair<Regex, string>(new Regex(key.Substring(3, key.Length - 4), RegexOptions.CultureInvariant), value)); }
                catch (Exception) { }
                continue;
            }
            if (key.StartsWith("sr:", StringComparison.Ordinal)) continue;
            AddEntry(Unescape(key), value);
        }
    }

    private static string Unescape(string s)
    {
        if (s.IndexOf('\\') < 0) return s;
        StringBuilder sb = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c == '\\' && i + 1 < s.Length)
            {
                char n = s[++i];
                switch (n)
                {
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case '=': case '\\': case '/': sb.Append(n); break;
                    default: sb.Append('\\').Append(n); break;
                }
            }
            else sb.Append(c);
        }
        return sb.ToString();
    }

    private void RevertAll()
    {
        inTextChanged = true;
        try
        {
            foreach (TMP_Text t in Resources.FindObjectsOfTypeAll<TMP_Text>())
                if (t != null && t.gameObject.scene.IsValid()) ApplyTmp(t, false);
            foreach (Text t in Resources.FindObjectsOfTypeAll<Text>())
                if (t != null && t.gameObject.scene.IsValid()) ApplyUiText(t, false);
        }
        finally { inTextChanged = false; }
    }

    private void LoadCatalog(string resource)
    {
        TextAsset asset = Resources.Load<TextAsset>(resource);
        if (asset == null)
        {
            Debug.LogError("[HG Gunsaw Language] Resources/" + resource + ".json not found.");
            return;
        }

        GunsawTranslationCatalog catalog;
        try { catalog = JsonUtility.FromJson<GunsawTranslationCatalog>(asset.text); }
        catch (Exception ex)
        {
            Debug.LogError("[HG Gunsaw Language] JSON parse failed: " + ex.Message);
            return;
        }

        if (catalog == null || catalog.translations == null)
            return;

        for (int i = 0; i < catalog.translations.Length; i++)
        {
            GunsawTranslationEntry e = catalog.translations[i];
            if (e == null) continue;
            AddEntry(e.english, e.korean);
        }
    }

    private void ApplyVisibleText()
    {
        bool korean = IsTranslated;
        LoadCatalog();
        if (IsRussian)
            EnsureRussianFonts();
        else if (korean)
            EnsureKoreanFont();

        bool full = fullScan;
        fullScan = false;
        TMP_Text[] tmpTexts = full ? Resources.FindObjectsOfTypeAll<TMP_Text>() : FindObjectsOfType<TMP_Text>();
        for (int i = 0; i < tmpTexts.Length; i++)
        {
            TMP_Text text = tmpTexts[i];
            if (text == null || !text.gameObject.scene.IsValid())
                continue;
            ApplyTmp(text, korean);
        }

        Text[] uiTexts = full ? Resources.FindObjectsOfTypeAll<Text>() : FindObjectsOfType<Text>();
        for (int i = 0; i < uiTexts.Length; i++)
        {
            Text text = uiTexts[i];
            if (text == null || !text.gameObject.scene.IsValid())
                continue;
            ApplyUiText(text, korean);
        }
    }

    private void ApplyTmp(TMP_Text text, bool korean)
    {
        int id = text.GetInstanceID();

        if (!korean)
        {
            string applied;
            string english;
            if (tmpApplied.TryGetValue(id, out applied) &&
                tmpEnglish.TryGetValue(id, out english) &&
                text.text == applied)
            {
                text.text = english;
            }
            tmpApplied.Remove(id);
            tmpEnglish.Remove(id);
            return;
        }

        AddTmpFallback(text);

        string last;
        if (tmpApplied.TryGetValue(id, out last) && text.text == last)
            return;

        string source = text.text ?? string.Empty;
        string recoveredEnglish;
        if (koToEn.TryGetValue(source, out recoveredEnglish))
            source = recoveredEnglish;

        string translated = TranslateCore(source);
        if (translated == source)
            return;

        tmpEnglish[id] = source;
        tmpApplied[id] = translated;
        text.text = translated;
    }

    private void ApplyUiText(Text text, bool korean)
    {
        int id = text.GetInstanceID();

        if (!korean)
        {
            string applied;
            string english;
            if (uiApplied.TryGetValue(id, out applied) &&
                uiEnglish.TryGetValue(id, out english) &&
                text.text == applied)
            {
                text.text = english;
            }
            uiApplied.Remove(id);
            uiEnglish.Remove(id);
            return;
        }

        if (koreanSystemFont != null && IsKorean)
            text.font = koreanSystemFont;

        string last;
        if (uiApplied.TryGetValue(id, out last) && text.text == last)
            return;

        string source = text.text ?? string.Empty;
        string recoveredEnglish;
        if (koToEn.TryGetValue(source, out recoveredEnglish))
            source = recoveredEnglish;

        string translated = TranslateCore(source);
        if (translated == source)
            return;

        uiEnglish[id] = source;
        uiApplied[id] = translated;
        text.text = translated;
    }

    private string TranslateCore(string source)
    {
        if (string.IsNullOrEmpty(source))
            return source;

        string exact;
        if (enToKo.TryGetValue(source, out exact))
            return exact;

        for (int i = 0; i < regexRules.Count; i++)
        {
            Regex rx = regexRules[i].Key;
            if (rx.IsMatch(source))
                return rx.Replace(source, regexRules[i].Value);
        }

        for (int i = 0; i < prefixes.Count; i++)
        {
            string english = prefixes[i].Key;
            if (source.StartsWith(english, StringComparison.Ordinal))
                return prefixes[i].Value + source.Substring(english.Length);
        }

        if (source.IndexOf('<') >= 0)
        {
            bool changed = false;
            StringBuilder sb = new StringBuilder(source.Length + 16);
            int pos = 0;
            foreach (Match m in TagRegex.Matches(source))
            {
                changed |= AppendPiece(sb, source.Substring(pos, m.Index - pos));
                sb.Append(m.Value);
                pos = m.Index + m.Length;
            }
            changed |= AppendPiece(sb, source.Substring(pos));
            if (changed) return sb.ToString();
        }

        return source;
    }

    private bool AppendPiece(StringBuilder sb, string piece)
    {
        string trimmed = piece.Trim();
        string hit;
        if (trimmed.Length == 0 || !enToKo.TryGetValue(trimmed, out hit)) { sb.Append(piece); return false; }
        int lead = piece.IndexOf(trimmed, StringComparison.Ordinal);
        sb.Append(piece, 0, lead).Append(hit).Append(piece, lead + trimmed.Length, piece.Length - lead - trimmed.Length);
        return true;
    }

    private Dictionary<string, string> russianFontMap;
    private readonly Dictionary<string, TMP_FontAsset> russianFallbacks = new Dictionary<string, TMP_FontAsset>();

    private void EnsureRussianFonts()
    {
        if (russianFontMap != null) return;
        russianFontMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        TextAsset map = Resources.Load<TextAsset>("HGLang/ru_fontmap");
        if (map == null) return;
        foreach (string raw in map.text.Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
            int eq = line.LastIndexOf('=');
            if (eq <= 0) continue;
            russianFontMap[line.Substring(0, eq).Trim()] = System.IO.Path.GetFileNameWithoutExtension(line.Substring(eq + 1).Trim());
        }
    }

    private TMP_FontAsset osTmpFallback;
    private bool osFallbackTried;

    private void EnsureOsFallback(TMP_Text text)
    {
        if (!osFallbackTried)
        {
            osFallbackTried = true;
            try
            {
                Font os = Font.CreateDynamicFontFromOSFont(new[] { "Noto Sans CJK SC", "Noto Sans CJK JP", "Noto Sans SC", "Droid Sans Fallback", "sans-serif" }, 32);
                if (os != null)
                {
                    osTmpFallback = TMP_FontAsset.CreateFontAsset(os, 32, 4,
                        UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic);
                    if (osTmpFallback != null) osTmpFallback.name = "HG OS CJK Fallback";
                }
            }
            catch (Exception ex) { Debug.LogWarning("[HG Gunsaw Language] OS fallback: " + ex.Message); }
        }
        if (osTmpFallback == null || text.font == null) return;
        try
        {
            List<TMP_FontAsset> fl = text.font.fallbackFontAssetTable;
            if (fl == null) { fl = new List<TMP_FontAsset>(); text.font.fallbackFontAssetTable = fl; }
            if (!fl.Contains(osTmpFallback)) fl.Add(osTmpFallback);
        }
        catch { }
    }

    private TMP_FontAsset RussianFallbackFor(TMP_FontAsset font)
    {
        EnsureRussianFonts();
        string file;
        if (russianFontMap == null || !russianFontMap.TryGetValue(font.name, out file)) file = "LiberationSans-Regular";
        TMP_FontAsset asset;
        if (russianFallbacks.TryGetValue(file, out asset)) return asset;
        asset = null;
        try
        {
            Font ttf = Resources.Load<Font>("Fonts/Ru/" + file);
            if (ttf != null)
            {
                asset = TMP_FontAsset.CreateFontAsset(ttf, 32, 4,
                    UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic);
                if (asset != null) asset.name = "HG Cyrillic Fallback (" + file + ")";
            }
        }
        catch (Exception ex) { Debug.LogWarning("[HG Gunsaw Language] Cyrillic fallback " + file + ": " + ex.Message); }
        russianFallbacks[file] = asset;
        return asset;
    }

    private void EnsureKoreanFont()
    {
        if (koreanSystemFont != null)
            return;

        koreanSystemFont = Resources.Load<Font>("Fonts/NeoDunggeunmoPro-Regular");

        string[] installed;
        try { installed = Font.GetOSInstalledFontNames(); }
        catch { installed = new string[0]; }

        string chosen = null;
        string[] wanted =
        {
            "Noto Sans CJK KR", "Noto Sans KR", "NotoSansCJK",
            "Malgun Gothic", "맑은 고딕", "NanumGothic",
            "Droid Sans Fallback", "Droid Sans", "Arial Unicode"
        };

        for (int w = 0; w < wanted.Length && chosen == null; w++)
        {
            for (int i = 0; i < installed.Length; i++)
            {
                if (installed[i].IndexOf(wanted[w], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    chosen = installed[i];
                    break;
                }
            }
        }

        try
        {
            if (koreanSystemFont == null && !string.IsNullOrEmpty(chosen))
                koreanSystemFont = Font.CreateDynamicFontFromOSFont(chosen, 40);
            if (koreanSystemFont == null)
                koreanSystemFont = Font.CreateDynamicFontFromOSFont("sans-serif", 40);
        }
        catch { koreanSystemFont = null; }

        if (koreanSystemFont == null)
        {
            Debug.LogWarning("[HG Gunsaw Language] Android/OS Korean font was not found.");
            return;
        }

        try
        {
            koreanTmpFallback = TMP_FontAsset.CreateFontAsset(koreanSystemFont, 32, 4,
                UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic);
            if (koreanTmpFallback != null)
            {
                koreanTmpFallback.name = "HG Android Korean Dynamic Fallback";
                koreanTmpFallback.atlasPopulationMode = AtlasPopulationMode.Dynamic;
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[HG Gunsaw Language] TMP Korean fallback creation failed: " + ex.Message);
            koreanTmpFallback = null;
        }
    }

    private readonly HashSet<int> cleanedFonts = new HashSet<int>();

    private static bool IsBrokenFont(TMP_FontAsset font)
    {
        if (font == null) return true;
        try
        {
            Texture2D[] atlases = font.atlasTextures;
            if (atlases == null || atlases.Length == 0) return true;
            for (int i = 0; i < atlases.Length; i++)
                if (atlases[i] == null) return true;
            return false;
        }
        catch (Exception) { return true; }
    }

    private static void RemoveBrokenFallbacks(List<TMP_FontAsset> list)
    {
        if (list == null) return;
        for (int i = list.Count - 1; i >= 0; i--)
        {
            if (!IsBrokenFont(list[i])) continue;
            Debug.LogWarning("[HG Gunsaw Language] dropped broken TMP fallback font: " + (list[i] != null ? list[i].name : "null"));
            list.RemoveAt(i);
        }
    }

    private void AddTmpFallback(TMP_Text text)
    {
        if (text == null || text.font == null)
            return;
        if (IsRussian)
        {
            try
            {
                TMP_FontAsset cyr = RussianFallbackFor(text.font);
                if (cyr == null) return;
                List<TMP_FontAsset> fl = text.font.fallbackFontAssetTable;
                if (fl == null) { fl = new List<TMP_FontAsset>(); text.font.fallbackFontAssetTable = fl; }
                if (cleanedFonts.Add(text.font.GetInstanceID())) RemoveBrokenFallbacks(fl);
                if (!fl.Contains(cyr)) fl.Insert(0, cyr);
            }
            catch { }
            return;
        }
        if (!IsKorean) EnsureOsFallback(text);
        if (koreanTmpFallback == null)
            return;

        try
        {
            List<TMP_FontAsset> list = text.font.fallbackFontAssetTable;
            if (list == null)
            {
                list = new List<TMP_FontAsset>();
                text.font.fallbackFontAssetTable = list;
            }
            if (cleanedFonts.Add(text.font.GetInstanceID()))
                RemoveBrokenFallbacks(list);
            if (!list.Contains(koreanTmpFallback))
                list.Add(koreanTmpFallback);
        }
        catch { }
    }
}
