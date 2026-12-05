using MelonLoader;

[assembly: MelonInfo(typeof(DeadByTubbies.Core), "DeadByTubbies", "0.1.0", "Nullframe Collective")]
[assembly: MelonGame("ZeoWorks", "Slendytubbies 3")]
[assembly: MelonAdditionalDependencies("CustomGameModesFramework")]
[assembly: MelonColor(255, 170, 20, 20)]

namespace DeadByTubbies;

public sealed class Core : MelonMod
{
    public override void OnInitializeMelon()
    {
        LoggerInstance.Msg("Initialized. Dead By Tubbies is ready.");
    }

    public override void OnSceneWasLoaded(int buildIndex, string sceneName)
    {
        DbtDiagnostics.SceneLoaded(sceneName);
        DbtRig.Scan();
    }

    public override void OnUpdate()
    {
        try
        {
            DeadByTubbiesMode.Current?.Update();
        }
        catch (Exception exception)
        {
            LoggerInstance.Error("Update: " + exception);
        }
    }

    public override void OnLateUpdate()
    {
        try
        {
            DeadByTubbiesMode.Current?.LateUpdate();
        }
        catch (Exception exception)
        {
            LoggerInstance.Error("LateUpdate: " + exception);
        }
    }
}
