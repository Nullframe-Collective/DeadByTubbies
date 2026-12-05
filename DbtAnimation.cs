using HarmonyLib;
using Il2Cpp;
using UnityEngine;

namespace DeadByTubbies;

[HarmonyPatch]
internal static class DbtAnimation
{
    private static readonly Dictionary<int, (Vector3 Position, float Speed)> Motion = new();

    [HarmonyPatch(typeof(PlayerAnimation), "Update")]
    [HarmonyPrefix]
    private static void Override(PlayerAnimation __instance)
    {
        DbtView view = DeadByTubbiesMode.Current?.View;
        PlayerNetworkController player = __instance ? __instance.DBEBBKDJLHA : null;
        if (view == null || !player || view.Phase != DbtPhase.Playing)
        {
            return;
        }

        string lower = player.BIIKJEMNDJD ?? "";
        if (view.Pose(player, lower, Speed(player)) is not { } pose)
        {
            return;
        }

        player.BIIKJEMNDJD = pose.Lower;
        player.FEPIAJMMNCG = pose.Lower;
        if (pose.Upper != null)
        {
            player.MJMGGHBDDHJ = pose.Upper;
            player.OINDCOPGHHN = pose.Upper;
        }
    }

    [HarmonyPatch(typeof(PlayerAnimation), "LateUpdate")]
    [HarmonyPostfix]
    private static void Straighten(PlayerAnimation __instance)
    {
        DbtView view = DeadByTubbiesMode.Current?.View;
        PlayerNetworkController player = __instance ? __instance.DBEBBKDJLHA : null;
        Transform spine = __instance ? __instance.NMLFAIKMPII : null;
        if (view == null || !player || !player.IsOwner || !spine || !view.Orbiting)
        {
            return;
        }

        Vector3 rest = __instance.DOIMICAJDLK;
        spine.localEulerAngles = new Vector3(rest.x, 0f, rest.z);
    }

    private static float Speed(PlayerNetworkController player)
    {
        int key = player.GetInstanceID();
        Vector3 position = player.transform.position;
        Motion.TryGetValue(key, out var last);
        Vector3 delta = position - last.Position;
        delta.y = 0f;
        float speed = Mathf.Lerp(last.Speed, delta.magnitude / Mathf.Max(Time.deltaTime, 0.001f), 0.25f);
        Motion[key] = (position, speed);
        return speed;
    }
}
