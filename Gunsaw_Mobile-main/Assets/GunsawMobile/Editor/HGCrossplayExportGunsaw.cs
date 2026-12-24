#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class HGCrossplayExportGunsaw
{
    public static readonly string[] Characters =
    {
        "BaseEnemy", "OrangeEnemy", "MilkyEnemy", "LeapyEnemy", "ChompyEnemy",
        "RozaEnemy", "VoyagerEnemy", "BaronEnemy", "ChikEnemy", "CrystalEnemy"
    };

    [MenuItem("HGSoft/Gunsaw Mobile/Crossplay/Export Gunsaw characters for CU")]
    public static void Run()
    {
        var sources = new List<HGCrossplayExporter.Source>();
        var spawned = new List<GameObject>();
        try
        {
            foreach (string key in Characters)
            {
                GameObject prefab = Resources.Load<GameObject>("Enemies/" + key);
                if (prefab == null) { Debug.LogWarning("[HG Crossplay Export] missing Enemies/" + key); continue; }
                GameObject go = Object.Instantiate(prefab, new Vector3(1000f + spawned.Count * 20f, 0f, 0f), Quaternion.identity);
                spawned.Add(go);
                BodyScript body = go.GetComponentInChildren<BodyScript>(true);
                Transform hashRoot = body != null ? body.transform : go.transform;
                Transform poseRoot = body != null && body.mainTorso != null ? body.mainTorso.transform : hashRoot;
                string k = key;
                sources.Add(new HGCrossplayExporter.Source
                {
                    Key = key,
                    HashRoot = hashRoot,
                    PoseRoot = poseRoot,
                    OffsetsInRootSpace = false,
                    Hash = path => HGCrossplay.StableHash(k + ":" + path),
                    Include = HGPlazaLink.IsSharedPart,
                    Limit = 64
                });
            }
            HGCrossplayExporter.Export(Path.GetFullPath("HGCrossplayExport/Gunsaw"), HGCrossplay.GameGunsaw, sources);
        }
        finally
        {
            foreach (GameObject go in spawned) Object.DestroyImmediate(go);
        }
    }
}
#endif
