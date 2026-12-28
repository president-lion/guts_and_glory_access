using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace GutsAndGloryAccess;

/// <summary>
/// The roads of a track, for leading along them rather than straight at a checkpoint.
/// Two kinds are found (checked in the scenes): roads painted on the terrain with the AsphaltOld
/// splat layer (Road Trip, Cannons on Main Street, The Grand Rock Motel, the theme park and others;
/// every Road Trip checkpoint can be reached on asphalt alone), and road meshes named Road, Road_003
/// ... with mesh colliders (Mountain Pass). They are rasterised once per scene into a 2 m grid over
/// the course; routes are found by A* on a worker thread so a long search never stalls a frame.
/// </summary>
internal static class RoadMap
{
    private static string _scene;
    private static RoadGrid _grid;
    private static RoutePlanner _planner;
    private static readonly object _lock = new object();
    private static Route _result;
    private static int _resultId, _requestId;
    private static bool _busy;

    public static RoadGrid Grid { get { return _grid; } }

    /// <summary>Builds the grid for this scene (kept across respawns, which reload the same scene).</summary>
    public static void Prepare(string scene, List<Vector3> course)
    {
        if (scene == _scene && _grid != null) return;
        _scene = scene;
        _grid = null; _planner = null;
        try
        {
            var t0 = Time.realtimeSinceStartup;
            var g = Build(course);
            var count = g != null ? g.Count : 0;
            Log.Append("cues.log", "roads: " + count + " road cells" + (g != null ? " of " + g.W + " x " + g.H : "") +
                " in " + Mathf.RoundToInt((Time.realtimeSinceStartup - t0) * 1000f) + " ms");
            if (count < 50) return;
            _grid = g;
            _planner = new RoutePlanner(g);
        }
        catch (Exception ex) { Log.Once("RoadMap.Build", ex); }
    }

