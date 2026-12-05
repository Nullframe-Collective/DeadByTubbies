using System.Reflection;
using System.Runtime.InteropServices;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DeadByTubbies;

internal static class DbtAudio
{
    private const int Rate = 44100;
    private static readonly Dictionary<string, List<AudioClip>> Clips = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, string> Standins = new(StringComparer.OrdinalIgnoreCase)
    {
        ["locker_enter"] = "pallet_vault",
        ["locker_exit"] = "pallet_vault",
        ["locker_rush"] = "pallet_drop",
        ["locker_search"] = "gen_kick",
        ["locker_grab"] = "killer_pickup",
        ["hook_break"] = "pallet_break"
    };
    private static readonly HashSet<string> Scores = new(StringComparer.OrdinalIgnoreCase)
    {
        "terror_layer_far",
        "terror_layer_close",
        "chase_music",
        "round_start",
        "round_end_killer",
        "round_end_survivors"
    };
    private static readonly System.Random Random = new();
    private static GameObject _root;
    private static AudioSource _flat;
    private static AudioSource _score;
    private static Il2CppAssetBundle _bundle;
    private static List<string> _names;
    private static bool _noSynth;
    private static MethodInfo _construct;
    private static MethodInfo _createSound;
    private static MethodInfo _setData;
    private static PropertyInfo _cachedPtr;
    private const string BundleName = "bundle";

    internal static string Folder => Path.Combine(DbtModels.Root, "Sounds");

    internal static AudioClip Clip(string id)
    {
        if (!Clips.TryGetValue(id, out List<AudioClip> list))
        {
            list = Load(id);
            if (list.Count == 0 && Synth(id) is { } synthetic)
            {
                list.Add(synthetic);
            }

            if (list.Count == 0 && Standins.TryGetValue(id, out string standin) && Clip(standin) is { } other && other)
            {
                list.Add(other);
            }

            Clips[id] = list;
        }

        list.RemoveAll(clip => !clip);
        return list.Count == 0 ? null : list[Random.Next(list.Count)];
    }

    internal static void Play2D(string id, float volume = 1f, float pitch = 1f)
    {
        AudioClip clip = Clip(id);
        if (!clip)
        {
            return;
        }

        Root();
        bool music = Scores.Contains(id);
        AudioSource flat = music ? _score : _flat;
        DbtMixer.Route(flat, music);
        flat.pitch = pitch;
        flat.PlayOneShot(clip, volume);
    }

    internal static void Play3D(string id, Vector3 position, float volume = 1f, float range = 30f)
    {
        AudioClip clip = Clip(id);
        if (!clip)
        {
            return;
        }

        Root();
        var holder = new GameObject("DbtSound " + id);
        holder.transform.SetParent(_root.transform, false);
        holder.transform.position = position;
        AudioSource source = holder.AddComponent<AudioSource>();
        DbtMixer.Route(source, Scores.Contains(id));
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 2f;
        source.maxDistance = range;
        source.volume = volume;
        source.clip = clip;
        source.Play();
        Object.Destroy(holder, clip.length + 0.2f);
    }

    internal static AudioSource Loop(string id, Transform parent, float range)
    {
        AudioClip clip = Clip(id);
        if (!clip)
        {
            return null;
        }

        var holder = new GameObject("DbtLoop " + id);
        holder.transform.SetParent(parent, false);
        AudioSource source = holder.AddComponent<AudioSource>();
        DbtMixer.Route(source, Scores.Contains(id));
        source.clip = clip;
        source.loop = true;
        source.spatialBlend = range > 0f ? 1f : 0f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 2f;
        source.maxDistance = Mathf.Max(3f, range);
        source.volume = 0f;
        source.Play();
        return source;
    }

    internal static void Release()
    {
        if (_root)
        {
            Object.Destroy(_root);
        }

        _root = null;
        _flat = null;
        _score = null;
    }

    private static void Root()
    {
        if (_root && _flat && _score)
        {
            return;
        }

        if (_root)
        {
            Object.Destroy(_root);
        }

        _root = new GameObject("DeadByTubbiesAudio");
        Object.DontDestroyOnLoad(_root);
        _flat = _root.AddComponent<AudioSource>();
        _flat.spatialBlend = 0f;
        _score = _root.AddComponent<AudioSource>();
        _score.spatialBlend = 0f;
    }

