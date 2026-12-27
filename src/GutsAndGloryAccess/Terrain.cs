using System.Collections.Generic;
using UnityEngine;

namespace GutsAndGloryAccess;

internal enum HazardKind { Moving, Explosive, Shooter, Blade, Laser }

/// <summary>
/// What is around the vehicle, from Unity physics queries, for the race cues. Run every 0.1 s.
/// - Edges: on each side, rays down at 1.5, 3, 4.5 and 6 m out (a little ahead at speed); an edge is
///   where there is no ground within 2.5 m below the vehicle's ground. A wall between the vehicle and
///   the point stops the search on that side.
/// - Drop ahead: rays down along the way the vehicle moves, out to 1.5 s of travel (6 to 45 m), each
///   compared with the ground found before it; the first that falls more than 3 m is the drop.
/// - Obstacle: a 0.6 m sphere swept along the velocity for 2.5 s of travel; a steep surface hit
///   (normal less than 50 degrees from horizontal) is an obstacle.
/// - Hazards: every 0.25 s, colliders within 35 m are sampled; one that moved faster than 2.5 m/s
///   or turned faster than 120 degrees a second since the last sample (and is not the player, a
///   pedestrian, or a checkpoint) is a hazard. The nearest one approaching counts.
/// - Known dangers count whether they move or not (found every 3 s by type): explosives
///   (ContactExplosive, TimedExplosive, GasMine, SeekerBomb), shooters (PrefabShooter, the
///   crossbow turrets; ProjectileSpawner, ArcShooter, clscannon), lasers (LaserTurret, LaserSpawner,
///   ReflectorTurret) and saw blades (CircularSawBlade).
/// The vehicle's own colliders (and its rider while seated) are skipped, as are triggers for terrain.
/// </summary>
internal static class Terrain
{
    public struct Side { public bool Found; public float Distance; }

    public static Side Left, Right;
    public static bool DropFound;
    public static float DropDistance, DropDepth, DropBearing;
    /// <summary>The ground rises at least 0.6 m before the drop: a ramp or a lip to jump from.</summary>
    public static bool DropIsRamp;
    public static bool ObstacleFound;
    public static float ObstacleTime, ObstacleBearing;
    public static string ObstacleName = "";
    public static bool HazardFound;
    public static float HazardDistance, HazardBearing, HazardClosing;
    public static string HazardName = "";
    public static HazardKind HazardKind;
    public static Vector3 HazardPoint;

    private struct Known { public Transform T; public HazardKind Kind; }
    private static readonly List<Known> _known = new List<Known>();
    private static float _nextKnown;
    public static float HeightAboveGround = -1f;
    public static float Speed;

    private const float DropBelow = 2.5f;
    private const float HazardRange = 35f;

    private static Transform _car;
    private static Rigidbody _body;
    private static readonly HashSet<Collider> _self = new HashSet<Collider>();
    private static readonly Dictionary<int, bool> _ignore = new Dictionary<int, bool>();
    private static readonly RaycastHit[] _hits = new RaycastHit[24];
    private static float _nextScan, _nextHazard;

    private struct Sample { public Vector3 Pos; public Quaternion Rot; public float Time; }
    private static readonly Dictionary<int, Sample> _samples = new Dictionary<int, Sample>();

    public static void Attach(GameObject vehicle)
    {
        _car = vehicle != null ? vehicle.transform : null;
        _body = vehicle != null ? vehicle.GetComponent<Rigidbody>() : null;
        _self.Clear();
        _samples.Clear();
        _ignore.Clear();
        _known.Clear();
        _nextKnown = 0f;
        Clear();
        if (vehicle == null) return;
        foreach (var c in vehicle.GetComponentsInChildren<Collider>(true)) _self.Add(c);
        foreach (var rd in vehicle.GetComponentsInChildren<RiderDismount>(true))
            if (rd.rider != null) foreach (var c in rd.rider.GetComponentsInChildren<Collider>(true)) _self.Add(c);
    }

    private static void Clear()
    {
        Left = Right = default(Side);
        DropFound = ObstacleFound = HazardFound = false;
        HeightAboveGround = -1f;
        Speed = 0f;
    }

    public static void Tick()
    {
        if (_car == null) return;
        var now = Time.unscaledTime;
        if (now >= _nextScan)
        {
            _nextScan = now + 0.1f;
            Scan();
        }
        if (now >= _nextHazard)
        {
            _nextHazard = now + 0.25f;
            Hazards(now);
        }
    }

