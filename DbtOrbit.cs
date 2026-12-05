using Il2Cpp;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DeadByTubbies;

internal sealed class DbtOrbit
{
    private readonly List<(FPSMouseLook Look, bool Enabled)> _looks = new();
    private Camera _camera;
    private Transform _model;
    private bool _modelWas;
    private Quaternion _modelLocal;
    private PlayerNetworkController _owner;
    private float _yaw;
    private float _pitch = 12f;
    private float _modelWorld;

    internal Camera Camera => _camera && _camera.enabled ? _camera : null;

    internal void Update(PlayerNetworkController avatar, bool active, bool canMove)
    {
        if (!active || !avatar)
        {
            Release();
            return;
        }

        if (_owner != avatar)
        {
            Release();
            Capture(avatar);
        }

        _yaw += Input.GetAxis("Mouse X") * 3f;
        _pitch = Mathf.Clamp(_pitch - Input.GetAxis("Mouse Y") * 3f, -35f, 70f);
        float horizontal = Input.GetAxisRaw("Horizontal");
        float vertical = Input.GetAxisRaw("Vertical");
        bool moving = canMove && (Mathf.Abs(horizontal) > 0.1f || Mathf.Abs(vertical) > 0.1f);
        if (moving)
        {
            avatar.transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            float target = _yaw + Mathf.Atan2(horizontal, vertical) * Mathf.Rad2Deg;
            _modelWorld = Mathf.LerpAngle(_modelWorld, target, 1f - Mathf.Exp(-Time.deltaTime * 14f));
        }

        if (_model)
        {
            if (!_model.gameObject.activeSelf)
            {
                _model.gameObject.SetActive(true);
            }

            _model.localRotation = Quaternion.Euler(0f, Mathf.DeltaAngle(avatar.transform.eulerAngles.y, _modelWorld), 0f) * _modelLocal;
        }
    }

    internal void Place(PlayerNetworkController avatar, float height, float distance, Transform ignore = null)
    {
        if (!_camera || !avatar)
        {
            return;
        }

        Quaternion view = Quaternion.Euler(_pitch, _yaw, 0f);
        Vector3 pivot = avatar.transform.position + Vector3.up * height;
        Vector3 goal = pivot - view * Vector3.forward * distance + view * Vector3.right * 0.35f;
        Vector3 direction = goal - pivot;
        Vector3 step = direction.normalized;
        float total = direction.magnitude;
        float reach = total;
        float travelled = 0f;
        for (int attempt = 0; attempt < 6 && travelled < total; attempt++)
        {
            if (!Physics.SphereCast(pivot + step * travelled, 0.2f, step, out RaycastHit hit, total - travelled, -1, QueryTriggerInteraction.Ignore))
            {
                break;
            }

            if (ignore && hit.transform && hit.transform.IsChildOf(ignore))
            {
                travelled += hit.distance + 0.05f;
                continue;
            }

            reach = travelled + hit.distance;
            break;
        }

        if (reach < total)
        {
            goal = pivot + direction.normalized * Mathf.Max(0.35f, reach - 0.1f);
        }

        _camera.transform.SetPositionAndRotation(goal, view);
    }

    internal void Face(PlayerNetworkController avatar, float yaw)
    {
        if (!avatar)
        {
            return;
        }

        avatar.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        _modelWorld = yaw;
        if (_model)
        {
            _model.localRotation = _modelLocal;
        }
    }

    internal void Hold(Vector3 look)
    {
        if (!_camera)
        {
            return;
        }

        Vector3 direction = look - _camera.transform.position;
        if (direction.sqrMagnitude < 0.01f)
        {
            return;
        }

        Quaternion goal = Quaternion.LookRotation(direction);
        _camera.transform.rotation = Quaternion.Slerp(_camera.transform.rotation, goal, 1f - Mathf.Exp(-Time.deltaTime * 6f));
    }

    private void Capture(PlayerNetworkController avatar)
    {
        _owner = avatar;
        _yaw = avatar.transform.eulerAngles.y;
        _pitch = 12f;
        _modelWorld = _yaw;
        foreach (FPSMouseLook look in avatar.GetComponentsInChildren<FPSMouseLook>(true))
        {
            _looks.Add((look, look.enabled));
            look.enabled = false;
        }

        _model = avatar.transform.Find("PLAYER_MODEL");
        if (_model)
        {
            _modelWas = _model.gameObject.activeSelf;
            _modelLocal = _model.localRotation;
        }

        if (!_camera)
        {
            var holder = new GameObject("DeadByTubbiesOrbitCamera");
            Object.DontDestroyOnLoad(holder);
            _camera = holder.AddComponent<Camera>();
            Camera source = GameAccess.ViewCamera();
            if (source)
            {
                _camera.cullingMask = source.cullingMask;
                _camera.depth = source.depth + 4f;
                _camera.fieldOfView = source.fieldOfView;
                _camera.clearFlags = CameraClearFlags.SolidColor;
                _camera.backgroundColor = RenderSettings.fogColor;
            }

            _camera.nearClipPlane = 0.05f;
        }

        _camera.enabled = true;
    }

    internal void Release()
    {
        foreach ((FPSMouseLook look, bool enabled) in _looks)
        {
            if (look)
            {
                look.enabled = enabled;
            }
        }

        _looks.Clear();
        if (_model && _owner)
        {
            _model.localRotation = _modelLocal;
            _model.gameObject.SetActive(_modelWas);
        }

        if (_owner && _looks.Count == 0)
        {
            _owner.transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
        }

        _model = null;
        _owner = null;
        if (_camera)
        {
            _camera.enabled = false;
        }
    }

    internal void Destroy()
    {
        Release();
        if (_camera)
        {
            Object.Destroy(_camera.gameObject);
        }
    }
}
