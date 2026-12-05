using HarmonyLib;
using Il2Cpp;

namespace DeadByTubbies;

[HarmonyPatch(typeof(RagdollController), "IBDOAFPNPGJ")]
internal static class RespawnBlock
{
    private static bool Prefix(RagdollController __instance) =>
        !__instance || !__instance.HEPBEAEONFH || DeadByTubbiesMode.Current?.CanRespawn != false;
}
