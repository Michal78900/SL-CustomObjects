using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

#pragma warning disable CS0618

[ExecuteInEditMode]
public class Schematic : SchematicBlock
{
    public override BlockType BlockType => BlockType.Schematic;

    [Tooltip("Turn this off to skip this schematic when all schematics are exported (F6).")]
    public bool ExportWithAll = true;

    /// <summary>
    /// Exports the schematic to the output directory. The previous version is replaced only if everything succeeds.
    /// </summary>
    /// <returns>False if the schematic can't be exported. The reason is in the console.</returns>
    public bool CompileSchematic()
    {
        ValidateTeleportIds();

        if (!ValidateAnimators())
            return false;

        string temporaryPath = Path.GetFullPath(FileUtil.GetUniqueTempPathInProject());
        string schematicDirectoryPath = Path.Combine(temporaryPath, name);
        Directory.CreateDirectory(schematicDirectoryPath);

        try
        {
            CreateFiles(schematicDirectoryPath);
            SaveOutput(schematicDirectoryPath);
        }
        finally
        {
            Directory.Delete(temporaryPath, true);
        }

        Debug.Log($"<color=#00FF00><b>{name}</b> has been successfully compiled!</color>");
        return true;
    }

    private void CreateFiles(string schematicDirectoryPath)
    {
        int rootObjectId = transform.GetInstanceID();
        BlockList.RootObjectId = rootObjectId;
        BlockList.Blocks.Clear();
        RigidbodyDictionary.Clear();
        HashSet<RuntimeAnimatorController> builtControllers = new();
        HashSet<PrimitiveComponent> animatedPrimitives = AnimationConverter.GetAnimatedPrimitives(this);

        if (TryGetComponent(out Rigidbody rigidbody))
            RigidbodyDictionary.Add(rootObjectId, new SerializableRigidbody(rigidbody));

        foreach (SchematicBlock block in GetComponentsInChildren<SchematicBlock>())
        {
            if (block.CompareTag("EditorOnly") || block == this)
                continue;

            SchematicBlockData data = new();
            block.Compile(data);

            if (block is PrimitiveComponent primitive && animatedPrimitives.Contains(primitive))
                data.Properties.Add("Animated", true);

            if (block.TryGetComponent(out Animator animator) && animator.runtimeAnimatorController != null)
            {
                RuntimeAnimatorController runtimeAnimatorController = animator.runtimeAnimatorController;
                data.AnimatorName = runtimeAnimatorController.name;

                if (builtControllers.Add(runtimeAnimatorController))
                    BuildAnimatorBundle(runtimeAnimatorController, schematicDirectoryPath);
            }

            if (block.TryGetComponent(out rigidbody))
                RigidbodyDictionary.Add(block.transform.GetInstanceID(), new SerializableRigidbody(rigidbody));

            BlockList.Blocks.Add(data);
        }

        File.WriteAllText(Path.Combine(schematicDirectoryPath, $"{name}.json"),
            JsonConvert.SerializeObject(BlockList, Formatting.Indented,
                new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore }));

