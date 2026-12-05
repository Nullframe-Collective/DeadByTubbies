using HarmonyLib;
using Il2Cpp;

namespace DeadByTubbies;

[HarmonyPatch]
internal static class GuiBlock
{
    [HarmonyPatch(typeof(DrawPlayerName), nameof(DrawPlayerName.OnGUI))]
    [HarmonyPrefix]
    private static bool Names() => DeadByTubbiesMode.Current == null;

    [HarmonyPatch(typeof(AmmoDisplay), nameof(AmmoDisplay.OnGUI))]
    [HarmonyPrefix]
    private static bool Ammo() => DeadByTubbiesMode.Current == null;

    [HarmonyPatch(typeof(WeaponCrosshair), nameof(WeaponCrosshair.OnGUI))]
    [HarmonyPrefix]
    private static bool Crosshair() => DeadByTubbiesMode.Current == null;
}
