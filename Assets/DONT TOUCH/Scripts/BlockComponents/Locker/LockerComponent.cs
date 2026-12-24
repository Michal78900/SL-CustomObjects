using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public class LockerComponent : SchematicBlock
{
    [Tooltip("The chance (in %) for this locker to spawn.")]
    [Range(0f, 100f)]
    public float Chance = 100f;

    [Tooltip("Turn this on to change the items, permissions and open chambers.\nWhen it is off, the locker is the same as in the game.")]
    public bool CustomSettings;

    [Tooltip("Items that can appear in this locker. Every chamber picks one of them.")]
    public List<LockerLoot> Loot = new List<LockerLoot>();

    [Tooltip("Settings of every chamber.")]
    public List<LockerChamber> ChamberSettings = new List<LockerChamber>();

    [HideInInspector]
    public LockerType LockerType;

    public override BlockType BlockType => BlockType.Locker;

    public override void Compile(SchematicBlockData block)
    {
        block.Properties = new Dictionary<string, object>
        {
            { "LockerType", LockerType },
            { "Chance", Chance },
        };

        // Without these MER keeps the default settings of the locker.
        if (CustomSettings)
        {
            block.Properties.Add("Loot", Loot);
            block.Properties.Add("Chambers", ChamberSettings);
        }

        base.Compile(block);
    }

    [ContextMenu("Load default settings")]
    private void LoadDefaultSettings()
    {
        Undo.RecordObject(this, "Load default locker settings");
        LockerDefaults.Load(this);
    }

    private void OnValidate()
    {
        if (CustomSettings && Loot.Count == 0 && ChamberSettings.Count == 0)
            LockerDefaults.Load(this);
    }
}
