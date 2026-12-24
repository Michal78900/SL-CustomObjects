using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Settings of one chamber. The field names must match SerializableLockerChamber in MER.
/// </summary>
[Serializable]
public class LockerChamber
{
    [Tooltip("Items from Loot that can appear in this chamber. An empty list accepts every item.")]
    public List<ItemType> AcceptableItems = new List<ItemType>();

    [Tooltip("Permissions needed to open this chamber. The player needs all of them.")]
    public KeycardPermissions RequiredPermissions = KeycardPermissions.None;

    [Tooltip("Whether the chamber is open from the start.")]
    public bool IsOpen;
}
