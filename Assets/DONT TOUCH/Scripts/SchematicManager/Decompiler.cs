using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class Decompiler
{
    public class SchematicBuilder : MonoBehaviour
    {
        public bool TryGetBlockFromType(BlockType blockType, out SchematicBlock schematicBlock) => Dict.TryGetValue(blockType, out schematicBlock);

        private readonly Dictionary<BlockType, SchematicBlock> Dict = new();

        public SchematicBuilder Init()
        {
            Dict.Add(BlockType.Empty, gameObject.AddComponent<EmptyComponent>());
            Dict.Add(BlockType.Primitive, gameObject.AddComponent<PrimitiveComponent>());
            Dict.Add(BlockType.Light, gameObject.AddComponent<LightComponent>());
            Dict.Add(BlockType.Pickup, gameObject.AddComponent<PickupComponent>());
            Dict.Add(BlockType.Workstation, gameObject.AddComponent<WorkstationComponent>());
            Dict.Add(BlockType.Teleport, gameObject.AddComponent<TeleportComponent>());
            Dict.Add(BlockType.Locker, gameObject.AddComponent<LockerComponent>());
            Dict.Add(BlockType.Text, gameObject.AddComponent<TextComponent>());
            Dict.Add(BlockType.Interactable, gameObject.AddComponent<InteractableComponent>());
            Dict.Add(BlockType.Waypoint, gameObject.AddComponent<WaypointComponent>());
            Dict.Add(BlockType.Door, gameObject.AddComponent<DoorComponent>());
            Dict.Add(BlockType.Speaker, gameObject.AddComponent<SpeakerComponent>());

            return this;
		}
	}
    
    private static SchematicBuilder _schematicBuilder;

    [MenuItem("SchematicManager/Import Schematic/JSON")]
    private static void ImportSchematicJson()
    {
        string path = EditorUtility.OpenFilePanelWithFilters("Select the .json file of the schematic", GetImportPath(), new[] { "Schematic", "json" });
        if (!string.IsNullOrEmpty(path))
            ImportJson(path, null);
    }

    [MenuItem("SchematicManager/Import Schematic/Folder")]
    private static void ImportSchematicFolder()
    {
        string path = EditorUtility.OpenFolderPanel("Select folder with the schematic", GetImportPath(), "");
        if (!string.IsNullOrEmpty(path))
            ImportFolder(path);
    }

    private static string GetImportPath()
    {
        string importPath = SchematicManager.Config.ExportPath;
        if (!Directory.Exists(importPath))
            Directory.CreateDirectory(importPath);

        return importPath;
    }

    /// <summary>
    /// Imports a schematic to the open scene.
    /// </summary>
    /// <param name="path">The folder of the schematic, its .json file or a .zip archive.</param>
    /// <param name="importedNames">Names of the imported schematics are added here. A .zip can have more than one.</param>
    /// <returns>False if there is nothing to import. The reason is in the console.</returns>
    public static bool Import(string path, List<string> importedNames)
    {
        if (Directory.Exists(path))
            return ImportFolder(path, importedNames);

        if (!File.Exists(path))
        {
            Debug.LogError($"\"{path}\" doesn't exist.");
            return false;
        }

        switch (Path.GetExtension(path).ToLowerInvariant())
        {
            case ".zip":
                return ImportZip(path, importedNames);

            case ".json":
                // Animations, rigidbodies and sounds are in the other files of the schematic's folder.
                string directory = Path.GetDirectoryName(Path.GetFullPath(path));
                return ImportJson(path, Path.GetFileName(directory) == Path.GetFileNameWithoutExtension(path) ? directory : null, importedNames);

            default:
                Debug.LogError($"\"{path}\" is not a schematic. Choose a schematic folder, a .zip or a .json file.");
                return false;
        }
    }

    private static bool ImportFolder(string path, List<string> importedNames = null)
    {
        path = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        string jsonFilePath = Path.Combine(path, $"{Path.GetFileName(path)}.json");
        if (File.Exists(jsonFilePath))
            return ImportJson(jsonFilePath, path, importedNames);

        Debug.LogError($"No json file found in the schematic directory! It should be \"{jsonFilePath}\".");
        return false;
    }

    private static bool ImportZip(string path, List<string> importedNames)
    {
        string directory = Path.Combine(Path.GetTempPath(), $"SL-CustomObjects-{Guid.NewGuid()}");

        try
        {
            System.IO.Compression.ZipFile.ExtractToDirectory(path, directory);

            // The archive can have a different name than the schematic, e.g. when it was downloaded twice.
            string[] jsonFilePaths = Directory.GetFiles(directory, "*.json", SearchOption.AllDirectories)
                .Where(x => !x.EndsWith("-Rigidbodies.json") && !x.EndsWith("-Teleports.json") && !Path.GetFileName(x).StartsWith("."))
                .ToArray();

            if (jsonFilePaths.Length == 0)
                Debug.LogError($"There is no schematic in \"{path}\".");

            bool isImported = jsonFilePaths.Length > 0;
            foreach (string jsonFilePath in jsonFilePaths)
                isImported &= ImportJson(jsonFilePath, Path.GetDirectoryName(jsonFilePath), importedNames);

            return isImported;
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, true);
        }
    }

    /// <param name="jsonFilePath">The file with the blocks.</param>
    /// <param name="directoryPath">The folder with animations, rigidbodies and sounds, or null to import only the blocks.</param>
    /// <param name="importedNames">The name of the schematic is added here if it was imported.</param>
    private static bool ImportJson(string jsonFilePath, string directoryPath, List<string> importedNames = null)
    {
        SchematicObjectDataList data = JsonConvert.DeserializeObject<SchematicObjectDataList>(File.ReadAllText(jsonFilePath));
        if (data?.Blocks == null || data.Blocks.Count == 0)
        {
            Debug.LogError($"There are no blocks in \"{jsonFilePath}\".");
            return false;
        }

        _schematicDirectoryPath = directoryPath;
        _schematicName = Path.GetFileNameWithoutExtension(jsonFilePath);
        _schematicData = data;

        PortBack();
        importedNames?.Add(Path.GetFileNameWithoutExtension(jsonFilePath));
        return true;
    }

    private static void PortBack()
    {
        _rootTransform = new GameObject(_schematicName).AddComponent<Schematic>().transform;
        _objectFromId = new Dictionary<int, Transform>(_schematicData.Blocks.Count + 1)
        {
            { _schematicData.RootObjectId, _rootTransform },
        };
        _animatedObjects = new List<(string, GameObject)>();

        System.Diagnostics.Stopwatch stopwatch = System.Diagnostics.Stopwatch.StartNew();
        Debug.Log("<color=#FFFF00>Importing schematic...</color>");

        _schematicBuilder = new GameObject("SchematicBuilder").AddComponent<SchematicBuilder>().Init();

        try
        {
            CreateRecursiveFromID(_schematicData.RootObjectId, _schematicData.Blocks, _rootTransform);
            LinkTeleports();

            if (_schematicDirectoryPath != null)
            {
                AddAnimators();
                AddRigidbodies();
                AddSounds();
            }

            Selection.activeTransform = _rootTransform;
            Debug.Log($"<color=#00FF00>Successfully imported <b>{_schematicName}</b> schematic in {stopwatch.ElapsedMilliseconds} ms!</color>");
        }
        finally
        {
            // The builder's components throw exceptions on every update if it stays in the scene.
            NullifyFields();
            Object.DestroyImmediate(_schematicBuilder.gameObject);
        }
    }

    private static void CreateRecursiveFromID(int id, List<SchematicBlockData> blocks, Transform parentGameObject)
    {
        Transform childGameObjectTransform = CreateObject(blocks.Find(c => c.ObjectId == id), parentGameObject) ?? _rootTransform; // Create the object first before creating children.
        int[] parentSchematics = blocks.Where(bl => bl.BlockType == BlockType.Schematic).Select(bl => bl.ObjectId).ToArray();

        // Gets all the ObjectIds of all the schematic blocks inside "blocks" argument.
        foreach (SchematicBlockData block in blocks.FindAll(c => c.ParentId == id))
        {
            if (parentSchematics.Contains(block.ParentId)) // The block is a child of some schematic inside "parentSchematics" array, therefore it will be skipped to avoid spawning it and its children twice.
                continue;

            CreateRecursiveFromID(block.ObjectId, blocks, childGameObjectTransform); // The child now becomes the parent
        }
    }

    private static Transform CreateObject(SchematicBlockData block, Transform rootObject)
    {
        if (block == null)
            return null;

        GameObject gameObject = null;
		if (_schematicBuilder.TryGetBlockFromType(block.BlockType, out SchematicBlock schematicBlock))
		{
			schematicBlock.Decompile(ref gameObject, block, rootObject);
			_objectFromId.Add(block.ObjectId, gameObject.transform);
		}

		if (!string.IsNullOrEmpty(block.AnimatorName))
            _animatedObjects.Add((block.AnimatorName, gameObject));

        return gameObject.transform;
    }

    // Recovering animations needs the names of all animated children, so this has to be done after creating the blocks.
    private static void AddAnimators()
    {
        foreach (IGrouping<string, GameObject> group in _animatedObjects.GroupBy(x => x.AnimatorName, x => x.GameObject))
        {
            string path = Path.Combine(_schematicDirectoryPath, group.Key);
            if (!File.Exists(path))
                continue;

            RuntimeAnimatorController controller = GetAnimatorController(path, group.ToArray());
            if (controller == null)
            {
                Debug.LogWarning($"The file \"{group.Key}\" has no animator controller. Blocks that use it won't be animated.");
                continue;
            }

            foreach (GameObject gameObject in group)
                gameObject.AddComponent<Animator>().runtimeAnimatorController = controller;
        }
    }

    private static RuntimeAnimatorController GetAnimatorController(string path, GameObject[] targets)
    {
        AssetBundle bundle = AssetBundle.LoadFromFile(path);
        if (bundle == null)
            return null;

        if (AnimationSource.TryRestore(bundle, _schematicName, out RuntimeAnimatorController controller))
            return controller;

        // Nothing to recover, e.g. the file was made from a controller that wasn't saved in the project.
        RuntimeAnimatorController builtController = bundle.LoadAllAssets<RuntimeAnimatorController>().FirstOrDefault();
        if (builtController == null)
            return null;

        string folder = AnimationSource.GetImportFolder(_schematicName, Path.GetFileName(path));
        return AnimationRecovery.TryRecover(path, folder, targets, out controller) ? controller : builtController;
    }

    private static void LinkTeleports()
    {
        TeleportComponent[] teleports = _rootTransform.GetComponentsInChildren<TeleportComponent>();

        foreach (TeleportComponent teleport in teleports)
        {
            foreach (TargetTeleport target in teleport.TargetTeleporters)
            {
                // Targets outside this schematic (e.g. map teleports) stay as a plain Id.
                target.Teleport = teleports.FirstOrDefault(x => x != teleport && x.Id == target.Id);
            }
        }
    }

    private static void AddRigidbodies()
    {
        string rigidbodyPath = Path.Combine(_schematicDirectoryPath, $"{_schematicName}-Rigidbodies.json");
        if (!File.Exists(rigidbodyPath))
            return;

        foreach (KeyValuePair<int, SerializableRigidbody> dict in JsonConvert.DeserializeObject<Dictionary<int, SerializableRigidbody>>(File.ReadAllText(rigidbodyPath)))
        {
            if (!_objectFromId[dict.Key].gameObject.TryGetComponent(out Rigidbody rigidbody))
                rigidbody = _objectFromId[dict.Key].gameObject.AddComponent<Rigidbody>();

            rigidbody.isKinematic = dict.Value.IsKinematic;
            rigidbody.useGravity = dict.Value.UseGravity;
            rigidbody.constraints = dict.Value.Constraints;
            rigidbody.mass = dict.Value.Mass;
        }
    }

    private static void AddSounds()
    {
        foreach (SchematicBlockData block in _schematicData.Blocks)
        {
            if (block.BlockType == BlockType.Speaker && block.Properties.TryGetValue("AudioFile", out object audioFile))
                _objectFromId[block.ObjectId].GetComponent<AudioSource>().clip = AudioFiles.Import(_schematicDirectoryPath, _schematicName, audioFile.ToString());
        }
    }

    private static void NullifyFields()
    {
        _rootTransform = null;
        _schematicName = null;
        _schematicDirectoryPath = null;
        _schematicData = null;
        _objectFromId = null;
        _animatedObjects = null;
        AssetBundle.UnloadAllAssetBundles(false);
    }

    private static Transform _rootTransform;
    private static string _schematicName;
    private static string _schematicDirectoryPath;
    private static SchematicObjectDataList _schematicData;
    private static Dictionary<int, Transform> _objectFromId;
    private static List<(string AnimatorName, GameObject GameObject)> _animatedObjects;
}

