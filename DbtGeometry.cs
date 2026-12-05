using UnityEngine;

namespace DeadByTubbies;

internal static class DbtGeometry
{
    internal const float PalletWidth = 1.2f;
    internal const float PalletDropReach = 1.7f;
    internal const float PalletVaultReach = 1.4f;
    internal const float PalletStunReach = 1.1f;
    internal const float PalletBreakReach = 1.9f;

    internal static Quaternion Rotation(DbtObjectState item) => Quaternion.Euler(0f, item.Yaw, 0f);

    internal static Vector3 Local(DbtObjectState item, Vector3 point) => Quaternion.Inverse(Rotation(item)) * (point - item.Position);

    internal static Vector3 World(DbtObjectState item, Vector3 local) => item.Position + Rotation(item) * local;

    internal static Vector3 Switch(DbtObjectState gate) => World(gate, new Vector3(-2.66f, 0f, 0.95f));

    internal static Vector3 Threshold(DbtObjectState gate) => World(gate, new Vector3(0f, 0f, 0.5f));

    internal static bool InGate(DbtObjectState gate, Vector3 point)
    {
        Vector3 local = Local(gate, point);
        return Mathf.Abs(local.x) < 1.7f && local.z > -0.5f && local.z < 1.1f && Mathf.Abs(local.y) < 2f;
    }

    internal static bool Upright(DbtObjectState pallet) => pallet.Progress < 0.5f;

    internal static bool Down(DbtObjectState pallet) => pallet.Progress is >= 0.5f and < 1.5f;

    internal static bool Across(DbtObjectState pallet, Vector3 point, float reach)
    {
        Vector3 local = Local(pallet, point);
        return Mathf.Abs(local.x) <= reach && local.z >= -0.4f && local.z <= pallet.Size + 0.4f && Mathf.Abs(local.y) < 2f;
    }

    internal static float Side(DbtObjectState pallet, Vector3 point) => Local(pallet, point).x >= 0f ? 1f : -1f;

    internal static Vector3 Beside(DbtObjectState pallet, Vector3 point, float side, float offset)
    {
        Vector3 local = Local(pallet, point);
        local.x = side * offset;
        local.z = Mathf.Clamp(local.z, 0.3f, Mathf.Max(0.3f, pallet.Size - 0.3f));
        local.y = 0f;
        return World(pallet, local);
    }

    internal static Vector3 Center(DbtObjectState pallet) => World(pallet, new Vector3(0f, 0f, pallet.Size * 0.5f));
}
