using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;

[ExecuteInEditMode]
public class TeleportComponent : SchematicBlock
{
    public override BlockType BlockType => BlockType.Teleport;

    [Tooltip("Unique ID of this teleport. Map teleports and other schematic teleports can use it as a target.")]
    public string Id;

    public TargetTeleport[] TargetTeleporters = Array.Empty<TargetTeleport>();

    [Min(0f)]
    public float Cooldown = 10f;

    public override void Compile(SchematicBlockData block)
    {
        if (!ValidateList(TargetTeleporters, out string error))
            throw new Exception($"The target teleport list of {name} is invalid: {error}");

        block.Properties = new Dictionary<string, object>
        {
            { "Id", Id },
            { "Targets", TargetTeleporters.Select(x => x.Teleport != null ? x.Teleport.Id : x.Id).ToList() },
            { "Cooldown", Cooldown },
        };

        base.Compile(block);
    }

    public override void Decompile(ref GameObject gameObject, SchematicBlockData block, Transform parent)
    {
        TeleportComponent teleport = Instantiate(AssetDatabase.LoadAssetAtPath<TeleportComponent>("Assets/Resources/Blocks/Teleporter.prefab"));
        gameObject = teleport.gameObject;

        teleport.Id = block.Properties != null && block.Properties.TryGetValue("Id", out object id) ? Convert.ToString(id) : null;
        teleport.Cooldown = block.Properties != null && block.Properties.TryGetValue("Cooldown", out object cooldown) ? Convert.ToSingle(cooldown) : 10f;

        // Teleport references are linked by Decompiler once every block exists.
        teleport.TargetTeleporters = block.Properties != null && block.Properties.TryGetValue("Targets", out object targets) && targets is IEnumerable<object> targetList
            ? targetList.Select(x => new TargetTeleport { Id = Convert.ToString(x) }).ToArray()
            : Array.Empty<TargetTeleport>();

        base.Decompile(ref gameObject, block, parent);
    }

    [ContextMenu("Regenerate Id")]
    private void RegenerateId()
    {
        Undo.RecordObject(this, "Regenerate teleport Id");
        Id = NewId();
    }

    private static string NewId() => Guid.NewGuid().ToString("N").Substring(0, 8);

    private MeshFilter _filter;
    private MeshRenderer _renderer;

    private void Awake()
    {
        TryGetComponent(out _filter);
        TryGetComponent(out _renderer);
    }

    private void Update()
    {
        if (_filter != null)
            _filter.hideFlags = HideFlags.HideInInspector;

        if (_renderer != null)
            _renderer.hideFlags = HideFlags.HideInInspector;

        if (string.IsNullOrEmpty(Id))
            Id = NewId();

        if (TargetTeleporters == null)
            return;

        foreach (TargetTeleport teleport in TargetTeleporters)
        {
            if (teleport != null && teleport.Teleport != null)
                teleport.Id = teleport.Teleport.Id;
        }
    }

    private bool ValidateList(TargetTeleport[] array, out string error)
    {
        HashSet<string> ids = new HashSet<string>();

        foreach (TargetTeleport target in array)
        {
            string targetId = target?.Teleport != null ? target.Teleport.Id : target?.Id;

            if (string.IsNullOrEmpty(targetId))
            {
                error = "one of the targets is empty.";
                return false;
            }

            if (target.Teleport == this || targetId == Id)
            {
                error = "the teleport targets itself.";
                return false;
            }

            if (!ids.Add(targetId))
            {
                error = $"target {targetId} is listed more than once.";
                return false;
            }
        }

        error = null;
        return true;
    }
}

[Serializable]
public class TargetTeleport
{
    [Tooltip("ID of the target teleport. Filled in automatically when Teleport is set. " +
             "Can also be the ID of a teleport outside this schematic, for example a map teleport.")]
    public string Id;

    [JsonIgnore] [Tooltip("Drag and drop target teleporter here.")]
    public TeleportComponent Teleport;
}
