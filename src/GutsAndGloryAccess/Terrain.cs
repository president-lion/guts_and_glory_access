using System.Collections.Generic;
using UnityEngine;

namespace GutsAndGloryAccess;

internal enum HazardKind { Moving, Explosive, Shooter, Blade, Laser, Bolt }

/// <summary>
/// What is around the vehicle, from Unity physics queries, for the race cues. Run every 0.1 s.
/// - Edges: on each side, rays down from 0.5 to 6 m out (a little ahead at speed, following the slope);
///   an edge is ground missing 0.8 to 2.5 m below (see EdgeOn). A wall first stops the search on that side.
/// - Narrow: a plank or narrow ramp rising ahead (see NarrowAhead).
/// - Saws: the next spinning saw mill on your line and how far its nearest blade is from it (see Saws).
/// - Drop ahead: rays down along the way the vehicle moves, out to 1.5 s of travel (6 to 45 m), each
///   compared with the ground found before it; the first that falls more than 3 m is the drop.
/// - Obstacle: a 0.6 m sphere swept along the velocity for 2.5 s of travel; a steep surface hit
///   (normal less than 50 degrees from horizontal) is an obstacle.
/// - Hazards: every 0.25 s, colliders within 35 m are sampled; one that moved faster than 2.5 m/s
///   or turned faster than 120 degrees a second since the last sample (and is not the player, a
///   pedestrian, or a checkpoint) is a hazard. The nearest one approaching counts.
/// - Bolts: shots of PrefabShooter turrets, followed from the moment they are fired (see ShotsAndBolts).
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
    /// <summary>The nearest of one kind of danger.</summary>
    public struct Threat
    {
        public bool Found;
        public float Distance, Bearing, Closing;
        public Vector3 Point;
        public string Name;
        public HazardKind Kind;
    }

    /// <summary>Moving or spinning things (not bolts), bolts in flight, turrets and lasers, explosives.</summary>
    public static Threat Mover, Bolt, Turret, Bomb;
    /// <summary>The nearest of all four, for the H key.</summary>
    public static Threat Nearest;
    /// <summary>
    /// The spinning saw that matters next: of the saw mills whose pivot (the root object) is ahead
    /// within 25 m and within 6 m of your line, the nearest; of its blades, the one closest to your
    /// line. Lateral is that blade's distance from the line (right positive). Read every frame.
    /// </summary>
    public struct SawInfo { public bool Found; public float Distance, Lateral, Bearing; public string Name; public Vector3 Point; }
    public static SawInfo Saw;

    /// <summary>A raised surface ahead narrower than 4.5 m (a plank, a narrow ramp): where it starts and how wide it is.</summary>
    public struct NarrowInfo { public bool Found; public float Distance, Width, Offset, Rise; public int Id; }
    public static NarrowInfo Narrow;

    /// <summary>Counts shots by turrets within TurretRange; the cues play a zap when it goes up.</summary>
    public static int Shots;

    private const float BoltRange = 30f, TurretRange = 40f, BombRange = 30f;

    private struct Known { public Transform T; public HazardKind Kind; }
    private static readonly List<Known> _known = new List<Known>();
    private static readonly Dictionary<PrefabShooter, float> _shooters = new Dictionary<PrefabShooter, float>();
    private static readonly List<Rigidbody> _bolts = new List<Rigidbody>();
    private static readonly HashSet<Collider> _boltColliders = new HashSet<Collider>();
    private static readonly List<CircularSawBlade> _saws = new List<CircularSawBlade>();
    private static readonly HashSet<Transform> _sawRoots = new HashSet<Transform>();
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
        _shooters.Clear();
        _bolts.Clear();
        _boltColliders.Clear();
        _saws.Clear();
        _sawRoots.Clear();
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
        DropFound = ObstacleFound = false;
        Mover = Bolt = Turret = Bomb = Nearest = default(Threat);
        Saw = default(SawInfo);
        Narrow = default(NarrowInfo);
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
        Saws();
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
            if (Skip(_hits[i].collider) || _boltColliders.Contains(_hits[i].collider) || _hits[i].distance >= best) continue;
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
            NarrowAhead(p, ground, vel, fwd);
        }
        ObstacleAhead(p, vel, fwd);
        ShotsAndBolts(p, vel, fwd);
    }

    private static readonly float[] EdgeSteps = { 0.5f, 1f, 1.5f, 2.25f, 3f, 4.5f, 6f };

    /// <summary>
    /// Probes start from the ground at the look-ahead point (found first, so a slope or a plank
    /// rising ahead is followed) and step out sideways. An edge is ground missing more than
    /// max(0.8, min(0.7 d, 2.5)) m below: a 2.5 m plank shows from its first metre up, while a
    /// hillside sloping away gently does not.
    /// </summary>
    private static Side EdgeOn(Vector3 p, float ground, Vector3 side, Vector3 ahead)
    {
        var baseY = ground;
        RaycastHit c;
        if (ahead.sqrMagnitude > 0.01f && Ray(new Vector3(p.x, ground + 4f, p.z) + ahead, Vector3.down, 10f, out c)) baseY = c.point.y;
        var origin = new Vector3(p.x, baseY + 1f, p.z) + ahead;
        foreach (var d in EdgeSteps)
        {
            var q = origin + side * d;
            RaycastHit w;
            var toQ = q - origin;
            if (Ray(origin, toQ.normalized, toQ.magnitude, out w)) return default(Side); // wall first
            var drop = Mathf.Max(0.8f, Mathf.Min(0.7f * d, DropBelow));
            RaycastHit h;
            if (!Ray(q, Vector3.down, 1f + drop, out h)) return new Side { Found = true, Distance = d };
        }
        return default(Side);
    }

    /// <summary>
    /// Along the way ahead (3 s of travel, 10 to 40 m), the first ground more than 0.8 m above the
    /// vehicle's, reached by a slope no steeper than 0.6 m a metre: how wide it is there (rays down every 0.25 m out to 3 m each side, until the
    /// surface falls away more than 0.8 m). Narrower than 4.5 m counts.
    /// </summary>
    private static void NarrowAhead(Vector3 p, float ground, Vector3 vel, Vector3 fwd)
    {
        Narrow = default(NarrowInfo);
        var dir = Speed > 2f ? new Vector3(vel.x, 0, vel.z).normalized : fwd;
        if (dir.sqrMagnitude < 0.5f) return;
        var right = Vector3.Cross(Vector3.up, dir);
        var reach = Mathf.Clamp(Speed * 3f, 10f, 40f);
        var last = ground;
        for (var d = 2f; d <= reach; d += 1f)
        {
            var q = new Vector3(p.x, last + 4f, p.z) + dir * d;
            RaycastHit h;
            if (!Ray(q, Vector3.down, 12f, out h)) return;
            var y = h.point.y;
            // A step of more than 0.6 m in a metre is a table, a post or a wall, not a way up.
            if (y - last > 0.6f) return;
            if (y - ground > 0.8f)
            {
                var l = Extent(h.point, -right);
                var r = Extent(h.point, right);
                if (l + r < 4.5f)
                    Narrow = new NarrowInfo { Found = true, Distance = d, Width = l + r, Offset = (r - l) / 2f, Rise = y - ground, Id = h.collider.GetInstanceID() };
                return;
            }
            last = y;
        }
    }

    private static float Extent(Vector3 top, Vector3 side)
    {
        for (var s = 0.25f; s <= 3f; s += 0.25f)
        {
            RaycastHit h;
            if (!Ray(top + Vector3.up + side * s, Vector3.down, 1.8f, out h)) return s;
        }
        return 3f;
    }

    private static void Saws()
    {
        Saw = default(SawInfo);
        if (_saws.Count == 0) return;
        var p = _car.position;
        var vel = _body != null ? _body.velocity : Vector3.zero;
        var dir = new Vector3(vel.x, 0, vel.z);
        if (dir.sqrMagnitude < 1f) dir = new Vector3(_car.forward.x, 0, _car.forward.z);
        if (dir.sqrMagnitude < 1e-4f) return;
        dir.Normalize();
        var right = Vector3.Cross(Vector3.up, dir);
        Transform mill = null;
        var bestAhead = float.MaxValue;
        foreach (var root in _sawRoots)
        {
            if (root == null) continue;
            var rel = root.position - p;
            var a = Vector3.Dot(rel, dir);
            var l = Vector3.Dot(rel, right);
            if (a < -2f || a > 25f || Mathf.Abs(l) > 6f || a >= bestAhead) continue;
            bestAhead = a;
            mill = root;
        }
        if (mill == null) return;
        var best = float.MaxValue;
        foreach (var s in _saws)
        {
            if (s == null || s.transform.root != mill || !s.gameObject.activeInHierarchy) continue;
            var rel = s.transform.position - p;
            var l = Vector3.Dot(rel, right);
            if (Mathf.Abs(l) >= best) continue;
            best = Mathf.Abs(l);
            var flat = new Vector3(rel.x, 0, rel.z);
            Saw = new SawInfo { Found = true, Distance = flat.magnitude, Lateral = l, Bearing = Bearing(new Vector3(_car.forward.x, 0, _car.forward.z), flat), Name = mill.name, Point = s.transform.position };
        }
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
        _saws.Clear();
        _sawRoots.Clear();
        foreach (var s in Object.FindObjectsOfType<CircularSawBlade>())
        {
            if (s == null || s.isProjectile) continue;
            _saws.Add(s);
            _sawRoots.Add(s.transform.root);
        }
        foreach (var ps in Object.FindObjectsOfType<PrefabShooter>())
            if (ps != null && !_shooters.ContainsKey(ps)) _shooters[ps] = ps.m_lastShot;
    }

    /// <summary>
    /// Every 0.1 s. PrefabShooter.Fire instantiates m_bulletPrefab ("name(Clone)") and sets m_lastShot;
    /// when m_lastShot changes, the new clones are found and followed until they are destroyed
    /// (after m_bulletLifetime). The nearest bolt within 30 m is Bolt.
    /// </summary>
    private static void ShotsAndBolts(Vector3 p, Vector3 carVel, Vector3 fwd)
    {
        var fired = false;
        var names = new HashSet<string>();
        var keys = new List<PrefabShooter>(_shooters.Keys);
        foreach (var ps in keys)
        {
            if (ps == null) { _shooters.Remove(ps); continue; }
            if (ps.m_lastShot == _shooters[ps]) continue;
            _shooters[ps] = ps.m_lastShot;
            fired = true;
            if (ps.m_bulletPrefab != null) names.Add(ps.m_bulletPrefab.name + "(Clone)");
            if (Vector3.Distance(ps.transform.position, p) <= TurretRange) Shots++;
        }
        if (fired && names.Count > 0)
            foreach (var rb in Object.FindObjectsOfType<Rigidbody>())
                if (rb != null && names.Contains(rb.name) && !_bolts.Contains(rb))
                {
                    _bolts.Add(rb);
                    foreach (var c in rb.GetComponentsInChildren<Collider>(true)) _boltColliders.Add(c);
                }

        Bolt = default(Threat);
        var best = float.MaxValue;
        for (var i = _bolts.Count - 1; i >= 0; i--)
        {
            var rb = _bolts[i];
            if (rb == null) { _bolts.RemoveAt(i); continue; }
            var to = p - rb.position;
            var d = to.magnitude;
            if (d > BoltRange || d >= best) continue;
            // Stuck in something (ImpaleProjectile moves a bolt to layer 13 once it sticks in the
            // rider) or riding along with the vehicle: not a threat any more.
            if (rb.gameObject.layer == 13 || rb.velocity.magnitude < 5f || (rb.velocity - carVel).magnitude < 5f) continue;
            var closing = Vector3.Dot(rb.velocity - carVel, to.normalized);
            if (closing < 0f && d > 4f) continue; // flying away
            best = d;
            Bolt = new Threat { Found = true, Distance = d, Bearing = Bearing(fwd, -to), Closing = Mathf.Max(0f, closing), Point = rb.position, Name = rb.name, Kind = HazardKind.Bolt };
        }
        if (_bolts.Count == 0) _boltColliders.Clear();
        Pick();
    }

    private static void Pick()
    {
        Nearest = default(Threat);
        foreach (var t in new[] { Bolt, Mover, Turret, Bomb })
            if (t.Found && (!Nearest.Found || t.Distance < Nearest.Distance)) Nearest = t;
        if (Saw.Found && (!Nearest.Found || Saw.Distance < Nearest.Distance))
            Nearest = new Threat { Found = true, Distance = Saw.Distance, Bearing = Saw.Bearing, Point = Saw.Point, Name = Saw.Name, Kind = HazardKind.Blade };
    }

    private static void Hazards(float now)
    {
        if (now >= _nextKnown) { _nextKnown = now + 3f; FindKnown(); }
        var p = _car.position;
        var fwd = _car.forward;
        var carVel = _body != null ? _body.velocity : Vector3.zero;
        var seen = new HashSet<int>();
        var mover = default(Threat);
        foreach (var c in Physics.OverlapSphere(p, HazardRange, ~0, QueryTriggerInteraction.Collide))
        {
            if (Skip(c) || _boltColliders.Contains(c) || _sawRoots.Contains(c.transform.root)) continue;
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
            if (mover.Found && d >= mover.Distance) continue;
            mover = new Threat { Found = true, Distance = d, Bearing = Bearing(fwd, closest - p), Closing = Mathf.Max(0f, closing), Point = closest, Name = c.name, Kind = spinning && !moving ? HazardKind.Blade : HazardKind.Moving };
        }
        var turret = default(Threat);
        var bomb = default(Threat);
        foreach (var k in _known)
        {
            if (k.T == null || !k.T.gameObject.activeInHierarchy) continue;
            var d = Vector3.Distance(k.T.position, p);
            var th = new Threat { Found = true, Distance = d, Bearing = Bearing(fwd, k.T.position - p), Point = k.T.position, Name = k.T.name, Kind = k.Kind };
            if (k.Kind == HazardKind.Explosive) { if (d <= BombRange && (!bomb.Found || d < bomb.Distance)) bomb = th; }
            else if (k.Kind == HazardKind.Shooter || k.Kind == HazardKind.Laser) { if (d <= TurretRange && (!turret.Found || d < turret.Distance)) turret = th; }
            else if (d <= HazardRange && (!mover.Found || d < mover.Distance)) mover = th;
        }
        Mover = mover; Turret = turret; Bomb = bomb;
        Pick();
        if (_samples.Count > 4000)
        {
            var stale = new List<int>();
            foreach (var k in _samples.Keys) if (!seen.Contains(k)) stale.Add(k);
            foreach (var k in stale) _samples.Remove(k);
        }
    }
}
