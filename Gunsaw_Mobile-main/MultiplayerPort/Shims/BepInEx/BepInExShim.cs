using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace BepInEx
{
    [AttributeUsage(AttributeTargets.Class)]
    public class BepInPlugin : Attribute
    {
        public BepInPlugin(string GUID, string Name, string Version)
        {
            this.GUID = GUID;
            this.Name = Name;
            try { this.Version = new Version(Version); } catch { this.Version = new Version(0, 0); }
        }

        public string GUID { get; protected set; }
        public string Name { get; protected set; }
        public Version Version { get; protected set; }
    }

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public class BepInDependency : Attribute
    {
        [Flags]
        public enum DependencyFlags
        {
            HardDependency = 1,
            SoftDependency = 2
        }

        public BepInDependency(string DependencyGUID, DependencyFlags Flags = DependencyFlags.HardDependency)
        {
            this.DependencyGUID = DependencyGUID;
            this.Flags = Flags;
        }

        public string DependencyGUID { get; protected set; }
        public DependencyFlags Flags { get; protected set; }
    }

    /// <summary>Loaded plugin info. On mobile only the woven multiplayer mod exists, so lookups for
    /// other PC plugins (compatibility checks) find nothing.</summary>
    public class PluginInfo
    {
        public BepInPlugin Metadata { get; internal set; }
        public BaseUnityPlugin Instance { get; internal set; }
        public string Location { get; internal set; }
    }

    /// <summary>Paths map onto Application.persistentDataPath on device.</summary>
    public static class Paths
    {
        private static string Root => Application.persistentDataPath;

        public static string GameRootPath => Root;
        public static string BepInExRootPath => Ensure(Path.Combine(Root, "BepInEx"));
        public static string ConfigPath => Ensure(Path.Combine(BepInExRootPath, "config"));
        public static string PluginPath => Ensure(Path.Combine(BepInExRootPath, "plugins"));

        private static string Ensure(string p)
        {
            try { Directory.CreateDirectory(p); } catch { }
            return p;
        }
    }

    public abstract class BaseUnityPlugin : MonoBehaviour
    {
        // Unity forbids most engine calls (persistentDataPath, ...) in MonoBehaviour
        // constructors, so everything is created on first use (from Awake onwards).
        private Configuration.ConfigFile config;
        private Logging.ManualLogSource logger;
        private BepInPlugin meta;
        private bool metaRead;

        private BepInPlugin Meta
        {
            get
            {
                if (!metaRead)
                {
                    object[] attrs = GetType().GetCustomAttributes(typeof(BepInPlugin), true);
                    meta = attrs.Length > 0 ? (BepInPlugin)attrs[0] : null;
                    metaRead = true;
                }
                return meta;
            }
        }

        private string Guid => Meta?.GUID ?? GetType().FullName;

        public Configuration.ConfigFile Config =>
            config ?? (config = new Configuration.ConfigFile(Path.Combine(Paths.ConfigPath, Guid + ".cfg"), false));

        protected Logging.ManualLogSource Logger =>
            logger ?? (logger = new Logging.ManualLogSource(Meta?.Name ?? Guid));
    }
}

namespace BepInEx.Logging
{
    public class ManualLogSource
    {
        public ManualLogSource(string sourceName) { SourceName = sourceName; }
        public string SourceName { get; }

        public void LogInfo(object data) => Debug.Log("[" + SourceName + "] " + data);
        public void LogMessage(object data) => Debug.Log("[" + SourceName + "] " + data);
        public void LogDebug(object data) => Debug.Log("[" + SourceName + "] " + data);
        public void LogWarning(object data) => Debug.LogWarning("[" + SourceName + "] " + data);
        public void LogError(object data) => Debug.LogError("[" + SourceName + "] " + data);
        public void LogFatal(object data) => Debug.LogError("[" + SourceName + "] FATAL " + data);
    }
}

namespace BepInEx.Configuration
{
    public abstract class ConfigEntryBase
    {
        internal ConfigEntryBase(ConfigFile file, string section, string key, string description, Type type)
        {
            ConfigFile = file;
            Section = section;
            Key = key;
            Description = description;
            SettingType = type;
        }

        public ConfigFile ConfigFile { get; }
        public string Section { get; }
        public string Key { get; }
        public string Description { get; }
        public Type SettingType { get; }
        public abstract object BoxedValue { get; set; }
        public abstract string GetSerializedValue();
        public abstract void SetSerializedValue(string value);
    }

    public sealed class ConfigEntry<T> : ConfigEntryBase
    {
        private T value;

        internal ConfigEntry(ConfigFile file, string section, string key, T defaultValue, string description)
            : base(file, section, key, description, typeof(T))
        {
            DefaultValue = defaultValue;
            value = defaultValue;
        }

        public T DefaultValue { get; }

        public event EventHandler SettingChanged;

        public T Value
        {
            get => value;
            set
            {
                if (Equals(this.value, value)) return;
                this.value = value;
                SettingChanged?.Invoke(this, EventArgs.Empty);
                ConfigFile.OnEntryChanged();
            }
        }

        public override object BoxedValue
        {
            get => value;
            set => Value = (T)value;
        }

        public override string GetSerializedValue() => ConfigValueConverter.Serialize(value, typeof(T));

        public override void SetSerializedValue(string text)
        {
            if (ConfigValueConverter.TryDeserialize(text, typeof(T), out object parsed)) value = (T)parsed;
        }
    }