        if (RigidbodyDictionary.Count > 0)
            File.WriteAllText(Path.Combine(schematicDirectoryPath, $"{name}-Rigidbodies.json"),
                JsonConvert.SerializeObject(RigidbodyDictionary, Formatting.Indented,
                    new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore }));
    }

    private static void BuildAnimatorBundle(RuntimeAnimatorController controller, string schematicDirectoryPath)
    {
        try
        {
            RuntimeAnimatorController converted = AnimationConverter.Create(controller);
            List<UnityEngine.Object> assets = new(converted.animationClips);
            TextAsset source = AnimationSource.Create(controller);
            if (source != null)
                assets.Add(source);

            string path = Path.Combine(schematicDirectoryPath, controller.name);
            BuildPipeline.BuildAssetBundle(converted, assets.ToArray(), path, AssetBundleBuildOptions, EditorUserBuildSettings.activeBuildTarget);

            if (!File.Exists(path))
                throw new Exception($"Couldn't export the animations of \"{controller.name}\". The reason should be above in the console.");
        }
        finally
        {
            AnimationSource.Delete();
            AnimationConverter.Delete();
        }
    }

    public void Update()
    {
        if (transform.localScale != Vector3.one)
        {
            transform.localScale = Vector3.one;
            Debug.LogError("<color=red>Do not change the scale of the root object!</color>");
        }

        if (name.Contains(" "))
        {
            name = name.Replace(" ", string.Empty);
            Debug.LogError("<color=red>Schematic name cannot contain spaces!</color>");
        }
    }

    // This is only used in nested schematics (schematics inside other schematics)
    public override void Compile(SchematicBlockData block)
    {
        // Not supported yet.
    }

    private bool ValidateAnimators()
    {
        foreach (SchematicBlock block in GetComponentsInChildren<SchematicBlock>())
        {
            if (block.CompareTag("EditorOnly") || block == this || !block.TryGetComponent(out Animator animator))
                continue;

            RuntimeAnimatorController controller = animator.runtimeAnimatorController;
            if (controller == null || AssetDatabase.Contains(controller))
                continue;

            Debug.LogError($"<color=red><b>{name}</b> was not compiled! The controller \"{controller.name}\" on \"{block.name}\" is not saved in the project, " +
                           "because it was imported from a schematic without editable animations. Assign a controller from the project or remove the Animator.</color>", block);
            return false;
        }

        return true;
    }

    private void ValidateTeleportIds()
    {
        Dictionary<string, TeleportComponent> seen = new();

        foreach (TeleportComponent teleport in GetComponentsInChildren<TeleportComponent>())
        {
            if (teleport.CompareTag("EditorOnly"))
                continue;

            if (seen.TryGetValue(teleport.Id, out TeleportComponent other))
                throw new Exception($"Teleports {other.name} and {teleport.name} have the same Id ({teleport.Id}). Use \"Regenerate Id\" on one of them.");

            seen.Add(teleport.Id, teleport);
        }
    }

    private void SaveOutput(string schematicDirectoryPath)
    {
        string outputPath = Path.Combine(Config.GetOutputPath(), name);
        string temporaryZipPath = $"{schematicDirectoryPath}.zip";

        if (Config.ZipCompiledSchematics)
            System.IO.Compression.ZipFile.CreateFromDirectory(schematicDirectoryPath, temporaryZipPath, System.IO.Compression.CompressionLevel.Optimal, true);

        // Everything is ready, so the previous version can be deleted.
        if (Directory.Exists(outputPath))
            DeleteDirectory(outputPath);

        if (File.Exists($"{outputPath}.zip"))
            File.Delete($"{outputPath}.zip");

        if (Config.ZipCompiledSchematics)
        {
            Directory.CreateDirectory(Config.GetOutputPath());
            File.Copy(temporaryZipPath, $"{outputPath}.zip");
            return;
        }

        Directory.CreateDirectory(outputPath);
        foreach (string file in Directory.GetFiles(schematicDirectoryPath))
            File.Copy(file, Path.Combine(outputPath, Path.GetFileName(file)));
    }

    private static void DeleteDirectory(string path)
    {
        string[] files = Directory.GetFiles(path);
        string[] dirs = Directory.GetDirectories(path);

        foreach (string file in files)
        {
            File.SetAttributes(file, FileAttributes.Normal);
            File.Delete(file);
        }

        foreach (string dir in dirs)
        {
            DeleteDirectory(dir);
        }

        Directory.Delete(path, false);
    }

    internal readonly SchematicObjectDataList BlockList = new();
    internal readonly Dictionary<int, SerializableRigidbody> RigidbodyDictionary = new();

    // Dependencies are the component that animations of primitives change and the controller that an override controller is based on.
    private static BuildAssetBundleOptions AssetBundleBuildOptions => BuildAssetBundleOptions.CollectDependencies |
                                                                      BuildAssetBundleOptions.ChunkBasedCompression |
                                                                      BuildAssetBundleOptions.ForceRebuildAssetBundle |
                                                                      BuildAssetBundleOptions.StrictMode;

    private static readonly Config Config = SchematicManager.Config;
}