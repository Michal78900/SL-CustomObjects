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

            return this;
		}
	}
    
    private static SchematicBuilder _schematicBuilder;

    [MenuItem("SchematicManager/Import Schematic/JSON")]
    private static void ImportSchematicJson()
    {
        string importPath = SchematicManager.Config.ExportPath;
        if (!Directory.Exists(importPath))
            Directory.CreateDirectory(importPath);

        string jsonFilePath = EditorUtility.OpenFilePanelWithFilters("Select json with the schemaitc", importPath, new string[] { "Schematic", "json" });
        if (string.IsNullOrEmpty(jsonFilePath))
        {
            Debug.LogError("Invalid schematic file. Path is empty.");
            return;
        }

        _schematicDirectoryPath = null;
        _schematicName = Path.GetFileNameWithoutExtension(jsonFilePath);
        _schematicData = JsonConvert.DeserializeObject<SchematicObjectDataList>(File.ReadAllText(jsonFilePath));

        PortBack();
    }

    [MenuItem("SchematicManager/Import Schematic/Folder")]
    private static void ImportSchematicFolder()
    {
        string importPath = SchematicManager.Config.ExportPath;
        if (!Directory.Exists(importPath))
            Directory.CreateDirectory(importPath);

        _schematicDirectoryPath = EditorUtility.OpenFolderPanel("Select folder with the schematic", importPath, "");
        if (string.IsNullOrEmpty(_schematicDirectoryPath))
        {
            Debug.LogError("Invalid schematic directory. Path is empty.");
            return;
        }

        _schematicName = Path.GetFileNameWithoutExtension(_schematicDirectoryPath);
        string jsonFilePath = Path.Combine(_schematicDirectoryPath, $"{_schematicName}.json");
        if (!File.Exists(jsonFilePath))
        {
            Debug.LogError("No json file found in the schematic directory!");
            return;
        }

        _schematicData = JsonConvert.DeserializeObject<SchematicObjectDataList>(File.ReadAllText(jsonFilePath));

        PortBack();
    }

    private static void PortBack()
    {
        _rootTransform = new GameObject(_schematicName).AddComponent<Schematic>().transform;
        _objectFromId = new Dictionary<int, Transform>(_schematicData.Blocks.Count + 1)
        {
            { _schematicData.RootObjectId, _rootTransform },
        };
        _animatorControllers = new Dictionary<string, RuntimeAnimatorController>();

        System.Diagnostics.Stopwatch stopwatch = System.Diagnostics.Stopwatch.StartNew();
        Debug.Log("<color=#FFFF00>Importing schematic...</color>");

        _schematicBuilder = new GameObject("SchematicBuilder").AddComponent<SchematicBuilder>().Init();

        try
        {
            CreateRecursiveFromID(_schematicData.RootObjectId, _schematicData.Blocks, _rootTransform);
            LinkTeleports();

            if (_schematicDirectoryPath != null)
                AddRigidbodies();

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

		if (_schematicDirectoryPath != null && TryGetAnimatorController(block.AnimatorName, out RuntimeAnimatorController animatorController))
            gameObject.AddComponent<Animator>().runtimeAnimatorController = animatorController;

        return gameObject.transform;
    }

    private static bool TryGetAnimatorController(string animatorName, out RuntimeAnimatorController animatorController)
    {
        animatorController = null;

        if (string.IsNullOrEmpty(animatorName))
            return false;

        // Blocks can share a controller, and its bundle can't be loaded twice.
        if (_animatorControllers.TryGetValue(animatorName, out animatorController))
            return animatorController != null;

        string path = Path.Combine(_schematicDirectoryPath, animatorName);
        if (!File.Exists(path))
            return false;

        AssetBundle bundle = AssetBundle.LoadFromFile(path);
        if (bundle != null && !AnimationSource.TryRestore(bundle, _schematicName, out animatorController))
            animatorController = bundle.LoadAllAssets<RuntimeAnimatorController>().FirstOrDefault();

        if (animatorController == null)
            Debug.LogWarning($"The file \"{animatorName}\" has no animator controller. Blocks that use it won't be animated.");

        _animatorControllers.Add(animatorName, animatorController);
        return animatorController != null;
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

    private static void NullifyFields()
    {
        _rootTransform = null;
        _schematicName = null;
        _schematicDirectoryPath = null;
        _schematicData = null;
        _objectFromId = null;
        _animatorControllers = null;
        AssetBundle.UnloadAllAssetBundles(false);
    }

    private static Transform _rootTransform;
    private static string _schematicName;
    private static string _schematicDirectoryPath;
    private static SchematicObjectDataList _schematicData;
    private static Dictionary<int, Transform> _objectFromId;
    private static Dictionary<string, RuntimeAnimatorController> _animatorControllers;
}