    private static RoadGrid Build(List<Vector3> course)
    {
        if (course.Count == 0) return null;
        float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
        foreach (var p in course)
        {
            minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
            minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z);
        }
        const float margin = 200f;
        minX -= margin; minZ -= margin; maxX += margin; maxZ += margin;
        var cell = Mathf.Max(2f, Mathf.Max(maxX - minX, maxZ - minZ) / 1500f);
        var w = Mathf.CeilToInt((maxX - minX) / cell);
        var h = Mathf.CeilToInt((maxZ - minZ) / cell);
        var g = new RoadGrid(minX, minZ, cell, w, h);
        foreach (var t in UnityEngine.Terrain.activeTerrains) Paint(g, t);
        Meshes(g);
        return g;
    }

    private static bool IsRoadTexture(string name)
    {
        var n = (name ?? "").ToLowerInvariant();
        return n.Contains("asphalt");
    }

    /// <summary>Terrain cells whose road layers weigh more than 0.3, read a strip of rows at a time.</summary>
    private static void Paint(RoadGrid g, UnityEngine.Terrain t)
    {
        if (t == null || t.terrainData == null) return;
        var td = t.terrainData;
        var protos = td.splatPrototypes;
        var layers = new List<int>();
        for (var i = 0; i < protos.Length; i++)
            if (protos[i].texture != null && IsRoadTexture(protos[i].texture.name)) layers.Add(i);
        if (layers.Count == 0) return;
        int aw = td.alphamapWidth, ah = td.alphamapHeight;
        var origin = t.transform.position;
        var size = td.size;
        const int strip = 64;
        for (var y0 = 0; y0 < ah; y0 += strip)
        {
            var rows = Mathf.Min(strip, ah - y0);
            var maps = td.GetAlphamaps(0, y0, aw, rows);
            for (var y = 0; y < rows; y++)
                for (var x = 0; x < aw; x++)
                {
                    var wsum = 0f;
                    foreach (var l in layers) wsum += maps[y, x, l];
                    if (wsum <= 0.3f) continue;
                    // One alphamap texel can span several grid cells: mark them all.
                    var wx0 = origin.x + x * size.x / aw;
                    var wz0 = origin.z + (y0 + y) * size.z / ah;
                    var tx = size.x / aw; var tz = size.z / ah;
                    for (var fz = 0f; fz < tz; fz += g.Cell * 0.5f)
                        for (var fx = 0f; fx < tx; fx += g.Cell * 0.5f)
                            g.Mark(wx0 + fx, wz0 + fz);
                }
        }
    }

    private static bool IsRoadObject(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        var n = name.ToLowerInvariant();
        if (!n.StartsWith("road")) return false;
        if (n.Length == 4) return true;
        var c = n[4];
        return c == '_' || c == ' ' || c == '(' || c == '.' || char.IsDigit(c);
    }

    /// <summary>Road meshes: rays straight down over each road collider's bounds.</summary>
    private static void Meshes(RoadGrid g)
    {
        foreach (var col in UnityEngine.Object.FindObjectsOfType<Collider>())
        {
            if (col == null || col.isTrigger || !IsRoadObject(col.gameObject.name)) continue;
            var b = col.bounds;
            if (b.size.x > 4000f || b.size.z > 4000f) continue;
            var mc = col as MeshCollider;
            if (mc != null && mc.sharedMesh != null && mc.sharedMesh.isReadable) { Triangles(g, mc); continue; }
            var step = g.Cell;
            for (var z = b.min.z; z <= b.max.z; z += step)
                for (var x = b.min.x; x <= b.max.x; x += step)
                {
                    RaycastHit hit;
                    if (col.Raycast(new Ray(new Vector3(x, b.max.y + 1f, z), Vector3.down), out hit, b.size.y + 2f))
                        g.Mark(x, z);
                }
        }
    }

    /// <summary>A readable road mesh: each triangle's ground plan, sampled every half cell.</summary>
    private static void Triangles(RoadGrid g, MeshCollider mc)
    {
        var m = mc.sharedMesh;
        var verts = m.vertices;
        var tris = m.triangles;
        var tr = mc.transform;
        var w = new Vector3[verts.Length];
        for (var i = 0; i < verts.Length; i++) w[i] = tr.TransformPoint(verts[i]);
        var step = g.Cell * 0.5f;
        for (var t = 0; t + 2 < tris.Length; t += 3)
        {
            Vector3 a = w[tris[t]], b = w[tris[t + 1]], c = w[tris[t + 2]];
            float x0 = Mathf.Min(a.x, Mathf.Min(b.x, c.x)), x1 = Mathf.Max(a.x, Mathf.Max(b.x, c.x));
            float z0 = Mathf.Min(a.z, Mathf.Min(b.z, c.z)), z1 = Mathf.Max(a.z, Mathf.Max(b.z, c.z));
            if (x1 - x0 > 500f || z1 - z0 > 500f) continue;
            g.Mark(a.x, a.z); g.Mark(b.x, b.z); g.Mark(c.x, c.z);
            for (var z = z0; z <= z1; z += step)
                for (var x = x0; x <= x1; x += step)
                    if (Inside(x, z, a, b, c)) g.Mark(x, z);
        }
    }

    private static bool Inside(float x, float z, Vector3 a, Vector3 b, Vector3 c)
    {
        float d1 = (x - b.x) * (a.z - b.z) - (a.x - b.x) * (z - b.z);
        float d2 = (x - c.x) * (b.z - c.z) - (b.x - c.x) * (z - c.z);
        float d3 = (x - a.x) * (c.z - a.z) - (c.x - a.x) * (z - a.z);
        var neg = d1 < 0 || d2 < 0 || d3 < 0;
        var pos = d1 > 0 || d2 > 0 || d3 > 0;
        return !(neg && pos);
    }

    /// <summary>Starts a search on a worker thread; false while one is still running.</summary>
    public static bool Request(Vector3 from, Vector3 to, out int id)
    {
        id = 0;
        var planner = _planner;
        if (planner == null) return false;
        lock (_lock)
        {
            if (_busy) return false;
            _busy = true;
            id = ++_requestId;
        }
        var a = new P2(from.x, from.z); var b = new P2(to.x, to.z); var myId = id;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            Route r = null;
            try { r = planner.Find(a, b); }
            catch (Exception ex) { Log.Once("RoadMap.Find", ex); }
            lock (_lock) { _result = r; _resultId = myId; _busy = false; }
        });
        return true;
    }

    /// <summary>The finished search with this id, once (null until then).</summary>
    public static bool TakeResult(int id, out Route route)
    {
        lock (_lock)
        {
            route = null;
            if (_resultId != id || id == 0) return false;
            route = _result;
            _result = null; _resultId = 0;
            return true;
        }
    }
}
