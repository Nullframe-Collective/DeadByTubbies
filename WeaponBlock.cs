using HarmonyLib;
using Il2Cpp;

namespace DeadByTubbies;

[HarmonyPatch(typeof(WeaponScript), nameof(WeaponScript.Update))]
internal static class WeaponBlock
{
    private static bool Prefix() => DeadByTubbiesMode.Current == null;
}
