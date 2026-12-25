using System;
using System.Collections.Generic;
using UnityEngine;

public class DoorComponent : SchematicBlock
{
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

    public static DoorComponent Create(DoorType doorType)
    {
        DoorComponent door = new GameObject("Door").AddComponent<DoorComponent>();
        door.DoorType = doorType;

        return door;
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
        DoorComponent door = Create((DoorType)Convert.ToInt32(block.Properties["DoorType"]));
        gameObject = door.gameObject;

        door.IsOpen = block.Properties.TryGetValue("IsOpen", out object isOpen) && Convert.ToBoolean(isOpen);
        door.IsLocked = block.Properties.TryGetValue("IsLocked", out object isLocked) && Convert.ToBoolean(isLocked);
        door.RequiredPermissions = block.Properties.TryGetValue("RequiredPermissions", out object permissions) ? (KeycardPermissions)Convert.ToInt32(permissions) : KeycardPermissions.None;
        door.RequireAll = !block.Properties.TryGetValue("RequireAll", out object requireAll) || Convert.ToBoolean(requireAll);

        base.Decompile(ref gameObject, block, parent);
    }

    private void OnDrawGizmos()
    {
        Bounds bounds = GetBounds(DoorType);
        Color color = IsLocked ? Color.red : Color.cyan;

        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = color;
        Gizmos.DrawWireCube(bounds.center, bounds.size);

        // The filled part also makes the door clickable in the scene.
        color.a = IsOpen ? 0.05f : 0.35f;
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
