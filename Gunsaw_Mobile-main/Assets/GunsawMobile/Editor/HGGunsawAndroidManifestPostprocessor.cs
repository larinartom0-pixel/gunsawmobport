#if UNITY_EDITOR && UNITY_ANDROID
using System.IO;
using System.Xml;
using UnityEditor.Android;
using UnityEngine;

public sealed class HGGunsawAndroidManifestPostprocessor : IPostGenerateGradleAndroidProject
{
    public int callbackOrder { get { return 1000; } }

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        string manifest = Path.Combine(path, "src", "main", "AndroidManifest.xml");
        if (!File.Exists(manifest))
        {
            Debug.LogWarning("[HG Gunsaw Haptics] Gradle AndroidManifest.xml not found: " + manifest);
            return;
        }

        const string androidNs = "http://schemas.android.com/apk/res/android";
        XmlDocument doc = new XmlDocument();
        doc.PreserveWhitespace = true;
        doc.Load(manifest);
        XmlElement root = doc.DocumentElement;
        if (root == null) return;

        bool exists = false;
        foreach (XmlNode n in root.SelectNodes("uses-permission"))
        {
            XmlElement e = n as XmlElement;
            if (e != null && e.GetAttribute("name", androidNs) == "android.permission.VIBRATE")
            {
                exists = true;
                break;
            }
        }

        bool changed = false;
        if (!exists)
        {
            XmlElement permission = doc.CreateElement("uses-permission");
            permission.SetAttribute("name", androidNs, "android.permission.VIBRATE");
            root.PrependChild(permission);
            changed = true;
        }

        XmlElement app = root.SelectSingleNode("application") as XmlElement;
        if (app != null && app.GetAttribute("usesCleartextTraffic", androidNs) != "true")
        {
            app.SetAttribute("usesCleartextTraffic", androidNs, "true");
            changed = true;
        }

        if (changed) doc.Save(manifest);
    }
}
#endif
