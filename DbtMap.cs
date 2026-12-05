using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace DeadByTubbies;

internal sealed class DbtLayout
{
    internal Vector3 SurvivorStart;
    internal Vector3 KillerStart;
    internal readonly List<Vector3> Generators = new();
    internal readonly List<Vector3> Hooks = new();
    internal readonly List<Vector3> Hatches = new();
    internal readonly List<(Vector3 Position, float Yaw)> Gates = new();
    internal readonly List<(Vector3 Position, float Yaw, float Length)> Pallets = new();
    internal readonly List<(Vector3 Position, float Yaw)> Lockers = new();
}

internal static class DbtMap
{
    private static readonly string[] SpawnTags = { "TeamASpawn", "TeamBSpawn" };
    private const string CustardTag = "custardPos";
    private const int Solid = ~((1 << 1) | (1 << 2) | (1 << 4) | (1 << 5) | (1 << 8) | (1 << 9) | (1 << 10) | (1 << 11) | (1 << 12) | (1 << 13) | (1 << 14));
    private const int Player = 1 << 11;
    private const float ScanBudget = 0.008f;
    private const float GateLevel = 3f;
    private const float PalletFacing = -0.7f;
    private const float PalletTolerance = 0.5f;
    private const float Grid = 1.5f;
    private const float GateDepth = 0.35f;
    private const float GateHalf = 2.7f;
    private const float GateClear = 8f;
    private const float PalletMin = 1.8f;
    private const float PalletMax = 3.2f;
    private const float PalletSpacing = 12f;
    private const float LockerHalf = 0.55f;
    private const float LockerDepth = 0.55f;
    private const float LockerSpacing = 8f;

    private static string _scene;
    private static List<(Vector3 Position, float Yaw)> _gateSites = new();
    private static List<(Vector3 Position, float Yaw, float Length)> _palletSites = new();
    private static List<(Vector3 Position, float Yaw)> _lockerSites = new();
    private static List<Vector3> _anchors = new();
    private static Vector3? _hub;
    private static bool _paths = true;
    private static readonly List<(Vector3 Position, float Yaw, bool Edge)> Walls = new();
    private static readonly HashSet<int> Edges = new();
    private static readonly List<BoxCollider> Barriers = new();
    private static readonly List<Vector2> Columns = new();
    private static int _column;
    private static float _ground;
    private static float _top;
    private static bool _scanned;

    internal static bool Ready => _scanned && _scene == SceneManager.GetActiveScene().name && Tagged(SpawnTags).Count > 0;

    internal static void Prepare()
    {
        if (_scanned && _scene == SceneManager.GetActiveScene().name)
        {
            return;
        }

        List<Vector3> spawns = Tagged(SpawnTags);
        if (spawns.Count > 0)
        {
            Scan(Anchors(spawns), spawns, ScanBudget);
        }
    }

    private static List<Vector3> Anchors(List<Vector3> spawns)
    {
        var candidates = new List<Vector3>();
        foreach (Vector3 point in Tagged(CustardTag).Concat(spawns))
        {
            Vector3 snapped = Snap(point, 3f, out Vector3 found) ? found : point;
            if (candidates.All(other => Vector3.Distance(other, snapped) > 3f))
            {
                candidates.Add(snapped);
            }
        }

        if (candidates.Count == 0)
        {
            candidates.Add(Vector3.zero);
        }

        return candidates;
    }