    /// <summary>BepInEx-compatible .cfg file (same text format, so PC configs can be copied over).</summary>
    public class ConfigFile
    {
        private readonly Dictionary<string, ConfigEntryBase> entries = new Dictionary<string, ConfigEntryBase>();
        private readonly Dictionary<string, string> orphaned = new Dictionary<string, string>();

        public ConfigFile(string configPath, bool saveOnInit)
        {
            ConfigFilePath = configPath;
            Reload();
            if (saveOnInit) Save();
        }

        public string ConfigFilePath { get; }
        public bool SaveOnConfigSet { get; set; } = true;

        public ConfigEntry<T> Bind<T>(string section, string key, T defaultValue, string description)
        {
            string id = section + "\u0000" + key;
            if (entries.TryGetValue(id, out var existing) && existing is ConfigEntry<T> typed) return typed;
            var entry = new ConfigEntry<T>(this, section, key, defaultValue, description);
            if (orphaned.TryGetValue(id, out var raw))
            {
                entry.SetSerializedValue(raw);
                orphaned.Remove(id);
            }
            entries[id] = entry;
            if (SaveOnConfigSet) Save();
            return entry;
        }

        internal void OnEntryChanged()
        {
            if (SaveOnConfigSet) Save();
        }

        public void Reload()
        {
            orphaned.Clear();
            if (!File.Exists(ConfigFilePath)) return;
            string section = "";
            foreach (string rawLine in File.ReadAllLines(ConfigFilePath))
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                if (line.StartsWith("[") && line.EndsWith("]"))
                {
                    section = line.Substring(1, line.Length - 2).Trim();
                    continue;
                }
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string key = line.Substring(0, eq).Trim();
                string val = line.Substring(eq + 1).Trim();
                string id = section + "\u0000" + key;
                if (entries.TryGetValue(id, out var e)) e.SetSerializedValue(val);
                else orphaned[id] = val;
            }
        }

        public void Save()
        {
            try
            {
                var bySection = new SortedDictionary<string, List<ConfigEntryBase>>(StringComparer.Ordinal);
                foreach (var e in entries.Values)
                {
                    if (!bySection.TryGetValue(e.Section, out var list)) bySection[e.Section] = list = new List<ConfigEntryBase>();
                    list.Add(e);
                }
                var sb = new StringBuilder();
                sb.AppendLine("## Settings file was created by plugin (HGSoft Gunsaw Mobile BepInEx shim)");
                sb.AppendLine();
                foreach (var kv in bySection)
                {
                    sb.Append('[').Append(kv.Key).AppendLine("]");
                    sb.AppendLine();
                    foreach (var e in kv.Value)
                    {
                        if (!string.IsNullOrEmpty(e.Description)) sb.Append("## ").AppendLine(e.Description.Replace("\n", "\n## "));
                        sb.Append("# Setting type: ").AppendLine(e.SettingType.Name);
                        sb.Append(e.Key).Append(" = ").AppendLine(e.GetSerializedValue());
                        sb.AppendLine();
                    }
                }
                foreach (var kv in orphaned)
                {
                    int split = kv.Key.IndexOf('\u0000');
                    sb.Append('[').Append(kv.Key.Substring(0, split)).AppendLine("]");
                    sb.Append(kv.Key.Substring(split + 1)).Append(" = ").AppendLine(kv.Value);
                    sb.AppendLine();
                }
                Directory.CreateDirectory(Path.GetDirectoryName(ConfigFilePath));
                File.WriteAllText(ConfigFilePath, sb.ToString());
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[BepInEx shim] config save failed: " + ex.Message);
            }
        }
    }

    internal static class ConfigValueConverter
    {
        public static string Serialize(object value, Type t)
        {
            if (value == null) return "";
            if (t == typeof(string)) return Escape((string)value);
            if (t == typeof(bool)) return (bool)value ? "true" : "false";
            if (t == typeof(float)) return ((float)value).ToString("R", CultureInfo.InvariantCulture);
            if (t == typeof(double)) return ((double)value).ToString("R", CultureInfo.InvariantCulture);
            if (t == typeof(Color))
            {
                var c = (Color)value;
                return ColorUtility.ToHtmlStringRGBA(c);
            }
            if (value is IFormattable f) return f.ToString(null, CultureInfo.InvariantCulture);
            return value.ToString();
        }

        public static bool TryDeserialize(string text, Type t, out object result)
        {
            result = null;
            try
            {
                if (t == typeof(string)) { result = Unescape(text); return true; }
                if (t.IsEnum) { result = Enum.Parse(t, text, true); return true; }
                if (t == typeof(bool)) { result = bool.Parse(text); return true; }
                if (t == typeof(Color))
                {
                    if (ColorUtility.TryParseHtmlString("#" + text.TrimStart('#'), out var c)) { result = c; return true; }
                    return false;
                }
                result = Convert.ChangeType(text, t, CultureInfo.InvariantCulture);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static string Escape(string s) => s.Replace("\\", "\\\\").Replace("\n", "\\n").Replace("\r", "\\r");

        private static string Unescape(string s)
        {
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                if (ch == '\\' && i + 1 < s.Length)
                {
                    char n = s[++i];
                    sb.Append(n == 'n' ? '\n' : n == 'r' ? '\r' : n);
                }
                else sb.Append(ch);
            }
            return sb.ToString();
        }
    }
}

namespace BepInEx.Bootstrap
{
    public static class Chainloader
    {
        public static System.Collections.Generic.Dictionary<string, BepInEx.PluginInfo> PluginInfos { get; } =
            new System.Collections.Generic.Dictionary<string, BepInEx.PluginInfo>();
    }
}
