using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DeadByTubbies;

internal sealed class DbtKillerLook
{
    private const float SwingTime = 0.5f;
    internal const float Scale = 1.5f;
    internal const float CarryHeight = 1.15f * Scale;
    private readonly List<(Renderer Renderer, bool Enabled)> _hidden = new();
    private Transform _body;
    private GameObject _tinky;
    private Animator _animator;
    private Renderer[] _renderers = Array.Empty<Renderer>();
    private Vector3 _last;
    private float _speed;
    private float _swingUntil;
    private int _lastEvent = int.MaxValue;
    private int _round = -1;
    private bool _local;
    private bool _stunned;
    private float _kickStart;
    private float _kickEach;
    private int _kickState;
    private int _kickRep;
    private int _kickReps;

    internal void Update(DbtView view)
    {
        DbtSnapshot state = view.State;
        int id = view.Phase == DbtPhase.Playing ? state.Killer : -1;
        Transform body = id >= 0 ? view.Body(id) : null;
        if (body != _body)
        {
            Release();
            if (body && DbtRig.Controller)
            {
                Attach(body);
            }
        }

        Events(state);
        if (!_tinky || !_animator)
        {
            return;
        }

        bool local = id == view.LocalId && !state.Players.Any(player => player.Id == id && player.Bot) && !view.KillerOutside;
        if (local != _local)
        {
            _local = local;
            foreach (Renderer renderer in _renderers.Where(renderer => renderer))
            {
                renderer.shadowCastingMode = local ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            }
        }

        Vector3 position = _body.position;
        Vector3 delta = position - _last;
        delta.y = 0f;
        _last = position;
        _speed = Mathf.Lerp(_speed, delta.magnitude / Mathf.Max(Time.deltaTime, 0.001f), 1f - Mathf.Exp(-Time.deltaTime * 10f));
        float drive = _speed < 0.35f ? 0f : _speed < 7f ? 1.5f : 6f;
        _animator.SetFloat(DbtRig.Speed, drive);
        _animator.SetInteger(DbtRig.Stance, 0);
        if (state.KillerStun <= 0f)
        {
            _stunned = false;
        }

        bool kicking = (state.KillerKick > 0f || state.KillerBreak > 0f) && DbtRig.HasKick && !_stunned;
        _animator.SetInteger(DbtRig.Action, _stunned && DbtRig.HasStun ? DbtRig.StunAction : kicking ? DbtRig.KickAction : Time.time < _swingUntil ? 1 : 0);
        Kick(state, kicking);
    }

    private void Kick(DbtSnapshot state, bool kicking)
    {
        if (!kicking)
        {
            _kickStart = 0f;
            _kickState = 0;
            _animator.speed = 1f;
            return;
        }

        if (_kickStart <= 0f)
        {
            float busy = Mathf.Max(state.KillerKick, state.KillerBreak);
            _kickReps = state.KillerBreak > 0f ? 2 : 1;
            _kickStart = Time.time;
            _kickEach = Mathf.Max(0.1f, busy / _kickReps);
            _kickRep = 0;
            _animator.speed = Mathf.Clamp(DbtRig.KickLength / _kickEach, 0.5f, 1.5f);
        }

        if (_kickState == 0)
        {
            AnimatorStateInfo current = _animator.GetCurrentAnimatorStateInfo(0);
            if (!_animator.IsInTransition(0) && Mathf.Abs(current.length - DbtRig.KickLength) < 0.05f)
            {
                _kickState = current.fullPathHash;
            }
        }

        int rep = Mathf.FloorToInt((Time.time - _kickStart) / _kickEach);
        if (rep > _kickRep && rep < _kickReps && _kickState != 0)
        {
            _kickRep = rep;
            _animator.Play(_kickState, 0, 0f);
        }
    }

    internal void Swing()
    {
        _swingUntil = Time.time + SwingTime;
    }

    internal void Release()
    {
        foreach ((Renderer renderer, bool enabled) in _hidden)
        {
            if (renderer)
            {
                renderer.enabled = enabled;
            }
        }

        _hidden.Clear();
        if (_tinky)
        {
            Object.Destroy(_tinky);
        }

        _tinky = null;
        _animator = null;
        _renderers = Array.Empty<Renderer>();
        _body = null;
        _local = false;
        _stunned = false;
        _kickStart = 0f;
        _kickState = 0;
    }

