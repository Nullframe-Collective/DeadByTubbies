using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DeadByTubbies;

internal static class DbtModels
{
    private static readonly Dictionary<string, GameObject> Prefabs = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Material> Materials = new(StringComparer.Ordinal);
    private static readonly HashSet<string> Missing = new(StringComparer.Ordinal);
    private static Il2CppAssetBundle _bundle;
    private static bool _checked;

    internal static string Root => Path.Combine(MelonEnvironment.UserDataDirectory, "NullFrame", "Content", "Props", "DeadByTubbies");

    internal static GameObject Spawn(string key, Transform parent, Vector3 offset = default)
    {
        if ((!Prefabs.TryGetValue(key, out GameObject prefab) || !prefab) && !Missing.Contains(key))
        {
            try
            {
                prefab = Package()?.Load<GameObject>("deadbytubbies." + key);
                if (prefab)
                {
                    prefab.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                }
            }
            catch (Exception exception)
            {
                MelonLogger.Warning("Dead By Tubbies model " + key + ": " + exception.Message);
            }

            Prefabs[key] = prefab;
            if (!prefab)
            {
                Missing.Add(key);
            }
        }
        if (!prefab)
        {
            return null;
        }
        GameObject item = Object.Instantiate(prefab, parent, false);
        item.transform.localPosition += offset;
        return item;
    }

    internal static Material Material(string key)
    {
        if ((!Materials.TryGetValue(key, out Material material) || !material) && !Missing.Contains("material." + key))
        {
            try
            {
                material = Package()?.Load<Material>("deadbytubbies." + key);
                if (material)
                {
                    material.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                }
            }
            catch (Exception exception)
            {
                MelonLogger.Warning("Dead By Tubbies material " + key + ": " + exception.Message);
            }

            Materials[key] = material;
            if (!material)
            {
                Missing.Add("material." + key);
            }
        }

        return material;
    }

    internal static Transform Node(GameObject model, string name)
    {
        if (model)
        {
            foreach (Transform node in model.GetComponentsInChildren<Transform>(true))
            {
                if (node.name == name)
                {
                    return node;
                }
            }
        }
        return null;
    }

    private static Il2CppAssetBundle Package()
    {
        if (!_checked)
        {
            _checked = true;
            string file = Path.Combine(Root, "Models", "bundle");
            if (File.Exists(file))
            {
                _bundle = Il2CppAssetBundleManager.LoadFromFile(file);
            }
        }
        return _bundle;
    }
}
