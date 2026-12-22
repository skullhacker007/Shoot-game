#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Read-only diagnostic: lists visible objects that have no collider (on themselves, their parents or children).
/// Run it while the game is playing (after the world has loaded) so runtime-added colliders are counted.
/// Menu: Tools > Report Objects Without Colliders. Output: NoColliderReport.txt in the project root.
/// </summary>
public static class NoColliderReport
{
    private const float MinHeight = 0.3f;
    private const float MinWidth = 0.3f;

    private class Group
    {
        public int Count;
        public string ExamplePath;
        public Vector3 ExampleSize;
        public Vector3 ExamplePos;
        public bool Combined;
    }

    [MenuItem("Tools/Report Objects Without Colliders")]
    public static void Run()
    {
        Renderer[] renderers = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        Dictionary<string, Group> groups = new Dictionary<string, Group>();
        int total = 0;
        int missing = 0;

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null || r is ParticleSystemRenderer || r is SkinnedMeshRenderer || r is TrailRenderer || r is LineRenderer)
            {
                continue;
            }

            string n = r.gameObject.name;
            if (n.Contains("_LOD1") || n.Contains("_LOD2") || n.Contains("_LOD3") || n.Contains("_LOD4") ||
                n.Contains("Water") || n.Contains("Sky") || n.Contains("Cloud"))
            {
                continue;
            }

            Bounds b = r.bounds;
            if (b.size.y < MinHeight || Mathf.Max(b.size.x, b.size.z) < MinWidth)
            {
                continue;
            }

            total++;
            if (r.GetComponentInParent<Collider>() != null || r.GetComponentInChildren<Collider>() != null)
            {
                continue;
            }

            missing++;
            string key = Regex.Replace(n, @"[\s_]*\(?\d+\)?$", string.Empty);
            if (key.Length == 0)
            {
                key = n;
            }

            if (!groups.TryGetValue(key, out Group g))
            {
                MeshFilter mf = r.GetComponent<MeshFilter>();
                g = new Group
                {
                    ExamplePath = GetPath(r.transform),
                    ExampleSize = b.size,
                    ExamplePos = b.center,
                    Combined = mf != null && mf.sharedMesh != null && mf.sharedMesh.name.Contains("Combined"),
                };
                groups[key] = g;
            }

            g.Count++;
        }

        List<KeyValuePair<string, Group>> sorted = new List<KeyValuePair<string, Group>>(groups);
        sorted.Sort((a, c) => c.Value.Count.CompareTo(a.Value.Count));

        StringBuilder sb = new StringBuilder(8192);
        sb.AppendLine("Objects without colliders (visible renderers at least 0.3 m in size)");
        sb.AppendLine($"Renderers checked: {total}   without collider: {missing}   distinct names: {sorted.Count}");
        sb.AppendLine($"Playing: {Application.isPlaying}  (run while playing so runtime colliders are counted)");
        sb.AppendLine();
        sb.AppendLine("Count | Name | Example size (x,y,z) | Example center | Combined mesh | Example path");
        for (int i = 0; i < sorted.Count; i++)
        {
            Group g = sorted[i].Value;
            sb.AppendLine(
                $"{g.Count} | {sorted[i].Key} | {g.ExampleSize.x:F1},{g.ExampleSize.y:F1},{g.ExampleSize.z:F1} | " +
                $"{g.ExamplePos.x:F0},{g.ExamplePos.y:F0},{g.ExamplePos.z:F0} | {(g.Combined ? "yes" : "no")} | {g.ExamplePath}");
        }

        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        string path = Path.Combine(projectRoot, "NoColliderReport.txt");
        File.WriteAllText(path, sb.ToString());
        Debug.Log($"NoColliderReport: {missing} of {total} renderers have no collider ({sorted.Count} distinct names). Written to {path}");
    }

    private static string GetPath(Transform t)
    {
        StringBuilder sb = new StringBuilder(t.name);
        Transform p = t.parent;
        int depth = 0;
        while (p != null && depth < 6)
        {
            sb.Insert(0, p.name + "/");
            p = p.parent;
            depth++;
        }

        return sb.ToString();
    }
}
#endif
