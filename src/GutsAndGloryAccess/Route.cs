using System;
using System.Collections.Generic;

namespace GutsAndGloryAccess;

/// <summary>A point on the ground plane (world x and z).</summary>
internal struct P2
{
    public float X, Z;
    public P2(float x, float z) { X = x; Z = z; }
    public static P2 operator +(P2 a, P2 b) { return new P2(a.X + b.X, a.Z + b.Z); }
    public static P2 operator -(P2 a, P2 b) { return new P2(a.X - b.X, a.Z - b.Z); }
    public static P2 operator *(P2 a, float k) { return new P2(a.X * k, a.Z * k); }
    public float Length { get { return (float)Math.Sqrt(X * X + Z * Z); } }
    public static float Dot(P2 a, P2 b) { return a.X * b.X + a.Z * b.Z; }
    /// <summary>Signed angle in degrees from a to b; positive turns right (clockwise seen from above, Unity axes).</summary>
    public static float Turn(P2 a, P2 b)
    {
        var cross = a.Z * b.X - a.X * b.Z;
        return (float)(Math.Atan2(cross, Dot(a, b)) * 180.0 / Math.PI);
    }
}

/// <summary>Which cells of a square grid over the course are road.</summary>
internal sealed class RoadGrid
{
    public readonly float X0, Z0, Cell;
    public readonly int W, H;
    public readonly bool[] Road;

    public RoadGrid(float x0, float z0, float cell, int w, int h)
    {
        X0 = x0; Z0 = z0; Cell = cell; W = w; H = h;
        Road = new bool[w * h];
    }

    public int Count { get { var n = 0; foreach (var r in Road) if (r) n++; return n; } }

    public bool Cell2(float x, float z, out int i, out int j)
    {
        i = (int)Math.Floor((x - X0) / Cell);
        j = (int)Math.Floor((z - Z0) / Cell);
        return i >= 0 && j >= 0 && i < W && j < H;
    }

    public void Mark(float x, float z)
    {
        if (Cell2(x, z, out var i, out var j)) Road[j * W + i] = true;
    }

    public P2 Centre(int idx) { return new P2(X0 + (idx % W + 0.5f) * Cell, Z0 + (idx / W + 0.5f) * Cell); }

    /// <summary>Road within one cell of the point (the painted road's edge is soft).</summary>
    public bool Near(float x, float z)
    {
        if (!Cell2(x, z, out var i, out var j)) return false;
        for (var dj = -1; dj <= 1; dj++)
            for (var di = -1; di <= 1; di++)
            {
                int a = i + di, b = j + dj;
                if (a >= 0 && b >= 0 && a < W && b < H && Road[b * W + a]) return true;
            }
        return false;
    }
}

/// <summary>A bend in a route: where it starts (metres along) and how far it turns (degrees, + right).</summary>
internal struct Corner
{
    public float S;
    public float Angle;
    public P2 Where;
}

/// <summary>A route along the ground, sampled every Step metres and smoothed.</summary>
internal sealed class Route
{
    public const float Step = 4f;
    public readonly List<P2> Points = new List<P2>();
    public readonly List<float> S = new List<float>();
    public readonly List<Corner> Corners = new List<Corner>();
    public float OnRoad;
    public float Length { get { return S.Count > 0 ? S[S.Count - 1] : 0f; } }

    public Route(List<P2> raw)
    {
        // Resample at even steps, then a moving average over 5 samples takes out the grid's staircase.
        var even = new List<P2>();
        if (raw.Count > 0) even.Add(raw[0]);
        var carry = 0f;
        for (var k = 1; k < raw.Count; k++)
        {
            var a = raw[k - 1];
            var seg = raw[k] - a;
            var len = seg.Length;
            if (len < 1e-4f) continue;
            var t = Step - carry;
            while (t <= len)
            {
                even.Add(a + seg * (t / len));
                t += Step;
            }
            carry = len - (t - Step);
        }
        if (raw.Count > 1 && (even[even.Count - 1] - raw[raw.Count - 1]).Length > 0.5f) even.Add(raw[raw.Count - 1]);
        for (var k = 0; k < even.Count; k++)
        {
            if (k == 0 || k == even.Count - 1) { Points.Add(even[k]); continue; }
            var sum = new P2(0, 0); var n = 0;
            for (var m = Math.Max(0, k - 2); m <= Math.Min(even.Count - 1, k + 2); m++) { sum = sum + even[m]; n++; }
            Points.Add(sum * (1f / n));
        }
        var s = 0f;
        for (var k = 0; k < Points.Count; k++)
        {
            if (k > 0) s += (Points[k] - Points[k - 1]).Length;
            S.Add(s);
        }
        FindCorners();
    }

    private P2 Heading(int k)
    {
        var a = Points[Math.Max(0, k - 2)];
        var b = Points[Math.Min(Points.Count - 1, k + 2)];
        return b - a;
    }

    /// <summary>
    /// A corner is a run of samples turning the same way faster than 2.5 degrees per sample; runs
    /// less than 12 m apart join; 30 degrees or more counts.
    /// </summary>
    private void FindCorners()
    {
        if (Points.Count < 6) return;
        var runs = new List<Corner>();
        var start = -1; var total = 0f; var sign = 0;
        float lastEnd = -1e9f;
        for (var k = 2; k < Points.Count - 3; k++)
        {
            var d = P2.Turn(Heading(k), Heading(k + 1));
            var sg = d > 2.5f ? 1 : d < -2.5f ? -1 : 0;
            if (start >= 0 && (sg == 0 || sg != sign))
            {
                var run = new Corner { S = S[start], Angle = total, Where = Points[start] };
                if (runs.Count > 0 && Math.Sign(runs[runs.Count - 1].Angle) == sign && S[start] - lastEnd < 12f)
                {
                    var prev = runs[runs.Count - 1];
                    prev.Angle += total;
                    runs[runs.Count - 1] = prev;
                }
                else runs.Add(run);
                lastEnd = S[k];
                start = -1; total = 0f;
            }
            if (sg != 0 && start < 0) { start = k; sign = sg; total = 0f; }
            if (start >= 0) total += d;
        }
        foreach (var r in runs) if (Math.Abs(r.Angle) >= 30f) Corners.Add(r);
    }

