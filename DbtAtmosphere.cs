using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DeadByTubbies;

internal sealed class DbtAtmosphere
{
    private static readonly Color FogColor = new(0.018f, 0.02f, 0.028f);
    private readonly List<(Light Light, float Intensity, LightShadows Shadows)> _suns = new();
    private readonly List<(Camera Camera, CameraClearFlags Flags, Color Background)> _cameras = new();
    private readonly List<Behaviour> _frames = new();
    private bool _applied;
    private string _scene;
    private bool _fog;
    private FogMode _fogMode;
    private Color _fogColor;
    private float _fogDensity;
    private AmbientMode _ambientMode;
    private Color _ambientLight;
    private float _ambientIntensity;
    private float _reflections;
    private Material _skybox;

    internal void Apply()
    {
        string scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        if (_applied && scene != _scene)
        {
            Restore();
        }

        if (!_applied)
        {
            _scene = scene;
            _fog = RenderSettings.fog;
            _fogMode = RenderSettings.fogMode;
            _fogColor = RenderSettings.fogColor;
            _fogDensity = RenderSettings.fogDensity;
            _ambientMode = RenderSettings.ambientMode;
            _ambientLight = RenderSettings.ambientLight;
            _ambientIntensity = RenderSettings.ambientIntensity;
            _reflections = RenderSettings.reflectionIntensity;
            _skybox = RenderSettings.skybox;
            foreach (Object found in Object.FindObjectsOfType(Il2CppType.Of<Light>()))
            {
                Light light = found.TryCast<Light>();
                if (light && light.type == LightType.Directional)
                {
                    _suns.Add((light, light.intensity, light.shadows));
                }
            }

            _applied = true;
        }

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = FogColor;
        RenderSettings.fogDensity = 0.055f;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.07f, 0.075f, 0.095f);
        RenderSettings.ambientIntensity = 0.5f;
        RenderSettings.reflectionIntensity = 0.15f;
        RenderSettings.skybox = null;
        foreach ((Light light, float intensity, _) in _suns)
        {
            if (light)
            {
                light.intensity = intensity * 0.06f;
                light.shadows = LightShadows.None;
            }
        }

        foreach (Camera camera in Camera.allCameras)
        {
            Il2CppXFrameEffect.XFrameManager frame = camera ? camera.GetComponent<Il2CppXFrameEffect.XFrameManager>() : null;
            if (frame && frame.enabled)
            {
                frame.enabled = false;
                _frames.Add(frame);
            }

            if (camera && camera.clearFlags == CameraClearFlags.Skybox)
            {
                _cameras.Add((camera, camera.clearFlags, camera.backgroundColor));
                camera.clearFlags = CameraClearFlags.SolidColor;
            }

            if (camera && camera.clearFlags == CameraClearFlags.SolidColor)
            {
                camera.backgroundColor = FogColor;
            }
        }
    }

    internal void Restore()
    {
        if (!_applied)
        {
            return;
        }

        RenderSettings.fog = _fog;
        RenderSettings.fogMode = _fogMode;
        RenderSettings.fogColor = _fogColor;
        RenderSettings.fogDensity = _fogDensity;
        RenderSettings.ambientMode = _ambientMode;
        RenderSettings.ambientLight = _ambientLight;
        RenderSettings.ambientIntensity = _ambientIntensity;
        RenderSettings.reflectionIntensity = _reflections;
        RenderSettings.skybox = _skybox;
        foreach ((Light light, float intensity, LightShadows shadows) in _suns)
        {
            if (light)
            {
                light.intensity = intensity;
                light.shadows = shadows;
            }
        }

        foreach ((Camera camera, CameraClearFlags flags, Color background) in _cameras)
        {
            if (camera)
            {
                camera.clearFlags = flags;
                camera.backgroundColor = background;
            }
        }

        foreach (Behaviour frame in _frames)
        {
            if (frame)
            {
                frame.enabled = true;
            }
        }

        _suns.Clear();
        _cameras.Clear();
        _frames.Clear();
        _applied = false;
    }
}
