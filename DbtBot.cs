using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace DeadByTubbies;

internal sealed class DbtBot
{
    private readonly GameObject _holder;
    private readonly NavMeshAgent _agent;
    private Vector3 _goal;
    private float _replanAt;
    private bool _detached = true;
    private Vector3 _progressAt;
    private float _progressTime;

    internal DbtBot(int id, string name, bool wantsKiller, Vector3 position)
    {
        Id = id;
        Name = name;
        WantsKiller = wantsKiller;
        Position = position;
        _holder = new GameObject("DeadByTubbiesBotAgent " + id);
        _holder.transform.position = position;
        _agent = _holder.AddComponent<NavMeshAgent>();
        _agent.radius = 0.35f;
        _agent.height = 1.9f;
        _agent.acceleration = 60f;
        _agent.angularSpeed = 900f;
        _agent.autoBraking = false;
        _agent.stoppingDistance = 0f;
        _agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
    }

    internal int Id { get; }
    internal string Name { get; }
    internal bool WantsKiller { get; }
    internal Vector3 Position { get; private set; }
    internal float Yaw { get; private set; }
    internal bool Moved { get; set; }
    internal Vector3? Patrol { get; set; }
    internal Vector3? Flee { get; set; }
    internal float FleeUntil { get; set; }
    internal bool Stuck { get; private set; }

    internal Vector3 Forward => Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;

    internal void Place(Vector3 position, float yaw)
    {
        Position = position;
        Yaw = yaw;
        _detached = true;
        if (_agent && _agent.isOnNavMesh)
        {
            _agent.isStopped = true;
        }
    }

    internal void Face(Vector3 point)
    {
        Vector3 offset = point - Position;
        if (new Vector2(offset.x, offset.z).sqrMagnitude > 0.0001f)
        {
            Yaw = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
        }
    }

    internal bool Move(Vector3 goal, float speed, float stopAt, float dt)
    {
        Moved = true;
        if (!Attach())
        {
            return false;
        }

        Position = _agent.transform.position;
        if (Flat(goal - Position).magnitude <= stopAt && Mathf.Abs(goal.y - Position.y) <= 1.6f)
        {
            _agent.isStopped = true;
            Stuck = false;
            _progressAt = Position;
            _progressTime = Time.time;
            return true;
        }

        if (Vector3.Distance(Position, _progressAt) > 0.6f || Vector3.Distance(goal, _goal) > 6f)
        {
            _progressAt = Position;
            _progressTime = Time.time;
            Stuck = false;
        }
        else if (Time.time - _progressTime > 3f)
        {
            Stuck = true;
            _progressAt = Position;
            _progressTime = Time.time;
        }

        _agent.speed = speed;
        _agent.isStopped = false;
        if (Time.time >= _replanAt || Vector3.Distance(goal, _goal) > 0.75f)
        {
            _goal = goal;
            _replanAt = Time.time + 0.4f;
            Vector3 target = NavMesh.SamplePosition(goal, out NavMeshHit hit, 3f, NavMesh.AllAreas) ? hit.position : goal;
            _agent.SetDestination(target);
        }

        Vector3 velocity = _agent.velocity;
        if (new Vector2(velocity.x, velocity.z).sqrMagnitude > 0.05f)
        {
            Yaw = Mathf.Atan2(velocity.x, velocity.z) * Mathf.Rad2Deg;
        }

        return false;
    }

    internal void Nudge(Vector3 offset)
    {
        if (!_detached && _agent && _agent.isOnNavMesh)
        {
            _agent.Move(offset);
            Position = _agent.transform.position;
        }
    }

    internal void Halt()
    {
        if (!_detached && _agent && _agent.isOnNavMesh)
        {
            _agent.isStopped = true;
            Position = _agent.transform.position;
        }
    }

    private bool Attach()
    {
        if (!_agent)
        {
            return false;
        }

        if (_detached || !_agent.isOnNavMesh)
        {
            Vector3 point = NavMesh.SamplePosition(Position, out NavMeshHit hit, 4f, NavMesh.AllAreas) ? hit.position : Position;
            _detached = !_agent.Warp(point);
            if (_detached)
            {
                return false;
            }

            Position = point;
            _replanAt = 0f;
            _progressAt = point;
            _progressTime = Time.time;
            Stuck = false;
        }

        return true;
    }

    internal Vector3 FleeFrom(Vector3 threat, System.Random random)
    {
        Vector3 away = Flat(Position - threat);
        away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
        for (int attempt = 0; attempt < 8; attempt++)
        {
            float angle = ((float)random.NextDouble() - 0.5f) * 140f;
            Vector3 probe = Position + Quaternion.Euler(0f, angle, 0f) * away * 12f;
            if (NavMesh.SamplePosition(probe, out NavMeshHit hit, 4f, NavMesh.AllAreas) && Vector3.Distance(hit.position, threat) > Vector3.Distance(Position, threat))
            {
                return hit.position;
            }
        }

        return Position + away * 6f;
    }

    internal void Destroy()
    {
        if (_holder)
        {
            Object.Destroy(_holder);
        }
    }

    private static Vector3 Flat(Vector3 value) => new(value.x, 0f, value.z);
}