    /// <summary>The sample nearest p, searched around a hint (a forward-moving index) when given.</summary>
    public int Nearest(P2 p, int hint, out float dist)
    {
        int lo = 0, hi = Points.Count - 1;
        if (hint >= 0) { lo = Math.Max(0, hint - 10); hi = Math.Min(Points.Count - 1, hint + 40); }
        var best = lo; var bd = float.MaxValue;
        for (var k = lo; k <= hi; k++)
        {
            var d = (Points[k] - p).Length;
            if (d < bd) { bd = d; best = k; }
        }
        dist = bd;
        return best;
    }

    /// <summary>The point s metres along.</summary>
    public P2 At(float s)
    {
        if (Points.Count == 0) return new P2(0, 0);
        if (s <= 0f) return Points[0];
        for (var k = 1; k < Points.Count; k++)
        {
            if (S[k] < s) continue;
            var t = (s - S[k - 1]) / Math.Max(1e-4f, S[k] - S[k - 1]);
            return Points[k - 1] + (Points[k] - Points[k - 1]) * t;
        }
        return Points[Points.Count - 1];
    }
}

/// <summary>A* over a RoadGrid: road cells cost 1 per metre, other ground OffRoadCost.</summary>
internal sealed class RoutePlanner
{
    public const float OffRoadCost = 8f;
    private readonly RoadGrid _g;
    private float[] _cost;
    private int[] _from;
    private byte[] _state;
    private readonly List<KeyValuePair<float, int>> _heap = new List<KeyValuePair<float, int>>();

    public RoutePlanner(RoadGrid g) { _g = g; }

    public Route Find(P2 from, P2 to)
    {
        var g = _g;
        if (!g.Cell2(from.X, from.Z, out var si, out var sj) || !g.Cell2(to.X, to.Z, out var ti, out var tj)) return null;
        var n = g.W * g.H;
        if (_cost == null || _cost.Length != n) { _cost = new float[n]; _from = new int[n]; _state = new byte[n]; }
        for (var k = 0; k < n; k++) { _cost[k] = float.MaxValue; _state[k] = 0; }
        _heap.Clear();
        int start = sj * g.W + si, goal = tj * g.W + ti;
        _cost[start] = 0f; _from[start] = -1;
        Push(H(si, sj, ti, tj), start);
        var found = false;
        while (_heap.Count > 0)
        {
            var u = Pop();
            if (_state[u] == 2) continue;
            _state[u] = 2;
            if (u == goal) { found = true; break; }
            int ui = u % g.W, uj = u / g.W;
            for (var dj = -1; dj <= 1; dj++)
                for (var di = -1; di <= 1; di++)
                {
                    if (di == 0 && dj == 0) continue;
                    int vi = ui + di, vj = uj + dj;
                    if (vi < 0 || vj < 0 || vi >= g.W || vj >= g.H) continue;
                    var v = vj * g.W + vi;
                    if (_state[v] == 2) continue;
                    var step = (di != 0 && dj != 0 ? 1.4142f : 1f) * g.Cell * (g.Road[v] ? 1f : OffRoadCost);
                    var c = _cost[u] + step;
                    if (c >= _cost[v]) continue;
                    _cost[v] = c; _from[v] = u;
                    Push(c + H(vi, vj, ti, tj), v);
                }
        }
        if (!found) return null;
        var cells = new List<int>();
        for (var k = goal; k >= 0; k = _from[k]) cells.Add(k);
        cells.Reverse();
        var raw = new List<P2> { from };
        for (var k = 1; k < cells.Count - 1; k++) raw.Add(g.Centre(cells[k]));
        raw.Add(to);
        var route = new Route(raw);
        var on = 0;
        foreach (var p in route.Points) if (g.Near(p.X, p.Z)) on++;
        route.OnRoad = route.Points.Count > 0 ? on / (float)route.Points.Count : 0f;
        return route;
    }

    // Weighted 1.2 for speed: the route found may be slightly longer than the best, never off the road for it.
    private float H(int i, int j, int ti, int tj)
    {
        float dx = i - ti, dz = j - tj;
        return (float)Math.Sqrt(dx * dx + dz * dz) * _g.Cell * 1.2f;
    }

    private void Push(float f, int v)
    {
        _heap.Add(new KeyValuePair<float, int>(f, v));
        var k = _heap.Count - 1;
        while (k > 0)
        {
            var p = (k - 1) / 2;
            if (_heap[p].Key <= _heap[k].Key) break;
            var t = _heap[p]; _heap[p] = _heap[k]; _heap[k] = t; k = p;
        }
    }

    private int Pop()
    {
        var top = _heap[0].Value;
        var last = _heap[_heap.Count - 1];
        _heap.RemoveAt(_heap.Count - 1);
        if (_heap.Count > 0)
        {
            _heap[0] = last;
            var k = 0;
            while (true)
            {
                int l = 2 * k + 1, r = l + 1, m = k;
                if (l < _heap.Count && _heap[l].Key < _heap[m].Key) m = l;
                if (r < _heap.Count && _heap[r].Key < _heap[m].Key) m = r;
                if (m == k) break;
                var t = _heap[m]; _heap[m] = _heap[k]; _heap[k] = t; k = m;
            }
        }
        return top;
    }
}
