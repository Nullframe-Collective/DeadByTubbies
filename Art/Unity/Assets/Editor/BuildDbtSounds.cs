using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class BuildDbtSounds
{
    private const string Assets = "Assets/DBT/Sounds";
    private const string Bundle = "deadbytubbies_sounds";
    private static readonly string[] Flat =
    {
        "heartbeat_", "skillcheck_", "noise_notify", "round_", "all_gens_done", "chase_music", "terror_layer_",
        "ambience_map", "ambience_crows", "ambience_random_stingers", "endgame_collapse_loop", "gate_power_on"
    };

    private static string Art => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

    public static void Build()
    {
        string source = Path.Combine(Art, "Audio");
        Directory.CreateDirectory(Assets);
        string[] files = Directory.GetFiles(source, "*.wav").OrderBy(file => file, StringComparer.Ordinal).ToArray();
        foreach (string file in files)
        {
            File.Copy(file, $"{Assets}/{Path.GetFileName(file)}", true);
        }

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        string[] ids = files.Select(Path.GetFileNameWithoutExtension).ToArray();
        foreach (string id in ids)
        {
            string path = $"{Assets}/{id}.wav";
            AudioImporter importer = (AudioImporter)AssetImporter.GetAtPath(path);
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            bool flat = Flat.Any(prefix => id.StartsWith(prefix, StringComparison.Ordinal));
            bool longClip = clip && clip.length > 6f;
            importer.forceToMono = !flat;
            importer.loadInBackground = longClip;
            importer.defaultSampleSettings = new AudioImporterSampleSettings
            {
                loadType = longClip ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad,
                compressionFormat = AudioCompressionFormat.Vorbis,
                quality = longClip ? 0.45f : 0.6f,
                sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate,
                sampleRateOverride = 44100,
                preloadAudioData = true
            };
            importer.SaveAndReimport();
        }

        string output = Path.Combine(Art, "Bundles");
        Directory.CreateDirectory(output);
        AssetBundleBuild build = new()
        {
            assetBundleName = Bundle,
            assetNames = ids.Select(id => $"{Assets}/{id}.wav").ToArray(),
            addressableNames = ids
        };
        if (!BuildPipeline.BuildAssetBundles(output, new[] { build }, BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.ForceRebuildAssetBundle,
            BuildTarget.StandaloneWindows64))
        {
            throw new InvalidOperationException("Dead By Tubbies sound bundle build failed.");
        }

        AssetBundle bundle = AssetBundle.LoadFromFile(Path.Combine(output, Bundle));
        try
        {
            foreach (string id in ids)
            {
                if (!bundle.LoadAsset<AudioClip>(id))
                {
                    throw new InvalidOperationException("Missing clip in sound bundle: " + id);
                }
            }
        }
        finally
        {
            bundle.Unload(true);
        }

        Debug.Log($"Dead By Tubbies sound bundle: {ids.Length} clips, {new FileInfo(Path.Combine(output, Bundle)).Length} bytes");
    }
}
