using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[SelectionBase]
public class DoorComponent : SchematicBlock
{
    // Children with the model. Every door prefab has both, so changing the type only swaps meshes and materials.
    public const string FrameName = "Frame";
    public const string LeafName = "Door";

    [Tooltip("Which door from the game to use.")]
    public DoorType DoorType = DoorType.Lcz;

    [Tooltip("Whether the door is open from the start.")]
    public bool IsOpen;

    [Tooltip("Whether the door is locked. Players can't open or close a locked door.")]
    public bool IsLocked;

    [Tooltip("Permissions needed to open this door. None lets everyone open it.")]
    public KeycardPermissions RequiredPermissions = KeycardPermissions.None;

    [Tooltip("On: the player needs all of the selected permissions.\nOff: any one of them is enough.")]
    public bool RequireAll = true;

    public override BlockType BlockType => BlockType.Door;

    public static string GetPrefabPath(DoorType doorType) => $"Assets/Resources/Blocks/Doors/{doorType}.prefab";

    public static DoorComponent Create(DoorType doorType)
    {
        DoorComponent door = Create<DoorComponent>(GetPrefabPath(doorType));

        // The type can be changed later, so it's not a part of the name.
        if (door != null)
            door.name = "Door";

        return door;
    }

    /// <summary>
    /// Shows the model of the current <see cref="DoorType"/>. The door itself is hidden when it's open.
    /// </summary>
    public void UpdateModel()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GetPrefabPath(DoorType));
        if (prefab == null)
        {
            Debug.LogError($"{GetPrefabPath(DoorType)} not found.");
            return;
        }

        CopyModel(prefab.transform, FrameName, true);
        CopyModel(prefab.transform, LeafName, !IsOpen);
    }

    private void CopyModel(Transform prefab, string childName, bool isVisible)
    {
        Transform source = prefab.Find(childName);
        Transform target = transform.Find(childName);

        // The user could have deleted the model.
        if (source == null || target == null || !target.TryGetComponent(out MeshFilter filter) || !target.TryGetComponent(out MeshRenderer renderer))
            return;

        filter.sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
        renderer.sharedMaterials = source.GetComponent<MeshRenderer>().sharedMaterials;
        renderer.enabled = isVisible;
    }

    public override void Compile(SchematicBlockData block)
    {
        block.Properties = new Dictionary<string, object>
        {
            { "DoorType", DoorType },
            { "IsOpen", IsOpen },
            { "IsLocked", IsLocked },
            { "RequiredPermissions", RequiredPermissions.RemoveUndefined() },
            { "RequireAll", RequireAll },
        };

        base.Compile(block);
    }

    public override void Decompile(ref GameObject gameObject, SchematicBlockData block, Transform parent)
    {
        DoorType doorType = (DoorType)Convert.ToInt32(block.Properties["DoorType"]);
        if (!Enum.IsDefined(typeof(DoorType), doorType))
        {
            Debug.LogWarning($"Door \"{block.Name}\" has an unknown type ({doorType}). It was imported as an LCZ door.");
            doorType = DoorType.Lcz;
        }

        DoorComponent door = Create(doorType);
        gameObject = door.gameObject;

        door.IsOpen = block.Properties.TryGetValue("IsOpen", out object isOpen) && Convert.ToBoolean(isOpen);
        door.IsLocked = block.Properties.TryGetValue("IsLocked", out object isLocked) && Convert.ToBoolean(isLocked);
        door.RequiredPermissions = block.Properties.TryGetValue("RequiredPermissions", out object permissions) ? (KeycardPermissions)Convert.ToInt32(permissions) : KeycardPermissions.None;
        door.RequireAll = !block.Properties.TryGetValue("RequireAll", out object requireAll) || Convert.ToBoolean(requireAll);
        door.UpdateModel();

        base.Decompile(ref gameObject, block, parent);
    }

    private void OnDrawGizmos()
    {
        if (!IsOpen && !IsLocked)
            return;

        Bounds bounds = GetBounds(DoorType);
        Color color = IsLocked ? Color.red : Color.cyan;

        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = color;
        Gizmos.DrawWireCube(bounds.center, bounds.size);

        if (!IsOpen)
            return;

        // An open door has no visible model in the middle, so this makes it clickable in the scene.
        color.a = 0.05f;
        Gizmos.color = color;
        Gizmos.DrawCube(bounds.center, bounds.size);
    }

    /// <summary>
    /// Size and position of the door frame, read from the game files (SL 15.0).
    /// </summary>
    private static Bounds GetBounds(DoorType doorType)
    {
        return doorType switch
        {
            DoorType.Bulkdoor => MinMax(-2.91f, -0.65f, 2.91f, 3.86f, 0.66f),
            DoorType.Gate or DoorType.GateKeycard => MinMax(-3.23f, -0.34f, 3.23f, 4.24f, 0.34f),
            // Two doors next to each other, turned sideways and away from the center.
            DoorType.CheckpointGate => MinMax(0.86f, -3.58f, 1.06f, 2.47f, 1.31f),
            DoorType.Prison => MinMax(-0.91f, -0.26f, 1.06f, 2.48f, -0.04f),
            DoorType.SzExterior or DoorType.SzInterior => MinMax(-1.11f, -0.28f, 1.11f, 2.49f, 0.28f),
            DoorType.SzExteriorDouble => MinMax(-2.16f, -0.28f, 2.16f, 2.51f, 0.28f),
            DoorType.GarageYellow or DoorType.GarageWhite or DoorType.GarageWhiteTall => MinMax(-2.03f, -0.15f, 2.03f, 4.3f, 0.05f),
            DoorType.Scp914 => MinMax(-0.77f, -0.08f, 0.77f, 2.44f, 0.05f),
            _ => MinMax(-1.04f, -0.2f, 1.04f, 2.48f, 0.2f),
        };
    }

    private static Bounds MinMax(float minX, float minZ, float maxX, float maxY, float maxZ)
    {
        Bounds bounds = new Bounds();
        bounds.SetMinMax(new Vector3(minX, 0f, minZ), new Vector3(maxX, maxY, maxZ));

        return bounds;
    }
}