    private static bool Skip(Collider c)
    {
        if (c == null || _self.Contains(c)) return true;
        bool skip;
        var id = c.GetInstanceID();
        if (_ignore.TryGetValue(id, out skip)) return skip;
        skip = c.GetComponentInParent<NPCAI>() != null || c.GetComponentInParent<NPCStatus>() != null ||
               c.GetComponentInParent<NPCDismemberPart>() != null || c.GetComponentInParent<Checkpoint>() != null ||
               (c.transform.root == _car.root);
        _ignore[id] = skip;
        return skip;
    }

    /// <summary>The nearest hit along a ray that is not the vehicle or a pedestrian.</summary>
    private static bool Ray(Vector3 from, Vector3 dir, float length, out RaycastHit hit)
    {
        var n = Physics.RaycastNonAlloc(from, dir, _hits, length, ~0, QueryTriggerInteraction.Ignore);
        hit = default(RaycastHit);
        var best = float.MaxValue;
        for (var i = 0; i < n; i++)
        {
            if (Skip(_hits[i].collider) || _hits[i].distance >= best) continue;
            best = _hits[i].distance;
            hit = _hits[i];
        }
        return best < float.MaxValue;
    }

    private static float Bearing(Vector3 fwd, Vector3 to)
    {
        var f = new Vector3(fwd.x, 0, fwd.z);
        var t = new Vector3(to.x, 0, to.z);
        if (f.sqrMagnitude < 1e-4f || t.sqrMagnitude < 1e-4f) return 0f;
        var a = Vector3.Angle(f, t);
        return Vector3.Cross(f, t).y < 0 ? -a : a;
    }

    private static void Scan()
    {
        var p = _car.position;
        var vel = _body != null ? _body.velocity : Vector3.zero;
        Speed = vel.magnitude;
        var fwd = new Vector3(_car.forward.x, 0, _car.forward.z).normalized;
        if (fwd.sqrMagnitude < 0.5f) fwd = Vector3.forward;
        var right = Vector3.Cross(Vector3.up, fwd);

        RaycastHit g;
        if (!Ray(p + Vector3.up * 0.5f, Vector3.down, 200f, out g)) { HeightAboveGround = -1f; Left = Right = default(Side); DropFound = false; }
        else
        {
            HeightAboveGround = g.distance - 0.5f;
            var ground = g.point.y;
            var ahead = fwd * Mathf.Clamp(Speed * 0.3f, 0f, 6f);
            Left = EdgeOn(p, ground, -right, ahead);
            Right = EdgeOn(p, ground, right, ahead);
            DropAhead(p, ground, vel, fwd);
        }
        ObstacleAhead(p, vel, fwd);
    }

    private static Side EdgeOn(Vector3 p, float ground, Vector3 side, Vector3 ahead)
    {
        var origin = new Vector3(p.x, ground + 1f, p.z);
        foreach (var d in new[] { 1.5f, 3f, 4.5f, 6f })
        {
            var q = origin + side * d + ahead;
            RaycastHit w;
            var toQ = q - origin;
            if (Ray(origin, toQ.normalized, toQ.magnitude, out w)) return default(Side); // wall first
            RaycastHit h;
            if (!Ray(q, Vector3.down, 1f + DropBelow, out h)) return new Side { Found = true, Distance = d };
        }
        return default(Side);
    }

    private static void DropAhead(Vector3 p, float ground, Vector3 vel, Vector3 fwd)
    {
        DropFound = false;
        if (Speed < 2f) return;
        var dir = new Vector3(vel.x, 0, vel.z).normalized;
        if (dir.sqrMagnitude < 0.5f) dir = fwd;
        var reach = Mathf.Clamp(Speed * 1.5f, 6f, 45f);
        // Compared with the highest ground on the way, so the end of a ramp counts: in the park the
        // jumps land only a metre or two below their lip.
        var last = ground;
        var peak = ground;
        for (var d = 2f; d <= reach; d += 2f)
        {
            var q = new Vector3(p.x, last + 4f, p.z) + dir * d;
            RaycastHit h;
            var found = Ray(q, Vector3.down, 4f + 60f, out h);
            var y = found ? h.point.y : last - 60f;
            if (peak - y > 1.5f)
            {
                DropFound = true;
                DropDistance = d;
                DropDepth = peak - y;
                DropIsRamp = peak - ground > 0.6f;
                DropBearing = Bearing(fwd, dir);
                return;
            }
            last = y;
            if (y > peak) peak = y;
        }
    }