    internal static DbtLayout Build(int generators, int hooks, int pallets, int lockers, System.Random random)
    {
        List<Vector3> spawns = Tagged(SpawnTags);
        List<Vector3> candidates = Anchors(spawns);
        Scan(candidates, spawns, float.MaxValue);
        List<Vector3> reachable = candidates.Where(Reachable).ToList();
        if (reachable.Count > 0)
        {
            candidates = reachable;
        }

        int wanted = generators + hooks + 4;
        for (int attempt = 0; candidates.Count < wanted && attempt < wanted * 30; attempt++)
        {
            Vector3 around = candidates[random.Next(candidates.Count)];
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            float distance = 6f + (float)random.NextDouble() * 18f;
            Vector3 probe = around + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
            if (Snap(probe, 4f, out Vector3 snapped) && candidates.All(other => Vector3.Distance(other, snapped) > 3f) && Reachable(snapped) && Inside(snapped))
            {
                candidates.Add(snapped);
            }
        }

        var layout = new DbtLayout();
        layout.SurvivorStart = spawns.Count > 0 ? Snapped(spawns[random.Next(spawns.Count)]) : candidates[random.Next(candidates.Count)];
        layout.KillerStart = candidates.OrderByDescending(point => Vector3.Distance(point, layout.SurvivorStart)).First();

        Vector3 center = candidates.Aggregate(Vector3.zero, (sum, point) => sum + point) / candidates.Count;
        var pool = new List<Vector3>(candidates);
        PickGates(layout, pool, center, random);

        var taken = new List<Vector3> { layout.SurvivorStart, layout.KillerStart };
        taken.AddRange(layout.Gates.Select(gate => gate.Position));
        pool.RemoveAll(point => layout.Gates.Any(gate => Vector3.Distance(gate.Position, point) < 6f));
        Spread(pool, taken, layout.Generators, generators, random);
        Spread(pool, taken, layout.Hooks, hooks, random);
        Spread(pool, taken, layout.Hatches, 3, random);
        PickPallets(layout, taken, pallets, random);
        PickLockers(layout, taken, lockers, random);
        return layout;
    }

    private static void PickLockers(DbtLayout layout, List<Vector3> taken, int count, System.Random random)
    {
        var pallets = layout.Pallets.Select(pallet => pallet.Position + Quaternion.Euler(0f, pallet.Yaw, 0f) * Vector3.forward * (pallet.Length * 0.5f)).ToList();
        foreach (var site in _lockerSites.OrderBy(_ => random.Next()))
        {
            if (layout.Lockers.Count >= count)
            {
                break;
            }

            if (taken.Any(point => Vector3.Distance(point, site.Position) < 3.5f) || pallets.Any(point => Vector3.Distance(point, site.Position) < 3.5f) ||
                layout.Gates.Any(gate => Vector3.Distance(gate.Position, site.Position) < 6f) ||
                layout.Lockers.Any(other => Vector3.Distance(other.Position, site.Position) < LockerSpacing))
            {
                continue;
            }

            layout.Lockers.Add(site);
        }
    }

