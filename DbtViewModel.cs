using UnityEngine;
using Object = UnityEngine.Object;

namespace DeadByTubbies;

internal sealed class DbtViewModel
{
    private const int Layer = 31;
    private const float SwingSpeed = 1.35f;
    private Camera _lens;
    private Camera _owner;
    private int _ownerMask;
    private Animation _animation;
    private AnimationState _select;
    private AnimationState _idle;
    private AnimationState _fire;
    private AnimationState _current;

    internal void Update(bool visible)
    {
        Camera view = visible ? GameAccess.ViewCamera() : null;
        if (!view || !DbtRig.Machete)
        {
            Release();
            return;
        }

        if (view != _owner || !_lens)
        {
            Release();
            Build(view);
        }

        if (!_animation || _current == null)
        {
            return;
        }

        _lens.fieldOfView = DbtRig.MacheteFov;
        if (_current != _idle && (!_current.enabled || _current.time >= _current.length))
        {
            Play(_idle, WrapMode.Loop, 1f);
        }
    }

    internal void Swing()
    {
        if (_fire != null)
        {
            Play(_fire, WrapMode.Once, SwingSpeed);
        }
    }

    internal void Release()
    {
        if (_owner)
        {
            _owner.cullingMask = _ownerMask;
        }

        if (_lens)
        {
            Object.Destroy(_lens.gameObject);
        }

        _lens = null;
        _owner = null;
        _animation = null;
        _select = _idle = _fire = _current = null;
    }

    private void Build(Camera view)
    {
        _owner = view;
        _ownerMask = view.cullingMask;
        view.cullingMask &= ~(1 << Layer);

        var holder = new GameObject("DeadByTubbiesViewModel");
        holder.transform.SetParent(view.transform, false);
        _lens = holder.AddComponent<Camera>();
        _lens.clearFlags = CameraClearFlags.Depth;
        _lens.cullingMask = 1 << Layer;
        _lens.depth = view.depth + 1f;
        _lens.nearClipPlane = 0.01f;
        _lens.farClipPlane = 10f;
        _lens.fieldOfView = DbtRig.MacheteFov;

        GameObject machete = Object.Instantiate(DbtRig.Machete, holder.transform, false);
        machete.name = "Machete";
        machete.SetActive(true);
        machete.transform.localPosition = DbtRig.MacheteOffset;
        machete.transform.localRotation = DbtRig.MacheteRotation;
        machete.transform.localScale = DbtRig.MacheteScale;
        foreach (MonoBehaviour script in machete.GetComponentsInChildren<MonoBehaviour>(true))
        {
            Object.Destroy(script);
        }

        foreach (Transform node in machete.GetComponentsInChildren<Transform>(true))
        {
            node.gameObject.layer = Layer;
        }

        foreach (SkinnedMeshRenderer skin in machete.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            skin.updateWhenOffscreen = true;
            skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        _animation = machete.GetComponent<Animation>();
        if (!_animation)
        {
            return;
        }

        var enumerator = _animation.GetEnumerator();
        while (enumerator.MoveNext())
        {
            AnimationState state = enumerator.Current?.TryCast<AnimationState>();
            switch (state?.name)
            {
                case "select":
                    _select = state;
                    break;
                case "idle":
                    _idle = state;
                    break;
                case "fire":
                    _fire = state;
                    break;
            }
        }

        _idle ??= _select;
        _animation.Stop();
        if (_select != null)
        {
            Play(_select, WrapMode.Once, 1f);
        }
        else if (_idle != null)
        {
            Play(_idle, WrapMode.Loop, 1f);
        }
    }

    private void Play(AnimationState state, WrapMode mode, float speed)
    {
        foreach (AnimationState other in new[] { _select, _idle, _fire })
        {
            if (other != null && other != state)
            {
                other.enabled = false;
                other.weight = 0f;
            }
        }

        state.wrapMode = mode;
        state.speed = speed;
        state.time = 0f;
        state.weight = 1f;
        state.enabled = true;
        _current = state;
    }
}
