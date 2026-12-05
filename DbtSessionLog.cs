using HarmonyLib;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace DeadByTubbies;

[HarmonyPatch(typeof(SessionMonitor), nameof(SessionMonitor.DFNBHNNNAJG))]
internal static class DbtSessionLog
{
    private static void Prefix(SessionMonitor.JMOJKPHCNLA PAGOKJBGOMK, string GGDIGEPJONE)
    {
        try
        {
            string kind;
            try
            {
                kind = SessionMonitor.JOKCPKFKFNF(PAGOKJBGOMK);
            }
            catch
            {
                kind = PAGOKJBGOMK.ToString();
            }

            DbtView view = DeadByTubbiesMode.Current?.View;
            MelonLogger.Error("Session monitor report: " + kind + " (" + (int)PAGOKJBGOMK + "): " + GGDIGEPJONE + " | phase " +
                (view?.Phase.ToString() ?? "none") + ", killer " + (view?.IsKiller ?? false) + ", time scale " + Time.timeScale +
                ", delta " + Time.unscaledDeltaTime + ", fps " + (1f / Mathf.Max(Time.smoothDeltaTime, 0.0001f)));
        }
        catch (Exception exception)
        {
            MelonLogger.Error("Session monitor report: " + exception.Message);
        }
    }
}
