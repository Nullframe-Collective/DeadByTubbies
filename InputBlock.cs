using HarmonyLib;
using Il2Cpp;
using Il2CppInControl.mod;
using UnityEngine;

namespace DeadByTubbies;

[HarmonyPatch]
internal static class InputBlock
{
    private static bool _leaveThirdPerson;

    [HarmonyPatch(typeof(cInput), nameof(cInput.GetButtonDown), typeof(string))]
    [HarmonyPrefix]
    private static bool Button(string name, ref bool __result)
    {
        if (DeadByTubbiesMode.Current == null || name is not ("View" or "Flashlight"))
        {
            return true;
        }

        __result = name == "View" && _leaveThirdPerson;
        _leaveThirdPerson = false;
        return false;
    }

    [HarmonyPatch(typeof(ThirdPersonControl), "Update")]
    [HarmonyPrefix]
    private static bool View(ThirdPersonControl __instance)
    {
        if (DeadByTubbiesMode.Current == null)
        {
            return true;
        }

        _leaveThirdPerson = __instance && __instance.IJKAKHOFCCM;
        return _leaveThirdPerson;
    }

    [HarmonyPatch(typeof(ThirdPersonControl), "OnGUI")]
    [HarmonyPrefix]
    private static bool ViewGui() => DeadByTubbiesMode.Current == null;

    [HarmonyPatch(typeof(Flashlight), "Update")]
    [HarmonyPrefix]
    private static bool Torch(Flashlight __instance)
    {
        if (DeadByTubbiesMode.Current == null)
        {
            return true;
        }

        if (__instance)
        {
            __instance.CCPOLNGLBMA = false;
            Light light = __instance.PDJPFMOODKL;
            if (light && light.enabled)
            {
                light.enabled = false;
            }
        }

        return false;
    }

    [HarmonyPatch(typeof(ToggleLight), "Update")]
    [HarmonyPrefix]
    private static bool Toggle() => DeadByTubbiesMode.Current == null;
}