    private static void ObstacleAhead(Vector3 p, Vector3 vel, Vector3 fwd)
    {
        ObstacleFound = false;
        if (Speed < 3f) return;
        var dir = vel.normalized;
        var n = Physics.SphereCastNonAlloc(p + Vector3.up * 0.8f, 0.6f, dir, _hits, Speed * 2.5f, ~0, QueryTriggerInteraction.Ignore);
        var best = float.MaxValue;
        for (var i = 0; i < n; i++)
        {
            var h = _hits[i];
            if (h.distance <= 0f || Skip(h.collider) || h.normal.y > 0.64f || h.distance >= best) continue;
            best = h.distance;
            ObstacleBearing = Bearing(fwd, h.point - p);
            ObstacleName = h.collider.name;
        }
        if (best < float.MaxValue) { ObstacleFound = true; ObstacleTime = best / Speed; }
    }

    private static void AddKnown<T>(HazardKind kind) where T : Component
    {
        foreach (var c in Object.FindObjectsOfType<T>()) if (c != null) _known.Add(new Known { T = c.transform, Kind = kind });
    }

    private static void FindKnown()
    {
        _known.Clear();
        AddKnown<ContactExplosive>(HazardKind.Explosive);
        AddKnown<TimedExplosive>(HazardKind.Explosive);
        AddKnown<GasMine>(HazardKind.Explosive);
        AddKnown<SeekerBomb>(HazardKind.Explosive);
        AddKnown<PrefabShooter>(HazardKind.Shooter);
        AddKnown<ProjectileSpawner>(HazardKind.Shooter);
        AddKnown<ArcShooter>(HazardKind.Shooter);
        AddKnown<clscannon>(HazardKind.Shooter);
        AddKnown<LaserTurret>(HazardKind.Laser);
        AddKnown<LaserSpawner>(HazardKind.Laser);
        AddKnown<ReflectorTurret>(HazardKind.Laser);
        AddKnown<CircularSawBlade>(HazardKind.Blade);
    }

    private static void Hazards(float now)
    {
        HazardFound = false;
        if (now >= _nextKnown) { _nextKnown = now + 3f; FindKnown(); }
        var p = _car.position;
        var fwd = _car.forward;
        var carVel = _body != null ? _body.velocity : Vector3.zero;
        var seen = new HashSet<int>();
        var best = float.MaxValue;
        foreach (var c in Physics.OverlapSphere(p, HazardRange, ~0, QueryTriggerInteraction.Collide))
        {
            if (Skip(c)) continue;
            var t = c.transform;
            var id = c.GetInstanceID();
            seen.Add(id);
            Sample last;
            var cur = new Sample { Pos = t.position, Rot = t.rotation, Time = now };
            if (!_samples.TryGetValue(id, out last)) { _samples[id] = cur; continue; }
            _samples[id] = cur;
            var dt = now - last.Time;
            if (dt <= 0.01f) continue;
            var move = (cur.Pos - last.Pos) / dt;
            var turn = Quaternion.Angle(last.Rot, cur.Rot) / dt;
            var size = c.bounds.extents.magnitude;
            if (size < 0.3f) continue;
            var moving = move.magnitude > 2.5f;
            var spinning = turn > 120f && size > 0.4f;
            if (!moving && !spinning) continue;
            var closest = c.ClosestPointOnBounds(p);
            var d = Vector3.Distance(closest, p);
            var toCar = (p - closest).normalized;
            var closing = Vector3.Dot(move - carVel, toCar);
            // Moving away and not spinning: no threat.
            if (!spinning && closing < 0f && d > 5f) continue;
            if (d >= best) continue;
            best = d;
            HazardDistance = d;
            HazardBearing = Bearing(fwd, closest - p);
            HazardClosing = Mathf.Max(0f, closing);
            HazardName = c.name;
            HazardKind = spinning && !moving ? HazardKind.Blade : HazardKind.Moving;
            HazardPoint = closest;
        }
        foreach (var k in _known)
        {
            if (k.T == null || !k.T.gameObject.activeInHierarchy) continue;
            var d = Vector3.Distance(k.T.position, p);
            if (d > HazardRange || d >= best) continue;
            best = d;
            HazardDistance = d;
            HazardBearing = Bearing(fwd, k.T.position - p);
            HazardClosing = 0f;
            HazardName = k.T.name;
            HazardKind = k.Kind;
            HazardPoint = k.T.position;
        }
        HazardFound = best < float.MaxValue;
        if (_samples.Count > 4000)
        {
            var stale = new List<int>();
            foreach (var k in _samples.Keys) if (!seen.Contains(k)) stale.Add(k);
            foreach (var k in stale) _samples.Remove(k);
        }
    }
}
