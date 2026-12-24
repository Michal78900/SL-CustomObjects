using System;
using UnityEngine;

/// <summary>
/// An item that can appear in the locker. The field names must match SerializableLockerLoot in MER.
/// </summary>
[Serializable]
public class LockerLoot
{
    [Tooltip("The item to spawn. Use None to leave a chamber empty from time to time.")]
    public ItemType TargetItem = ItemType.None;

    [Tooltip("How many chambers can get this item.")]
    [Min(0)]
    public int RemainingUses = 1;

    [Tooltip("The lowest number of items in one chamber.")]
    [Min(0)]
    public int MinPerChamber = 1;

    [Tooltip("The highest number of items in one chamber.")]
    [Min(0)]
    public int MaxPerChamber = 1;

    [Tooltip("The higher the number, the more often this item is picked. An item with 0 can still be picked.")]
    [Min(0)]
    public int ProbabilityPoints = 1;
}
