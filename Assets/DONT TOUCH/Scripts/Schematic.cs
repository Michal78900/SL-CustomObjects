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

    public void CompileSchematic()
    {
        ValidateTeleportIds();

        // The output folder is deleted first, so check this before anything is lost.
        if (!ValidateAnimators())
            return;

        SetupOutput(out string schematicDirectoryPath);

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

        if (Config.ZipCompiledSchematics)
        {
            System.IO.Compression.ZipFile.CreateFromDirectory(schematicDirectoryPath, $"{schematicDirectoryPath}.zip",
                System.IO.Compression.CompressionLevel.Optimal, true);
            Directory.Delete(schematicDirectoryPath, true);
        }

        Debug.Log($"<color=#00FF00><b>{name}</b> has been successfully compiled!</color>");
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

            BuildPipeline.BuildAssetBundle(converted, assets.ToArray(),
                Path.Combine(schematicDirectoryPath, controller.name),
                AssetBundleBuildOptions, EditorUserBuildSettings.activeBuildTarget);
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

    private void SetupOutput(out string schematicDirectoryPath)
    {
        string parentDirectoryPath = Directory.Exists(Config.ExportPath) ? Config.ExportPath : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "MapEditorReborn_CompiledSchematics");
        schematicDirectoryPath = Path.Combine(parentDirectoryPath, name);

        if (!Directory.Exists(parentDirectoryPath))
            Directory.CreateDirectory(parentDirectoryPath);

        if (Directory.Exists(schematicDirectoryPath))
            DeleteDirectory(schematicDirectoryPath);

        if (File.Exists($"{schematicDirectoryPath}.zip"))
            File.Delete($"{schematicDirectoryPath}.zip");

        Directory.CreateDirectory(schematicDirectoryPath);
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