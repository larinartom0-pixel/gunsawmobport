#if UNITY_EDITOR

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public static class HGCrossplayExporter
{
    public sealed class Source
    {
        public string Key;
        public Transform HashRoot;
        public Transform PoseRoot;
        public bool OffsetsInRootSpace;
        public Func<string, uint> Hash;
        public Func<string, bool> Include;
        public int Limit = 32;
    }

    public static void Export(string outDir, string game, IList<Source> sources)
    {
        if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
        Directory.CreateDirectory(outDir);
        var manifest = new HGXCManifest { version = HGCrossplay.ProtocolVersion, game = game };
        var chars = new List<HGXCCharacter>();
        var written = new Dictionary<Sprite, string>();
        foreach (Source src in sources)
        {
            var c = new HGXCCharacter { key = src.Key };
            var parts = new List<HGXCPart>();
            var used = new HashSet<uint>();
            SpriteRenderer[] renderers = src.HashRoot.GetComponentsInChildren<SpriteRenderer>(true);
            Array.Sort(renderers, (a, b) => string.CompareOrdinal(HGCrossplay.PartPath(src.HashRoot, a.transform), HGCrossplay.PartPath(src.HashRoot, b.transform)));
            bool hasBounds = false;
            Bounds bounds = new Bounds();
            foreach (SpriteRenderer r in renderers)
            {
                if (r == null || r.sprite == null || r.sprite.texture == null) continue;
                string path = HGCrossplay.PartPath(src.HashRoot, r.transform);
                if (src.Include != null && !src.Include(path)) continue;
                uint hash = src.Hash(path);
                if (!used.Add(hash)) continue;

                string file;
                if (!written.TryGetValue(r.sprite, out file))
                {
                    file = Sanitize(game + "_" + r.sprite.name) + "_" + written.Count + ".png";
                    File.WriteAllBytes(Path.Combine(outDir, file), SpritePng(r.sprite));
                    written[r.sprite] = file;
                }

                Transform pr = src.PoseRoot;
                Vector3 off = src.OffsetsInRootSpace ? pr.InverseTransformPoint(r.transform.position) : r.transform.position - pr.position;
                float rot = src.OffsetsInRootSpace ? Mathf.DeltaAngle(pr.eulerAngles.z, r.transform.eulerAngles.z) : r.transform.eulerAngles.z;
                Vector3 scale = r.transform.lossyScale;
                Rect rect = r.sprite.rect;
                parts.Add(new HGXCPart
                {
                    hash = hash,
                    path = path,
                    sprite = file,
                    pivotX = r.sprite.pivot.x / rect.width,
                    pivotY = r.sprite.pivot.y / rect.height,
                    ppu = r.sprite.pixelsPerUnit,
                    sorting = r.sortingOrder,
                    r = r.color.r, g = r.color.g, b = r.color.b, a = r.color.a,
                    restX = off.x, restY = off.y, restRot = rot,
                    restScaleX = scale.x, restScaleY = scale.y,
                    restEnabled = r.enabled && r.gameObject.activeInHierarchy
                });
                Bounds sb = r.sprite.bounds;
                Matrix4x4 m = r.transform.localToWorldMatrix;
                for (int corner = 0; corner < 4; corner++)
                {
                    Vector3 p = m.MultiplyPoint3x4(new Vector3(corner % 2 == 0 ? sb.min.x : sb.max.x, corner < 2 ? sb.min.y : sb.max.y, 0f));
                    if (!hasBounds) { bounds = new Bounds(p, Vector3.zero); hasBounds = true; }
                    else bounds.Encapsulate(p);
                }
                if (parts.Count >= src.Limit) break;
            }
            c.parts = parts.ToArray();
            c.height = hasBounds ? bounds.size.y : 1.8f;
            chars.Add(c);
        }
        manifest.characters = chars.ToArray();
        File.WriteAllText(Path.Combine(outDir, "manifest.json"), JsonUtility.ToJson(manifest, true));
    }

    private static byte[] SpritePng(Sprite sprite)
    {
        Texture2D src = sprite.texture;
        Rect rect = sprite.rect;
        var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var prev = RenderTexture.active;
        Graphics.Blit(src, rt);
        RenderTexture.active = rt;
        var tex = new Texture2D(Mathf.CeilToInt(rect.width), Mathf.CeilToInt(rect.height), TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(rect.x, rect.y, rect.width, rect.height), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        byte[] png = tex.EncodeToPNG();
        UnityEngine.Object.DestroyImmediate(tex);
        return png;
    }

    private static string Sanitize(string s)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return s.Replace(' ', '_').Replace('#', '_');
    }
}
#endif
