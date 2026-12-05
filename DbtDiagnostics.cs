using Il2CppCodeStage.AntiCheat.Detectors;
using Il2CppInterop.Runtime;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DeadByTubbies;

internal static class DbtDiagnostics
{
    internal static void SceneLoaded(string scene)
    {
        if (scene != "Banned")
        {
            return;
        }

        try
        {
            Report<SpeedHackDetector>(item => item.IsCheatDetected);
            Report<ObscuredCheatingDetector>(item => item.IsCheatDetected);
            Report<InjectionDetector>(item => item.IsCheatDetected);
            Report<TimeCheatingDetector>(item => item.IsCheatDetected);
            Report<WallHackDetector>(item => item.IsCheatDetected);
            DbtView view = DeadByTubbiesMode.Current?.View;
            MelonLogger.Error("Banned scene loaded. Phase: " + (view?.Phase.ToString() ?? "none") + ", killer: " +
                (view?.IsKiller ?? false) + ", time scale: " + Time.timeScale);
        }
        catch (Exception exception)
        {
            MelonLogger.Error("Banned scene diagnostics: " + exception.Message);
        }
    }

    private static void Report<T>(Func<T, bool> detected) where T : Object
    {
        foreach (Object found in Resources.FindObjectsOfTypeAll(Il2CppType.Of<T>()))
        {
            T detector = found.TryCast<T>();
            if (detector)
            {
                MelonLogger.Error("Anti-cheat " + typeof(T).Name + " on " + detector.name + ": detected = " + detected(detector));
            }
        }
    }
}
