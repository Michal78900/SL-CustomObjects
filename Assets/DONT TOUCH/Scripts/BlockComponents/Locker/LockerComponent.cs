using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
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

    [Tooltip("The lowest number of chambers that get items. Set to 0 to fill all of them.")]
    public int MinChambersToFill;

    [Tooltip("The highest number of chambers that get items.")]
    public int MaxChambersToFill;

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
            foreach (LockerChamber chamber in ChamberSettings)
                chamber.RequiredPermissions = chamber.RequiredPermissions.RemoveUndefined();

            block.Properties.Add("Loot", Loot);
            block.Properties.Add("Chambers", ChamberSettings);
            block.Properties.Add("MinChambersToFill", MinChambersToFill);
            block.Properties.Add("MaxChambersToFill", MaxChambersToFill);
        }

        base.Compile(block);
    }

    public override void Decompile(ref GameObject gameObject, SchematicBlockData block, Transform parent)
    {
        LockerType lockerType = (LockerType)Convert.ToInt32(block.Properties["LockerType"]);
        string prefabPath = LockerDefaults.GetPrefabPath(lockerType);

        LockerComponent locker;
        if (prefabPath != null)
        {
            locker = Create<LockerComponent>(prefabPath);
        }
        else
        {
            Debug.LogWarning($"Locker \"{block.Name}\" ({lockerType}) has no model. It was imported as an empty object with the same settings.");
            locker = new GameObject().AddComponent<LockerComponent>();
        }

        gameObject = locker.gameObject;
        locker.LockerType = lockerType;

        if (!locker.ReadSettings(block.Properties))
            Debug.LogWarning($"Locker \"{block.Name}\" uses an old format. It was imported with the default settings.");

        base.Decompile(ref gameObject, block, parent);
    }

    /// <returns>False if the settings are in a format that is no longer supported.</returns>
    private bool ReadSettings(Dictionary<string, object> properties)
    {
        Chance = properties.TryGetValue("Chance", out object chance) ? Convert.ToSingle(chance) : 100f;

        // Lockers with default settings don't have this key.
        if (!properties.TryGetValue("Chambers", out object chambers))
            return true;

        // SL-CustomObjects 2026.12.20 and older saved chambers as a dictionary.
        if (chambers is not JArray chamberArray)
            return false;

        CustomSettings = true;
        ChamberSettings = chamberArray.ToObject<List<LockerChamber>>();
        Loot = properties.TryGetValue("Loot", out object loot) && loot is JArray lootArray ? lootArray.ToObject<List<LockerLoot>>() : new List<LockerLoot>();
        MinChambersToFill = properties.TryGetValue("MinChambersToFill", out object min) ? Convert.ToInt32(min) : 0;
        MaxChambersToFill = properties.TryGetValue("MaxChambersToFill", out object max) ? Convert.ToInt32(max) : 0;
        return true;
    }

    [ContextMenu("Reset to default settings")]
    public void ResetToDefaultSettings()
    {
        Undo.RecordObject(this, "Reset locker to default settings");
        LockerDefaults.Load(this);
    }

    private void OnValidate()
    {
        if (CustomSettings && Loot.Count == 0 && ChamberSettings.Count == 0)
            LockerDefaults.Load(this);
    }
}