    private static (Vector3 Position, float Yaw)? LockerSite(Vector3 point)
    {
        Vector3 origin = point + Vector3.up;
        for (int step = 0; step < 8; step++)
        {
            Vector3 direction = Quaternion.Euler(0f, step * 45f, 0f) * Vector3.forward;
            if (!Cast(origin, direction, 1.6f, out RaycastHit wall))
            {
                continue;
            }

            Vector3 normal = Flat(wall.normal);
            if (normal.sqrMagnitude < 0.8f)
            {
                continue;
            }

            normal.Normalize();
            Vector3 tangent = Vector3.Cross(Vector3.up, normal);
            Vector3 face = new(wall.point.x, point.y, wall.point.z);
            bool flat = true;
            foreach (float height in new[] { 0.3f, 1.2f, 2.3f })
            {
                foreach (float offset in new[] { -LockerHalf, 0f, LockerHalf })
                {
                    Vector3 start = face + Vector3.up * height + normal * 0.6f + tangent * offset;
                    if (!Cast(start, -normal, 1f, out RaycastHit other) || Mathf.Abs(other.distance - 0.6f) > 0.12f ||
                        Vector3.Dot(Flat(other.normal).normalized, normal) < 0.95f)
                    {
                        flat = false;
                        break;
                    }
                }

                if (!flat)
                {
                    break;
                }
            }

            if (!flat)
            {
                continue;
            }

            Vector3 site = face + normal * LockerDepth;
            Vector3 middle = site + Vector3.up;
            if (Cast(middle, normal, 1.6f, out _) || Cast(middle, tangent, LockerHalf, out _) || Cast(middle, -tangent, LockerHalf, out _) ||
                Physics.Raycast(site + Vector3.up * 0.2f, Vector3.up, 2.9f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                !NavMesh.SamplePosition(site + normal * 1.1f, out NavMeshHit front, 0.6f, NavMesh.AllAreas) || Mathf.Abs(front.position.y - point.y) > 0.4f ||
                !Inside(point))
            {
                continue;
            }

            return (site, Yaw(normal));
        }

        return null;
    }

    private static void PickGates(DbtLayout layout, List<Vector3> pool, Vector3 center, System.Random random)
    {
        if (_gateSites.Count >= 2)
        {
            var first = _gateSites[random.Next(_gateSites.Count)];
            float farthest = _gateSites.Max(site => Flat(site.Position - first.Position).magnitude);
            var far = _gateSites.Where(site => Flat(site.Position - first.Position).magnitude >= farthest * 0.6f).ToList();
            var second = far[random.Next(far.Count)];
            layout.Gates.Add(first);
            layout.Gates.Add(second);
            return;
        }

        Vector3 gateA = pool.OrderByDescending(point => Flat(point - center).sqrMagnitude).First();
        pool.Remove(gateA);
        Vector3 gateB = pool.Count > 0 ? pool.OrderByDescending(point => Vector3.Distance(point, gateA)).First() : gateA;
        pool.Remove(gateB);
        layout.Gates.Add((gateA, Yaw(center - gateA)));
        layout.Gates.Add((gateB, Yaw(center - gateB)));
    }

    private static void PickPallets(DbtLayout layout, List<Vector3> taken, int count, System.Random random)
    {
        foreach (var site in _palletSites.OrderBy(_ => random.Next()))
        {
            if (layout.Pallets.Count >= count)
            {
                break;
            }

            Vector3 middle = site.Position + Quaternion.Euler(0f, site.Yaw, 0f) * Vector3.forward * (site.Length * 0.5f);
            if (taken.Any(point => Vector3.Distance(point, middle) < 5f) ||
                layout.Pallets.Any(other => Vector3.Distance(other.Position, site.Position) < PalletSpacing))
            {
                continue;
            }

            layout.Pallets.Add(site);
        }
    }

    private static void Scan(List<Vector3> anchors, List<Vector3> spawns, float budget)
    {
        string scene = SceneManager.GetActiveScene().name;
        if (_scene != scene)
        {
            Begin(scene, anchors, spawns);
        }

        if (_scanned)
        {
            return;
        }

        float until = Time.realtimeSinceStartup + budget;
        while (_column < Columns.Count)
        {
            Column(Columns[_column++]);
            if (Time.realtimeSinceStartup >= until)
            {
                return;
            }
        }

        Finish(scene);
    }

    private static void Begin(string scene, List<Vector3> anchors, List<Vector3> spawns)
    {
        _scene = scene;
        _scanned = false;
        _anchors = anchors;
        _gateSites = new List<(Vector3, float)>();
        _palletSites = new List<(Vector3, float, float)>();
        _lockerSites = new List<(Vector3, float)>();
        Walls.Clear();
        Edges.Clear();
        Barriers.Clear();
        foreach (Collider collider in UnityEngine.Object.FindObjectsOfType<Collider>())
        {
            if (collider && collider.enabled && !collider.isTrigger && Edge(collider))
            {
                Edges.Add(collider.GetInstanceID());
                if (collider.TryCast<BoxCollider>() is { } box)
                {
                    Barriers.Add(box);
                }
            }
        }

        _hub = Hub(spawns.Count > 0 ? spawns : anchors, anchors);
        Vector3 low = anchors.Aggregate(Vector3.Min) - new Vector3(15f, 0f, 15f);
        Vector3 high = anchors.Aggregate(Vector3.Max) + new Vector3(15f, 0f, 15f);
        List<float> levels = (spawns.Count > 0 ? spawns : anchors).Select(point => point.y).OrderBy(y => y).ToList();
        _ground = levels[levels.Count / 2] + 1f;
        _top = high.y + 60f;
        Columns.Clear();
        _column = 0;
        for (float x = low.x; x <= high.x; x += Grid)
        {
            for (float z = low.z; z <= high.z; z += Grid)
            {
                Columns.Add(new Vector2(x, z));
            }
        }
    }

    private static void Column(Vector2 column)
    {
        var floors = new List<Vector3>();
        if (Floor(new Vector3(column.x, _ground, column.y), 2.5f, column) is { } level)
        {
            floors.Add(level);
        }

        foreach (RaycastHit hit in Physics.RaycastAll(new Vector3(column.x, _top, column.y), Vector3.down, _top - _ground + 80f, Solid, QueryTriggerInteraction.Ignore))
        {
            if (Floor(hit.point, 0.6f, column) is { } floor && floors.All(other => Mathf.Abs(other.y - floor.y) > 0.5f))
            {
                floors.Add(floor);
            }
        }

        foreach (Vector3 point in floors)
        {
            if (GateSite(point) is { } wall && Walls.All(other => Vector3.Distance(other.Position, wall.Position) > GateHalf * 2.5f))
            {
                Walls.Add(wall);
            }

            if (PalletSite(point) is { } pallet && _palletSites.All(other => Vector3.Distance(other.Position, pallet.Position) > 4f))
            {
                _palletSites.Add(pallet);
            }

            if (LockerSite(point) is { } locker && _lockerSites.All(other => Vector3.Distance(other.Position, locker.Position) > 2f))
            {
                _lockerSites.Add(locker);
            }
        }
    }

    private static Vector3? Floor(Vector3 probe, float range, Vector2 column)
    {
        if (!NavMesh.SamplePosition(probe, out NavMeshHit hit, range, NavMesh.AllAreas) ||
            Mathf.Abs(hit.position.x - column.x) > Grid * 0.5f || Mathf.Abs(hit.position.z - column.y) > Grid * 0.5f)
        {
            return null;
        }

        return hit.position;
    }

    private static void Finish(string scene)
    {
        _scanned = true;
        List<Vector3> anchors = _anchors;
        int before = Walls.Count + _palletSites.Count + _lockerSites.Count;
        Walls.RemoveAll(wall => !Reachable(wall.Position + Normal(wall.Yaw) * 3f));
        _palletSites.RemoveAll(site => !Reachable(site.Position));
        _lockerSites.RemoveAll(site => !Reachable(site.Position + Normal(site.Yaw) * 1.1f));
        int unreachable = before - Walls.Count - _palletSites.Count - _lockerSites.Count;
        List<(Vector3 Position, float Yaw, bool Edge)> walls = Walls.Where(wall => Mathf.Abs(wall.Position.y + 1f - _ground) <= GateLevel).ToList();
        List<(Vector3 Position, float Yaw, bool Edge)> edges = walls.Where(wall => wall.Edge).ToList();
        if (edges.Count < 2)
        {
            edges = Walls.Where(wall => wall.Edge).ToList();
        }

        if (walls.Count < 2)
        {
            walls = Walls.ToList();
        }

        string source = "map boundary";
        if (edges.Count < 2)
        {
            Vector3 middle = anchors.Aggregate(Vector3.zero, (sum, point) => sum + point) / anchors.Count;
            var facing = walls.Select(wall => (Wall: wall, Outer: Vector3.Dot(Flat(wall.Position - middle), -Normal(wall.Yaw))))
                .Where(item => Vector3.Dot(Normal(item.Wall.Yaw), Flat(middle - item.Wall.Position)) > 0f).ToList();
            float outermost = facing.Count > 0 ? facing.Max(item => item.Outer) : 0f;
            edges = facing.Where(item => item.Outer >= outermost * 0.7f).Select(item => item.Wall).ToList();
            source = "outermost walls";
        }

        _gateSites = edges.Select(wall => (wall.Position, wall.Yaw)).ToList();
        MelonLoader.MelonLogger.Msg("Dead By Tubbies map scan (" + scene + "): " + _gateSites.Count + " gate sites from " + source + ", " +
            _palletSites.Count + " pallet sites, " + _lockerSites.Count + " locker sites, " + unreachable + " unreachable sites dropped" +
            (_hub == null ? ", path check off" : ""));
    }

    private static (Vector3 Position, float Yaw, bool Edge)? GateSite(Vector3 point)
    {
        Vector3 origin = point + Vector3.up * 1.2f;
        for (int step = 0; step < 8; step++)
        {
            Vector3 direction = Quaternion.Euler(0f, step * 45f, 0f) * Vector3.forward;
            if (!Wall(origin, direction, 3.5f, out RaycastHit wall))
            {
                continue;
            }

            Vector3 normal = Flat(wall.normal);
            if (normal.sqrMagnitude < 0.8f)
            {
                continue;
            }

            normal.Normalize();
            Vector3 front = wall.point;
            Vector3 tangent = Vector3.Cross(Vector3.up, normal);
            bool flat = true;
            foreach (float offset in new[] { -GateHalf, -GateHalf * 0.5f, GateHalf * 0.5f, GateHalf })
            {
                Vector3 start = new Vector3(front.x, origin.y, front.z) + normal * 1f + tangent * offset;
                if (!Wall(start, -normal, 2f, out RaycastHit other) || Mathf.Abs(other.distance - 1f) > 0.3f ||
                    Vector3.Dot(Flat(other.normal).normalized, normal) < 0.97f)
                {
                    flat = false;
                    break;
                }
            }

            Vector3 top = new Vector3(front.x, point.y + 1.9f, front.z) + normal;
            if (!flat || !Wall(top, -normal, 2f, out RaycastHit upper) || Mathf.Abs(upper.distance - 1f) > 0.4f)
            {
                continue;
            }

            Vector3 inside = new Vector3(front.x, point.y, front.z) + normal * 3f;
            Vector3 face = new Vector3(front.x, origin.y, front.z) + normal * 0.2f;
            if (!NavMesh.SamplePosition(inside, out NavMeshHit room, 1.5f, NavMesh.AllAreas) || Mathf.Abs(room.position.y - point.y) > 0.6f ||
                Boundary(face, normal, 12f) || !Inside(point + normal) || !Open(face, normal, tangent))
            {
                continue;
            }

            Vector3 site = new Vector3(front.x, point.y, front.z) + normal * GateDepth;
            return (site, Yaw(normal), Boundary(face, -normal, 12f));
        }

        return null;
    }

    private static bool Open(Vector3 face, Vector3 normal, Vector3 tangent)
    {
        foreach (float offset in new[] { -GateHalf, 0f, GateHalf })
        {
            if (Cast(face + tangent * offset, normal, GateClear, out _))
            {
                return false;
            }
        }

        return true;
    }

    private static (Vector3 Position, float Yaw, float Length)? PalletSite(Vector3 point)
    {
        Vector3 origin = point + Vector3.up;
        float best = float.MaxValue;
        Vector3 axis = Vector3.zero;
        RaycastHit nearA = default, nearB = default;
        for (int step = 0; step < 16; step++)
        {
            Vector3 direction = Quaternion.Euler(0f, step * 11.25f, 0f) * Vector3.forward;
            if (!Cast(origin, direction, PalletMax, out RaycastHit b) || !Cast(origin, -direction, PalletMax, out RaycastHit a))
            {
                continue;
            }

            float width = a.distance + b.distance;
            if (width < best)
            {
                best = width;
                axis = direction;
                nearA = a;
                nearB = b;
            }
        }

        if (best < PalletMin || best > PalletMax)
        {
            return null;
        }

        Vector3 normalA = Flat(nearA.normal);
        Vector3 normalB = Flat(nearB.normal);
        if (normalA.sqrMagnitude < 0.5f || normalB.sqrMagnitude < 0.5f || Vector3.Dot(normalA.normalized, normalB.normalized) > PalletFacing)
        {
            return null;
        }

        axis = (normalA.normalized - normalB.normalized).normalized;
        if (!Cast(origin, axis, PalletMax, out RaycastHit sideB) || !Cast(origin, -axis, PalletMax, out RaycastHit sideA))
        {
            return null;
        }

        float gap = sideA.distance + sideB.distance;
        if (gap < PalletMin || gap > PalletMax)
        {
            return null;
        }

        Vector3 across = Vector3.Cross(Vector3.up, axis);
        foreach (Vector3 shift in new[] { across * 0.5f, -across * 0.5f, Vector3.up * -0.5f, Vector3.up * 0.5f })
        {
            if (!Cast(origin + shift, axis, PalletMax + PalletTolerance, out RaycastHit b) || !Cast(origin + shift, -axis, PalletMax + PalletTolerance, out RaycastHit a) ||
                Mathf.Abs(a.distance - sideA.distance) > PalletTolerance || Mathf.Abs(b.distance - sideB.distance) > PalletTolerance)
            {
                return null;
            }
        }

        foreach (Vector3 lane in new[] { across, -across })
        {
            if (Cast(origin, lane, 3f, out _) || !NavMesh.SamplePosition(point + lane * 2.5f, out NavMeshHit open, 1f, NavMesh.AllAreas) ||
                Mathf.Abs(open.position.y - point.y) > 0.5f)
            {
                return null;
            }
        }

        int corridor = 0;
        foreach (Vector3 lane in new[] { across * 2.4f, -across * 2.4f })
        {
            if (Cast(origin + lane, axis, sideB.distance + 0.6f, out _) && Cast(origin + lane, -axis, sideA.distance + 0.6f, out _))
            {
                corridor++;
            }
        }

        if (corridor == 2 || !Inside(point))
        {
            return null;
        }

        Vector3 start = point - axis * (sideA.distance - 0.08f);
        start.y = point.y;
        return (start, Yaw(axis), gap - 0.16f);
    }

    private static bool Cast(Vector3 origin, Vector3 direction, float distance, out RaycastHit hit)
    {
        if (Physics.Raycast(origin, direction, out hit, distance, Solid, QueryTriggerInteraction.Ignore) &&
            !hit.collider.transform.root.name.StartsWith("DeadByTubbies"))
        {
            return true;
        }

        hit = default;
        return false;
    }

    private static bool Wall(Vector3 origin, Vector3 direction, float distance, out RaycastHit hit)
    {
        hit = default;
        bool found = false;
        foreach (RaycastHit candidate in Physics.RaycastAll(origin, direction, distance, ~Player, QueryTriggerInteraction.Ignore))
        {
            Collider collider = candidate.collider;
            bool solid = Edges.Contains(collider.GetInstanceID()) ||
                ((1 << collider.gameObject.layer) & Solid) != 0 && !collider.transform.root.name.StartsWith("DeadByTubbies");
            if (solid && (!found || candidate.distance < hit.distance))
            {
                hit = candidate;
                found = true;
            }
        }

        return found;
    }

    private static bool Boundary(Vector3 origin, Vector3 direction, float distance)
    {
        foreach (RaycastHit hit in Physics.RaycastAll(origin, direction, distance, ~Player, QueryTriggerInteraction.Ignore))
        {
            if (Edges.Contains(hit.collider.GetInstanceID()))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Edge(Collider collider)
    {
        Vector3 size = collider.bounds.size;
        Renderer renderer = collider.GetComponent<Renderer>();
        return size.y >= 20f && Mathf.Max(size.x, size.z) >= 40f && (!renderer || !renderer.enabled) && !collider.GetComponent<LODGroup>() &&
            (Mathf.Min(size.x, size.z) <= 6f || collider.TryCast<BoxCollider>() != null);
    }

    private static bool Blocked(Vector3 point)
    {
        foreach (BoxCollider barrier in Barriers)
        {
            if (barrier && (barrier.ClosestPoint(point) - point).sqrMagnitude < 0.0001f)
            {
                return true;
            }
        }

        return false;
    }

    private static bool Inside(Vector3 point)
    {
        Vector3 origin = point + Vector3.up * 1.5f;
        if (Blocked(origin))
        {
            return false;
        }

        foreach (Vector3 anchor in _anchors.OrderBy(anchor => Vector3.Distance(anchor, point)).Take(3))
        {
            Vector3 offset = new Vector3(anchor.x, origin.y, anchor.z) - origin;
            if (offset.sqrMagnitude < 0.01f || !Boundary(origin, offset.normalized, offset.magnitude))
            {
                return true;
            }
        }

        return false;
    }

    private static void Spread(List<Vector3> pool, List<Vector3> taken, List<Vector3> output, int count, System.Random random)
    {
        for (int index = 0; index < count; index++)
        {
            if (pool.Count == 0)
            {
                Vector3 baseline = taken[random.Next(taken.Count)];
                output.Add(baseline + new Vector3((float)random.NextDouble() * 4f - 2f, 0f, (float)random.NextDouble() * 4f - 2f));
                continue;
            }

            Vector3 best = pool.OrderByDescending(point => taken.Min(other => Vector3.Distance(point, other)) + (float)random.NextDouble() * 4f).First();
            pool.Remove(best);
            taken.Add(best);
            output.Add(best);
        }
    }

    internal static Vector3 Near(Vector3 around, float radius, System.Random random)
    {
        for (int attempt = 0; attempt < 10; attempt++)
        {
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            Vector3 probe = around + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * ((float)random.NextDouble() * radius);
            if (Snap(probe, 2f, out Vector3 snapped))
            {
                return snapped;
            }
        }

        return around;
    }

    private static Vector3? Hub(List<Vector3> starts, List<Vector3> anchors)
    {
        List<Vector3> targets = anchors.Where(point => NavMesh.SamplePosition(point, out _, 2f, NavMesh.AllAreas)).Take(12).ToList();
        Vector3? best = null;
        int bestCount = -1;
        foreach (Vector3 start in starts.Take(6))
        {
            if (!NavMesh.SamplePosition(start, out NavMeshHit hit, 3f, NavMesh.AllAreas))
            {
                continue;
            }

            int count = targets.Count(target => Path(hit.position, target) == true);
            if (count > bestCount)
            {
                bestCount = count;
                best = hit.position;
            }
        }

        return _paths ? best : null;
    }

    internal static bool Reachable(Vector3 point)
    {
        if (_hub is not { } hub)
        {
            return true;
        }

        return Path(hub, point) != false;
    }

    private static bool? Path(Vector3 from, Vector3 point)
    {
        if (!_paths || !NavMesh.SamplePosition(point, out NavMeshHit hit, 2f, NavMesh.AllAreas))
        {
            return _paths ? false : null;
        }

        Vector3 to = hit.position;
        try
        {
            IntPtr path = NavMeshPath.InitializeNavMeshPath();
            try
            {
                return NavMesh.CalculatePathInternal_Injected(ref from, ref to, NavMesh.AllAreas, path) &&
                    NavMeshPath.get_status_Injected(path) == NavMeshPathStatus.PathComplete;
            }
            finally
            {
                NavMeshPath.DestroyNavMeshPath(path);
            }
        }
        catch (Exception exception)
        {
            _paths = false;
            _hub = null;
            MelonLoader.MelonLogger.Warning("Dead By Tubbies path check unavailable: " + exception.Message);
            return null;
        }
    }

    private static Vector3 Snapped(Vector3 point) => Snap(point, 3f, out Vector3 snapped) ? snapped : point;

    private static bool Snap(Vector3 point, float range, out Vector3 snapped)
    {
        if (NavMesh.SamplePosition(point, out NavMeshHit hit, range, NavMesh.AllAreas))
        {
            snapped = hit.position;
            return true;
        }

        snapped = point;
        return false;
    }

    private static Vector3 Normal(float yaw) => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;

    private static float Yaw(Vector3 direction) => Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;

    private static Vector3 Flat(Vector3 value) => new(value.x, 0f, value.z);

    private static List<Vector3> Tagged(params string[] tags)
    {
        var result = new List<Vector3>();
        foreach (string tag in tags)
        {
            try
            {
                foreach (GameObject found in GameObject.FindGameObjectsWithTag(tag))
                {
                    if (found)
                    {
                        result.Add(found.transform.position);
                    }
                }
            }
            catch (Exception)
            {
            }
        }

        return result;
    }
}