    private static List<AudioClip> Load(string id)
    {
        var list = new List<AudioClip>();
        foreach (string name in Packed().Where(name => Matches(name, id)))
        {
            try
            {
                AudioClip clip = _bundle.Load<AudioClip>(name);
                if (clip)
                {
                    clip.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                    list.Add(clip);
                }
            }
            catch (Exception exception)
            {
                MelonLogger.Warning("Dead By Tubbies sound " + name + ": " + exception.Message);
            }
        }

        if (list.Count > 0)
        {
            return list;
        }

        try
        {
            if (!Directory.Exists(Folder))
            {
                return list;
            }

            foreach (string path in Directory.GetFiles(Folder, "*.wav"))
            {
                string name = Path.GetFileNameWithoutExtension(path);
                if (Matches(name, id) &&new FileInfo(path).Length < 32 * 1024 * 1024 && Wav(name, File.ReadAllBytes(path)) is { } clip)
                {
                    list.Add(clip);
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            MelonLogger.Warning("Dead By Tubbies sound " + id + ": " + exception.Message);
        }

        return list;
    }

    private static bool Matches(string name, string id) =>
        string.Equals(name, id, StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith(id + "_", StringComparison.OrdinalIgnoreCase) && int.TryParse(name.Substring(id.Length + 1), out _);

    private static List<string> Packed()
    {
        if (_names != null)
        {
            return _names;
        }

        _names = new List<string>();
        string file = Path.Combine(Folder, BundleName);
        if (!File.Exists(file))
        {
            return _names;
        }

        try
        {
            _bundle = Il2CppAssetBundleManager.LoadFromFile(file);
            if (_bundle != null)
            {
                foreach (string asset in _bundle.GetAllAssetNames())
                {
                    _names.Add(Path.GetFileNameWithoutExtension(asset));
                }
            }
        }
        catch (Exception exception)
        {
            MelonLogger.Warning("Dead By Tubbies sound bundle: " + exception.Message);
        }

        return _names;
    }

    private static AudioClip Wav(string name, byte[] data)
    {
        if (data.Length < 44 || data[0] != 'R' || data[1] != 'I' || data[8] != 'W')
        {
            return null;
        }

        int channels = 0;
        int rate = 0;
        int bits = 0;
        int position = 12;
        while (position + 8 <= data.Length)
        {
            string chunk = System.Text.Encoding.ASCII.GetString(data, position, 4);
            int size = BitConverter.ToInt32(data, position + 4);
            int body = position + 8;
            if (size < 0 || body + size > data.Length)
            {
                size = data.Length - body;
            }

            if (chunk == "fmt ")
            {
                channels = BitConverter.ToInt16(data, body + 2);
                rate = BitConverter.ToInt32(data, body + 4);
                bits = BitConverter.ToInt16(data, body + 14);
            }
            else if (chunk == "data" && channels > 0 && rate > 0 && bits == 16)
            {
                int samples = size / 2;
                var buffer = new float[samples];
                for (int index = 0; index < samples; index++)
                {
                    buffer[index] = BitConverter.ToInt16(data, body + index * 2) / 32768f;
                }

                return Make(name, buffer, channels, rate);
            }

            position = body + size + (size & 1);
        }

        MelonLogger.Warning("Dead By Tubbies sound " + name + ": only 16-bit PCM WAV is supported.");
        return null;
    }

    private static AudioClip Make(string name, float[] samples, int channels, int rate)
    {
        if (_noSynth)
        {
            return null;
        }

        try
        {
            AudioClip clip = Native(name, samples, channels, rate);
            clip.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            return clip;
        }
        catch (Exception exception)
        {
            _noSynth = true;
            MelonLogger.Warning("Dead By Tubbies sound " + name + " is missing and cannot be generated: " + (exception.InnerException ?? exception).Message);
            return null;
        }
    }

    private static AudioClip Native(string name, float[] samples, int channels, int rate)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        _construct ??= typeof(AudioClip).GetMethod("Construct_Internal", flags, null, Type.EmptyTypes, null);
        _createSound ??= typeof(AudioClip).GetMethod("CreateUserSound_Injected", flags);
        _setData ??= typeof(AudioClip).GetMethod("SetData_Injected", flags);
        _cachedPtr ??= typeof(Object).GetProperty("m_CachedPtr", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        Type span = _setData.GetParameters()[1].ParameterType.GetElementType();
        var clip = (AudioClip)_construct.Invoke(null, null);
        var native = (IntPtr)_cachedPtr.GetValue(clip);
        char[] text = name.ToCharArray();
        GCHandle textHandle = GCHandle.Alloc(text, GCHandleType.Pinned);
        GCHandle dataHandle = GCHandle.Alloc(samples, GCHandleType.Pinned);
        try
        {
            _createSound.Invoke(null, new object[] { native, Span(span, textHandle.AddrOfPinnedObject(), text.Length), samples.Length / channels, channels, rate, false });
            if (!(bool)_setData.Invoke(null, new object[] { native, Span(span, dataHandle.AddrOfPinnedObject(), samples.Length), 0 }))
            {
                throw new InvalidOperationException("SetData failed");
            }
        }
        finally
        {
            textHandle.Free();
            dataHandle.Free();
        }

        return clip;
    }

    private static object Span(Type type, IntPtr begin, int length)
    {
        object wrapper = Activator.CreateInstance(type);
        type.GetField("begin").SetValue(wrapper, begin);
        type.GetField("length").SetValue(wrapper, length);
        return wrapper;
    }

    private static AudioClip Synth(string id)
    {
        return id switch
        {
            "heartbeat_far" or "heartbeat_mid" or "heartbeat_close" => Make(id, Heartbeat(), 1, Rate),
            "skillcheck_warn" => Make(id, Tone(0.12f, 1568f, 0.35f, 30f), 1, Rate),
            "skillcheck_good" => Make(id, Tone(0.18f, 880f, 0.35f, 18f), 1, Rate),
            "skillcheck_great" => Make(id, Mix(Tone(0.25f, 1318f, 0.3f, 12f), Tone(0.25f, 1975f, 0.2f, 12f)), 1, Rate),
            "skillcheck_fail" => Make(id, Mix(Tone(0.35f, 155f, 0.45f, 8f), Tone(0.35f, 164f, 0.45f, 8f)), 1, Rate),
            "gen_explode" => Make(id, Explosion(), 1, Rate),
            "aura_reveal" => Make(id, Reveal(), 1, Rate),
            "gen_done_alert" => Make(id, GeneratorAlert(), 1, Rate),
            "noise_notify" => Make(id, Tone(0.3f, 520f, 0.4f, 9f), 1, Rate),
            "pallet_drop" => Make(id, Wood(0.6f, 0.95f, 11f, 3), 1, Rate),
            "pallet_vault" => Make(id, Wood(0.25f, 0.35f, 22f, 5), 1, Rate),
            "pallet_kick" => Make(id, Wood(0.35f, 0.7f, 16f, 9), 1, Rate),
            "pallet_break" => Make(id, Mix(Wood(0.9f, 0.9f, 7f, 13), Wood(0.5f, 0.6f, 14f, 17)), 1, Rate),
            _ => null
        };
    }

    private static float[] Wood(float seconds, float gain, float decay, int seed)
    {
        var random = new System.Random(seed);
        var buffer = new float[(int)(Rate * seconds)];
        float body = 0f;
        for (int index = 0; index < buffer.Length; index++)
        {
            float time = index / (float)Rate;
            float noise = (float)random.NextDouble() * 2f - 1f;
            body += (noise - body) * 0.18f;
            float knock = Mathf.Sin(2f * Mathf.PI * 92f * time) * Mathf.Exp(-time * decay * 0.8f);
            float crack = noise * Mathf.Exp(-time * decay * 3f) * 0.35f;
            buffer[index] = (body * 1.6f * Mathf.Exp(-time * decay) + knock * 0.7f + crack) * gain * Mathf.Min(1f, time * 600f);
        }

        return buffer;
    }

    private static float[] Heartbeat()
    {
        var buffer = new float[(int)(Rate * 0.55f)];
        Thump(buffer, 0f, 1f);
        Thump(buffer, 0.2f, 0.7f);
        return buffer;
    }

    private static void Thump(float[] buffer, float start, float gain)
    {
        int offset = (int)(start * Rate);
        int length = (int)(0.16f * Rate);
        for (int index = 0; index < length && offset + index < buffer.Length; index++)
        {
            float time = index / (float)Rate;
            float envelope = Mathf.Exp(-time * 28f) * Mathf.Min(1f, time * 400f);
            float frequency = Mathf.Lerp(70f, 42f, time / 0.16f);
            buffer[offset + index] += Mathf.Sin(2f * Mathf.PI * frequency * time) * envelope * gain * 0.95f;
        }
    }

    private static float[] Tone(float seconds, float frequency, float gain, float decay)
    {
        var buffer = new float[(int)(Rate * seconds)];
        for (int index = 0; index < buffer.Length; index++)
        {
            float time = index / (float)Rate;
            buffer[index] = Mathf.Sin(2f * Mathf.PI * frequency * time) * Mathf.Exp(-time * decay) * Mathf.Min(1f, time * 300f) * gain;
        }

        return buffer;
    }

    private static float[] Mix(float[] first, float[] second)
    {
        var buffer = new float[Math.Max(first.Length, second.Length)];
        for (int index = 0; index < buffer.Length; index++)
        {
            buffer[index] = (index < first.Length ? first[index] : 0f) + (index < second.Length ? second[index] : 0f);
        }

        return buffer;
    }

    private static float[] GeneratorAlert()
    {
        var random = new System.Random(41);
        var buffer = new float[(int)(Rate * 2.4f)];
        float crackle = 0f;
        for (int index = 0; index < buffer.Length; index++)
        {
            float time = index / (float)Rate;
            float noise = (float)random.NextDouble() * 2f - 1f;
            crackle += (noise - crackle) * 0.5f;
            float clunk = Mathf.Sin(2f * Mathf.PI * 60f * time) * Mathf.Exp(-time * 9f) * 0.9f + crackle * Mathf.Exp(-time * 30f) * 0.5f;
            float surge = 0f;
            if (time < 1.1f)
            {
                float hum = Mathf.Lerp(55f, 110f, Mathf.SmoothStep(0f, 1f, time / 0.6f));
                float phase = 2f * Mathf.PI * hum * time;
                surge = (Mathf.Sin(phase) + 0.45f * Mathf.Sin(phase * 2f) + 0.25f * Mathf.Sign(Mathf.Sin(phase * 3f))) * Mathf.Min(1f, time * 8f) * Mathf.Exp(-time * 2.2f) * 0.28f;
            }

            float chime = 0f;
            if (time >= 0.18f)
            {
                float ring = time - 0.18f;
                chime += (Mathf.Sin(2f * Mathf.PI * 1318.5f * ring) + 0.4f * Mathf.Sin(2f * Mathf.PI * 2637f * ring)) * Mathf.Exp(-ring * 3.2f) * Mathf.Min(1f, ring * 300f) * 0.26f;
            }

            if (time >= 0.48f)
            {
                float ring = time - 0.48f;
                chime += (Mathf.Sin(2f * Mathf.PI * 1975.5f * ring) + 0.35f * Mathf.Sin(2f * Mathf.PI * 3951f * ring)) * Mathf.Exp(-ring * 2.4f) * Mathf.Min(1f, ring * 300f) * 0.24f;
            }

            buffer[index] = Mathf.Clamp(clunk + surge + chime, -1f, 1f);
        }

        return buffer;
    }

    private static float[] Reveal()
    {
        var random = new System.Random(23);
        var buffer = new float[(int)(Rate * 2.6f)];
        float low = 0f;
        float air = 0f;
        float[] bells = { 392f, 587.3f, 783.99f, 1174.7f };
        for (int index = 0; index < buffer.Length; index++)
        {
            float time = index / (float)Rate;
            float noise = (float)random.NextDouble() * 2f - 1f;
            float sweep = Mathf.Clamp01(time / 0.55f);
            air += (noise - air) * Mathf.Lerp(0.02f, 0.35f, sweep * sweep);
            low += (noise - low) * 0.03f;
            float rise = time < 0.55f ? Mathf.Pow(sweep, 2.2f) : Mathf.Exp(-(time - 0.55f) * 7f);
            float whoosh = air * rise * 0.55f;
            float hit = time < 0.55f ? 0f : Mathf.Sin(2f * Mathf.PI * 52f * (time - 0.55f)) * Mathf.Exp(-(time - 0.55f) * 4.5f) * 0.75f + low * Mathf.Exp(-(time - 0.55f) * 6f) * 1.2f;
            float shimmer = 0f;
            if (time >= 0.5f)
            {
                float ring = time - 0.5f;
                for (int bell = 0; bell < bells.Length; bell++)
                {
                    float wobble = 1f + Mathf.Sin(2f * Mathf.PI * (4.5f + bell) * ring) * 0.004f;
                    shimmer += Mathf.Sin(2f * Mathf.PI * bells[bell] * wobble * ring + bell) * Mathf.Exp(-ring * (1.6f + bell * 0.5f)) / (bell + 1.5f);
                }

                shimmer *= Mathf.Min(1f, ring * 40f) * 0.32f;
            }

            buffer[index] = Mathf.Clamp(whoosh + hit + shimmer, -1f, 1f);
        }

        return buffer;
    }

    private static float[] Explosion()
    {
        var random = new System.Random(7);
        var buffer = new float[(int)(Rate * 1.1f)];
        float low = 0f;
        for (int index = 0; index < buffer.Length; index++)
        {
            float time = index / (float)Rate;
            float noise = (float)random.NextDouble() * 2f - 1f;
            low += (noise - low) * 0.08f;
            float crack = noise * Mathf.Exp(-time * 22f) * 0.5f;
            float boom = low * Mathf.Exp(-time * 3.5f) * 2.2f + Mathf.Sin(2f * Mathf.PI * 48f * time) * Mathf.Exp(-time * 5f) * 0.6f;
            buffer[index] = Mathf.Clamp(crack + boom, -1f, 1f);
        }

        return buffer;
    }
}