    private void Attach(Transform body)
    {
        GameObject tinky = DbtModels.Spawn("killer_tinky", body);
        Animator animator = tinky ? tinky.GetComponentInChildren<Animator>(true) : null;
        if (!animator)
        {
            if (tinky)
            {
                Object.Destroy(tinky);
            }

            return;
        }

        _body = body;
        _tinky = tinky;
        _animator = animator;
        tinky.name = "DeadByTubbiesTinky";
        tinky.transform.localPosition = Vector3.zero;
        tinky.transform.localRotation = Quaternion.identity;
        tinky.transform.localScale = Vector3.one * Scale;
        animator.transform.localRotation = Quaternion.identity;
        animator.runtimeAnimatorController = DbtRig.Controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        Weapon(animator);
        _renderers = tinky.GetComponentsInChildren<Renderer>(true);
        _last = body.position;
        _speed = 0f;

        Transform look = body.Find("Visual") ?? body.Find("PLAYER_MODEL");
        if (look)
        {
            foreach (Renderer renderer in look.GetComponentsInChildren<Renderer>(true))
            {
                _hidden.Add((renderer, renderer.enabled));
                renderer.enabled = false;
            }
        }
    }

    private static void Weapon(Animator animator)
    {
        Transform socket = DbtModels.Node(animator.gameObject, "Grip_R");
        Transform hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        if (!socket || !hand)
        {
            return;
        }

        GameObject weapon = DbtModels.Spawn("killer_tinky_weapon", socket);
        Transform grip = DbtModels.Node(weapon, "Grip");
        MeshFilter blade = weapon ? weapon.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(filter => filter.sharedMesh) : null;
        if (!weapon || !grip || !blade)
        {
            return;
        }

        weapon.transform.localPosition = Vector3.zero;
        weapon.transform.localRotation = Quaternion.identity;
        weapon.transform.localScale = Vector3.one;

        Bounds bounds = blade.sharedMesh.bounds;
        Vector3 lean = bounds.center - blade.transform.InverseTransformPoint(grip.position);
        Vector3 size = bounds.size;
        int[] order = new[] { 0, 1, 2 }.OrderByDescending(axis => size[axis]).ToArray();
        Vector3 along = Axis(order[0], lean[order[0]]);
        Vector3 edge = Axis(order[1], lean[order[1]]);
        Vector3 bladeRoot = weapon.transform.InverseTransformDirection(blade.transform.TransformDirection(along));
        Vector3 edgeRoot = weapon.transform.InverseTransformDirection(blade.transform.TransformDirection(edge));

        Transform thumb = animator.GetBoneTransform(HumanBodyBones.RightThumbDistal) ?? animator.GetBoneTransform(HumanBodyBones.RightThumbProximal);
        Transform finger = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal) ?? animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
        Vector3 knuckles = finger ? (finger.position - hand.position).normalized : hand.right;
        Vector3 thumbSide = thumb ? thumb.position - hand.position : hand.forward;
        Vector3 forward = Vector3.ProjectOnPlane(thumbSide, knuckles).normalized;
        if (forward.sqrMagnitude < 0.01f)
        {
            forward = hand.forward;
        }

        Vector3 bladeSocket = socket.InverseTransformDirection(forward);
        Vector3 edgeSocket = socket.InverseTransformDirection(knuckles);
        Quaternion turn = Quaternion.LookRotation(bladeSocket, edgeSocket) * Quaternion.Inverse(Quaternion.LookRotation(bladeRoot, edgeRoot));
        weapon.transform.localRotation = turn;
        weapon.transform.localPosition = -socket.InverseTransformPoint(grip.position);
    }

    private static Vector3 Axis(int index, float sign)
    {
        Vector3 axis = Vector3.zero;
        axis[index] = sign < 0f ? -1f : 1f;
        return axis;
    }

    private void Events(DbtSnapshot state)
    {
        if (state.Round != _round || _lastEvent == int.MaxValue)
        {
            _round = state.Round;
            _lastEvent = state.Events.Count > 0 ? state.Events.Max(item => item.Id) : 0;
            return;
        }

        foreach (DbtEventState item in state.Events.Where(item => item.Id > _lastEvent).OrderBy(item => item.Id))
        {
            _lastEvent = item.Id;
            if (item.Kind is "hit" or "down" or "miss")
            {
                Swing();
            }
            else if (item.Kind == "stun")
            {
                _stunned = true;
                _swingUntil = 0f;
            }
        }
    }
}
