using Il2CppInterop.Runtime;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DeadByTubbies;

internal static class DbtRig
{
    private const string BaseController = "PlayerDefault";
    private const string AttackSlot = "SoccerPassHeavy";
    private const string AttackClip = "creature1Attack2";
    private const string StunSlot = "BlackSmithHammer";
    private const string StunClip = "shout";
    internal const int StunAction = 3;
    private const string KickSlot = "IdleButtonPress";
    private const string KickClip = "PushKick";
    internal const int KickAction = 2;
    private static AnimatorOverrideController _controller;
    private static GameObject _machete;
    private static Vector3 _macheteOffset;
    private static Quaternion _macheteRotation = Quaternion.identity;
    private static Vector3 _macheteScale = Vector3.one;
    private static float _macheteFov = 60f;

    internal static bool HasStun { get; private set; }

    internal static bool HasKick { get; private set; }

    internal static float KickLength { get; private set; } = 1f;

    internal static readonly int Speed = Animator.StringToHash("Speed");
    internal static readonly int Stance = Animator.StringToHash("Stance");
    internal static readonly int Action = Animator.StringToHash("AnimNum");

    internal static RuntimeAnimatorController Controller
    {
        get
        {
            if (!_controller)
            {
                Scan();
            }

            return _controller;
        }
    }

    internal static GameObject Machete
    {
        get
        {
            if (!_machete)
            {
                Scan();
            }

            return _machete;
        }
    }

    internal static Vector3 MacheteOffset => _macheteOffset;

    internal static Quaternion MacheteRotation => _macheteRotation;

    internal static Vector3 MacheteScale => _macheteScale;

    internal static float MacheteFov => _macheteFov;

    internal static void Scan()
    {
        try
        {
            if (!_controller)
            {
                BuildController();
            }

            if (!_machete)
            {
                FindMachete();
            }
        }
        catch (Exception exception)
        {
            MelonLogger.Warning("Dead By Tubbies rig scan: " + exception.Message);
        }
    }

    private static void BuildController()
    {
        RuntimeAnimatorController source = null;
        foreach (Object found in Resources.FindObjectsOfTypeAll(Il2CppType.Of<RuntimeAnimatorController>()))
        {
            RuntimeAnimatorController controller = found.TryCast<RuntimeAnimatorController>();
            if (controller && controller.name == BaseController && controller.animationClips.Length > 3)
            {
                source = controller;
                break;
            }
        }

        if (!source)
        {
            return;
        }

        AnimationClip slot = source.animationClips.FirstOrDefault(clip => clip && clip.name == AttackSlot);
        AnimationClip stunSlot = source.animationClips.FirstOrDefault(clip => clip && clip.name == StunSlot);
        AnimationClip kickSlot = source.animationClips.FirstOrDefault(clip => clip && clip.name == KickSlot);
        AnimationClip attack = null;
        AnimationClip stun = null;
        AnimationClip kick = null;
        foreach (Object found in Resources.FindObjectsOfTypeAll(Il2CppType.Of<AnimationClip>()))
        {
            AnimationClip clip = found.TryCast<AnimationClip>();
            if (!clip || !clip.humanMotion)
            {
                continue;
            }

            if (!attack && clip.name == AttackClip)
            {
                attack = clip;
            }
            else if (!stun && clip.name == StunClip)
            {
                stun = clip;
            }
            else if (!kick && clip.name == KickClip)
            {
                kick = clip;
            }

            if (attack && stun && kick)
            {
                break;
            }
        }

        source.hideFlags |= HideFlags.DontUnloadUnusedAsset;
        foreach (AnimationClip clip in source.animationClips)
        {
            if (clip)
            {
                clip.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            }
        }

        var controllerOverride = new AnimatorOverrideController();
        controllerOverride.runtimeAnimatorController = source;
        if (slot && attack)
        {
            attack.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            controllerOverride[slot] = attack;
        }

        if (stunSlot && stun)
        {
            stun.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            controllerOverride[stunSlot] = stun;
            HasStun = true;
        }

        if (kickSlot && kick)
        {
            kick.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            controllerOverride[kickSlot] = kick;
            KickLength = Mathf.Max(0.1f, kick.length);
            HasKick = true;
        }

        controllerOverride.hideFlags |= HideFlags.DontUnloadUnusedAsset;
        _controller = controllerOverride;
    }

    private static void FindMachete()
    {
        foreach (Object found in Resources.FindObjectsOfTypeAll(Il2CppType.Of<Animation>()))
        {
            Animation animation = found.TryCast<Animation>();
            if (!animation || animation.gameObject.name != "Machete" || !animation.GetComponentInChildren<SkinnedMeshRenderer>(true))
            {
                continue;
            }

            Transform camera = animation.transform;
            while (camera && camera.name != "Weapon Camera")
            {
                camera = camera.parent;
            }

            if (!camera)
            {
                continue;
            }

            _machete = animation.gameObject;
            _macheteOffset = camera.InverseTransformPoint(animation.transform.position);
            _macheteRotation = Quaternion.Inverse(camera.rotation) * animation.transform.rotation;
            Vector3 lossy = animation.transform.lossyScale;
            Vector3 parent = camera.lossyScale;
            _macheteScale = new Vector3(lossy.x / parent.x, lossy.y / parent.y, lossy.z / parent.z);
            Camera lens = camera.GetComponent<Camera>();
            _macheteFov = lens ? lens.fieldOfView : 60f;
            return;
        }
    }
}
