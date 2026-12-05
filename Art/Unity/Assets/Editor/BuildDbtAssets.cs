using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class BuildDbtAssets
{
    [Serializable] private sealed class Manifest { public Model[] models; }

    [Serializable]
    private sealed class Model
    {
        public string id;
        public int triangles;
        public float[] size;
        public string[] parts;
        public string[] sockets;
        public bool humanoid;
    }

    private const string Assets = "Assets/DBT";
    private const string Bundle = "deadbytubbies";
    private const string AuraShader = Assets + "/Shaders/DbtAura.shader";
    private const string AuraMaterial = Assets + "/Materials/Aura.mat";
    private const string LensShader = Assets + "/Shaders/DbtAuraLens.shader";
    private const string LensMaterial = Assets + "/Materials/AuraLens.mat";
    private static readonly string[] Textures = { "Albedo", "Normal", "MetallicSmoothness", "Emission" };
    private static string Art => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

    public static void Build()
    {
        string export = Path.Combine(Art, "Export");
        Manifest manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(Path.Combine(export, "Models.json")));
        foreach (string folder in new[] { "Models", "Textures", "Prefabs", "Materials" })
        {
            Directory.CreateDirectory(Assets + "/" + folder);
        }

        foreach (string item in Textures)
        {
            string file = "DBT_" + item + ".png";
            File.Copy(Path.Combine(Art, "Textures", file), $"{Assets}/Textures/{file}", true);
        }

        foreach (Model model in manifest.models)
        {
            File.Copy(Path.Combine(export, model.id + ".fbx"), ModelPath(model), true);
        }

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Material atlas = BuildAtlas();
        Material indicator = MaterialAt("Indicator");
        indicator.color = new Color(0.32f, 0.082f, 0.04f);
        indicator.SetFloat("_Glossiness", 0.45f);
        indicator.EnableKeyword("_EMISSION");
        indicator.SetColor("_EmissionColor", new Color(0.16f, 0.027f, 0.009f));
        EditorUtility.SetDirty(indicator);
        AssetDatabase.SaveAssets();

        foreach (Model model in manifest.models)
        {
            MakePrefab(model, atlas, indicator);
        }

        AssetDatabase.ImportAsset(AuraShader, ImportAssetOptions.ForceSynchronousImport);
        Shader auraShader = AssetDatabase.LoadAssetAtPath<Shader>(AuraShader);
        Require(auraShader && auraShader.isSupported, "Aura shader compiles");
        Material aura = AssetDatabase.LoadAssetAtPath<Material>(AuraMaterial);
        if (!aura)
        {
            aura = new Material(auraShader);
            AssetDatabase.CreateAsset(aura, AuraMaterial);
        }
        aura.shader = auraShader;
        EditorUtility.SetDirty(aura);
        AssetDatabase.ImportAsset(LensShader, ImportAssetOptions.ForceSynchronousImport);
        Shader lensShader = AssetDatabase.LoadAssetAtPath<Shader>(LensShader);
        Require(lensShader && lensShader.isSupported, "Aura lens shader compiles");
        Material lens = AssetDatabase.LoadAssetAtPath<Material>(LensMaterial);
        if (!lens)
        {
            lens = new Material(lensShader);
            AssetDatabase.CreateAsset(lens, LensMaterial);
        }
        lens.shader = lensShader;
        EditorUtility.SetDirty(lens);
        AssetDatabase.SaveAssets();

        string output = Path.Combine(Art, "Bundles");
        Directory.CreateDirectory(output);
        AssetBundleBuild build = new()
        {
            assetBundleName = Bundle,
            assetNames = manifest.models.Select(PrefabPath).Append(AuraMaterial).Append(LensMaterial).ToArray(),
            addressableNames = manifest.models.Select(model => model.id).Append("deadbytubbies.aura").Append("deadbytubbies.aura_lens").ToArray()
        };
        if (!BuildPipeline.BuildAssetBundles(output, new[] { build }, BuildAssetBundleOptions.ChunkBasedCompression,
            BuildTarget.StandaloneWindows64))
        {
            throw new InvalidOperationException("Dead By Tubbies AssetBundle build failed.");
        }

        Verify(Path.Combine(output, Bundle), manifest.models);
    }

    private static string ModelPath(Model model) => $"{Assets}/Models/{model.id}.fbx";
    private static string PrefabPath(Model model) => $"{Assets}/Prefabs/{model.id}.prefab";

    private static Material MaterialAt(string name)
    {
        string path = $"{Assets}/Materials/{name}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat)
        {
            mat = new Material(Shader.Find("Standard"));
            AssetDatabase.CreateAsset(mat, path);
        }
        return mat;
    }

    private static Material BuildAtlas()
    {
        var maps = new Dictionary<string, Texture2D>();
        foreach (string name in Textures)
        {
            string path = $"{Assets}/Textures/DBT_{name}.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = name == "Normal" ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = name is "Albedo" or "Emission";
            importer.alphaSource = name == "MetallicSmoothness" ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 1024;
            importer.anisoLevel = 4;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
            maps[name] = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            Require(maps[name] && maps[name].width == 1024 && maps[name].height == 1024, "PBR atlas " + name);
        }

        Material mat = MaterialAt("DBT_PBR");
        mat.SetTexture("_MainTex", maps["Albedo"]);
        mat.SetTexture("_BumpMap", maps["Normal"]);
        mat.SetFloat("_BumpScale", 0.68f);
        mat.SetTexture("_MetallicGlossMap", maps["MetallicSmoothness"]);
        mat.SetFloat("_GlossMapScale", 1f);
        mat.SetTexture("_EmissionMap", maps["Emission"]);
        mat.SetColor("_EmissionColor", Color.white);
        foreach (string keyword in new[] { "_NORMALMAP", "_METALLICGLOSSMAP", "_EMISSION" })
        {
            mat.EnableKeyword(keyword);
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void MakePrefab(Model model, Material atlas, Material indicator)
    {
        string path = ModelPath(model);
        var importer = (ModelImporter)AssetImporter.GetAtPath(path);
        importer.globalScale = 1;
        importer.useFileScale = true;
        importer.bakeAxisConversion = true;
        importer.importCameras = false;
        importer.importLights = false;
        importer.importAnimation = false;
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
        importer.importNormals = ModelImporterNormals.Import;
        importer.importTangents = ModelImporterTangents.CalculateMikk;
        importer.animationType = model.humanoid ? ModelImporterAnimationType.Human : ModelImporterAnimationType.None;
        importer.optimizeGameObjects = false;
        if (model.humanoid)
        {
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            HumanDescription description = importer.humanDescription;
            description.human = HumanTrait.BoneName
                .Where(human => human is not ("UpperChest" or "Jaw" or "LeftEye" or "RightEye"))
                .Select(human => new HumanBone
                {
                    humanName = human,
                    boneName = human.Replace(" ", ""),
                    limit = new HumanLimit { useDefaultValues = true }
                }).ToArray();
            importer.humanDescription = description;
        }
        importer.SaveAndReimport();

        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var root = new GameObject(model.id);
        var copy = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        try
        {
            PrefabUtility.UnpackPrefabInstance(copy, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            copy.name = "Model";
            copy.transform.SetParent(root.transform, false);
            // Match the gameplay convention that the hook and controls face +Z.
            copy.transform.localRotation = Quaternion.Euler(0, 180, 0) * copy.transform.localRotation;
            foreach (Renderer renderer in copy.GetComponentsInChildren<Renderer>(true))
            {
                bool lamp = renderer.name is "StatusLamps" or "FloodLens" or "WarningLens"
                    || renderer.name.StartsWith("Lamp_", StringComparison.Ordinal);
                renderer.sharedMaterial = lamp ? indicator : atlas;
            }
            if (model.humanoid)
            {
                Animator animator = copy.GetComponentInChildren<Animator>(true);
                Require(animator && animator.avatar && animator.avatar.isValid && animator.avatar.isHuman, model.id + " humanoid Avatar");
                animator.applyRootMotion = false;
            }
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(model));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(copy);
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    private static void Verify(string path, Model[] models)
    {
        AssetBundle bundle = AssetBundle.LoadFromFile(path);
        Require(bundle, "Open compiled AssetBundle");
        try
        {
            Material aura = bundle.LoadAsset<Material>("deadbytubbies.aura");
            Require(aura && aura.shader && aura.shader.name == "DeadByTubbies/Aura" && aura.passCount == 2, "Aura material in bundle");
            Material lens = bundle.LoadAsset<Material>("deadbytubbies.aura_lens");
            Require(lens && lens.shader && lens.shader.name == "DeadByTubbies/AuraLens" && lens.passCount == 1, "Aura lens material in bundle");
            foreach (Model model in models)
            {
                GameObject prefab = bundle.LoadAsset<GameObject>(model.id);
                Require(prefab, model.id + " address");
                GameObject copy = UnityEngine.Object.Instantiate(prefab);
                try
                {
                    Transform[] nodes = copy.GetComponentsInChildren<Transform>(true);
                    var names = nodes.Select(node => node.name).ToHashSet();
                    Require(model.parts.Concat(model.sockets).All(names.Contains), model.id + " named transforms " + string.Join(", ", names));
                    var renderers = copy.GetComponentsInChildren<Renderer>(true);
                    Bounds bounds = GeometryBounds(renderers[0]);
                    long triangles = 0;
                    foreach (var renderer in renderers)
                    {
                        if (renderer != renderers[0])
                        {
                            bounds.Encapsulate(GeometryBounds(renderer));
                        }
                        Mesh mesh = renderer is SkinnedMeshRenderer skinned ? skinned.sharedMesh : renderer.GetComponent<MeshFilter>().sharedMesh;
                        for (int index = 0; index < mesh.subMeshCount; index++)
                        {
                            triangles += mesh.GetIndexCount(index) / 3;
                        }
                    }
                    Vector3 size = bounds.size;
                    Require(triangles is > 0 and <= 5000, model.id + " triangle budget");
                    Require(Math.Abs(bounds.min.y) < 0.025f, model.id + " grounded root " + bounds.min.y);
                    Require(Math.Abs(size.x-model.size[0]) < .035f && Math.Abs(size.y-model.size[1]) < .035f &&
                        Math.Abs(size.z-model.size[2]) < .035f, model.id + " Y-up scale " + size.ToString("F3"));
                    foreach (string part in model.parts.Where(name => name is "GateLeaf" or "Lever" or "LockerDoor" or "ChestLid" or "HatchLid" or "HookBarb"))
                    {
                        Transform moving = nodes.Single(node => node.name == part);
                        Require(moving.GetComponent<MeshFilter>() && moving.GetComponent<MeshRenderer>(), model.id + " independently movable " + part);
                    }
                    if (model.id == "deadbytubbies.hook")
                    {
                        Vector3 victim = nodes.Single(node => node.name == "Victim").position;
                        Require(victim.z > 0.4f, "Hook faces +Z, victim at " + victim.ToString("F3"));
                    }
                    if (model.id == "deadbytubbies.exit_gate")
                    {
                        Transform leaf = nodes.Single(node => node.name == "GateLeaf");
                        Bounds closed = leaf.GetComponent<Renderer>().bounds;
                        leaf.localPosition += leaf.parent.InverseTransformVector(Vector3.right * 3.36f);
                        Bounds open = leaf.GetComponent<Renderer>().bounds;
                        Require(closed.min.x < -1.6f && open.min.x > 1.65f,
                            $"GateLeaf slides out of the +X side of the opening ({closed.min.x:F2} to {open.min.x:F2})");
                    }
                    if (model.humanoid)
                    {
                        Animator animator = copy.GetComponentInChildren<Animator>();
                        Require(animator.isHuman && animator.GetBoneTransform(HumanBodyBones.RightHand) &&
                            animator.GetBoneTransform(HumanBodyBones.LeftFoot), model.id + " retargeting bones");
                    }
                    Debug.Log($"DBT VERIFIED {model.id} {triangles} triangles, {size:F3} m");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(copy);
                }
            }
        }
        finally
        {
            bundle.Unload(true);
        }
        Debug.Log($"DBT VERIFIED {models.Length} assets");
    }

    private static Bounds GeometryBounds(Renderer renderer)
    {
        if (renderer is not SkinnedMeshRenderer skin)
        {
            return renderer.bounds;
        }
        // Unity pads a SkinnedMeshRenderer's culling bounds for animation.
        var mesh = new Mesh();
        try
        {
            skin.BakeMesh(mesh);
            Vector3[] vertices = mesh.vertices;
            Bounds result = new(skin.transform.TransformPoint(vertices[0]), Vector3.zero);
            foreach (Vector3 vertex in vertices)
            {
                result.Encapsulate(skin.transform.TransformPoint(vertex));
            }
            return result;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(mesh);
        }
    }

    private static void Require(bool value, string detail)
    {
        if (!value) { throw new InvalidOperationException("DBT check failed: " + detail); }
    }
}
