using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Default loot and permissions of the lockers, copied from the game (SL 15.0).
/// </summary>
public static class LockerDefaults
{
    public static void Load(LockerComponent locker)
    {
        // 0 fills all chambers.
        locker.MinChambersToFill = 0;
        locker.MaxChambersToFill = 0;

        switch (locker.LockerType)
        {
            case LockerType.LargeGun:
                locker.Loot = new List<LockerLoot>
                {
                    Item(ItemType.GrenadeHE, 2, 1, 2, 1),
                    Item(ItemType.GrenadeFlash, 1, 1, 3, 1),
                    Item(ItemType.GunCrossvec, 2, 1, 1, 0),
                    Item(ItemType.GunFSP9, 2, 1, 1, 0),
                    Item(ItemType.GunCOM18, 1, 1, 1, 0),
                    Item(ItemType.ArmorCombat, 2, 1, 1, 0),
                    Item(ItemType.ArmorLight, 1, 1, 1, 0),
                    Item(ItemType.ArmorHeavy, 1, 1, 1, 0),
                    Item(ItemType.Ammo9x19, 3, 1, 6, 1),
                    Item(ItemType.Ammo556x45, 1, 1, 2, 0),
                    Item(ItemType.Medkit, 1, 1, 1, 2),
                    Item(ItemType.Radio, 1, 1, 1, 1),
                    Item(ItemType.Painkillers, 1, 1, 3, 1),
                    Item(ItemType.Coin, 1, 1, 20, 0),
                };
                locker.ChamberSettings = new List<LockerChamber>
                {
                    Chamber(KeycardPermissions.ArmoryLevelTwo, ItemType.GunCrossvec, ItemType.GunFSP9, ItemType.GunCOM18, ItemType.ArmorLight, ItemType.ArmorCombat, ItemType.ArmorHeavy),
                    Chamber(KeycardPermissions.ArmoryLevelTwo, ItemType.GunCrossvec, ItemType.GunFSP9, ItemType.GunCOM18, ItemType.ArmorLight, ItemType.ArmorCombat, ItemType.ArmorHeavy),
                    Chamber(KeycardPermissions.ArmoryLevelTwo, ItemType.GunCrossvec, ItemType.GunFSP9, ItemType.GunCOM18, ItemType.ArmorLight, ItemType.ArmorCombat, ItemType.ArmorHeavy),
                    Chamber(KeycardPermissions.ArmoryLevelTwo, ItemType.GunCrossvec, ItemType.GunFSP9, ItemType.GunCOM18, ItemType.ArmorLight, ItemType.ArmorCombat, ItemType.ArmorHeavy),
                    Chamber(KeycardPermissions.ArmoryLevelTwo, ItemType.GunCrossvec, ItemType.GunFSP9, ItemType.GunCOM18, ItemType.ArmorLight, ItemType.ArmorCombat, ItemType.ArmorHeavy),
                    Chamber(KeycardPermissions.ArmoryLevelOne, ItemType.Ammo9x19, ItemType.Ammo556x45, ItemType.GrenadeHE, ItemType.GrenadeFlash),
                    Chamber(KeycardPermissions.ArmoryLevelOne, ItemType.Ammo9x19, ItemType.Ammo556x45, ItemType.GrenadeHE, ItemType.GrenadeFlash),
                    Chamber(KeycardPermissions.ArmoryLevelOne, ItemType.Ammo9x19, ItemType.Ammo556x45, ItemType.GrenadeHE, ItemType.GrenadeFlash),
                    Chamber(KeycardPermissions.ArmoryLevelOne, ItemType.Ammo9x19, ItemType.Ammo556x45, ItemType.GrenadeHE, ItemType.GrenadeFlash),
                    Chamber(KeycardPermissions.None, ItemType.Medkit, ItemType.Radio, ItemType.Painkillers, ItemType.Coin),
                };
                break;

            case LockerType.RifleRack:
                locker.Loot = new List<LockerLoot>
                {
                    Item(ItemType.GunE11SR, 1, 1, 1, 0),
                    Item(ItemType.Ammo556x45, 10, 1, 1, 0),
                    Item(ItemType.GrenadeHE, 10, 1, 1, 0),
                };
                locker.ChamberSettings = new List<LockerChamber>
                {
                    Chamber(KeycardPermissions.ArmoryLevelTwo, ItemType.GunE11SR),
                    Chamber(KeycardPermissions.None, ItemType.Ammo556x45),
                    Chamber(KeycardPermissions.None, ItemType.Ammo556x45),
                    Chamber(KeycardPermissions.None, ItemType.Ammo556x45),
                    Chamber(KeycardPermissions.None, ItemType.Ammo556x45),
                    Chamber(KeycardPermissions.None, ItemType.GrenadeHE),
                    Chamber(KeycardPermissions.None, ItemType.GrenadeHE),
                };
                break;

            case LockerType.Misc:
                locker.MinChambersToFill = 2;
                locker.MaxChambersToFill = 5;
                locker.Loot = new List<LockerLoot>
                {
                    Item(ItemType.KeycardJanitor, 1, 1, 1, 1),
                    Item(ItemType.KeycardScientist, 2, 1, 1, 2),
                    Item(ItemType.KeycardZoneManager, 2, 1, 1, 2),
                    Item(ItemType.Painkillers, 2, 1, 3, 1),
                    Item(ItemType.Radio, 1, 1, 1, 0),
                    Item(ItemType.Coin, 1, 1, 4, 0),
                    Item(ItemType.Medkit, 1, 1, 1, 1),
                    Item(ItemType.Flashlight, 2, 1, 1, 1),
                };
                locker.ChamberSettings = new List<LockerChamber>
                {
                    Chamber(KeycardPermissions.None),
                    Chamber(KeycardPermissions.None),
                    Chamber(KeycardPermissions.None, ItemType.KeycardJanitor, ItemType.KeycardScientist, ItemType.KeycardZoneManager, ItemType.Medkit, ItemType.Painkillers),
                    Chamber(KeycardPermissions.None, ItemType.KeycardJanitor, ItemType.KeycardScientist, ItemType.KeycardZoneManager, ItemType.Medkit, ItemType.Painkillers),
                    Chamber(KeycardPermissions.None, ItemType.KeycardJanitor, ItemType.KeycardScientist, ItemType.KeycardZoneManager, ItemType.Medkit, ItemType.Painkillers),
                    Chamber(KeycardPermissions.None, ItemType.KeycardJanitor, ItemType.KeycardScientist, ItemType.KeycardZoneManager, ItemType.Medkit, ItemType.Painkillers),
                };
                break;

            case LockerType.Medkit:
                locker.Loot = new List<LockerLoot>
                {
                    Item(ItemType.Medkit, 1, 1, 1, 0),
                    Item(ItemType.Adrenaline, 0, 1, 1, 0),
                    Item(ItemType.Painkillers, 2, 0, 2, 0),
                };
                locker.ChamberSettings = new List<LockerChamber>
                {
                    Chamber(KeycardPermissions.None, ItemType.Medkit),
                    Chamber(KeycardPermissions.None, ItemType.Adrenaline),
                    Chamber(KeycardPermissions.None, ItemType.Painkillers),
                };
                break;

            case LockerType.Adrenaline:
                locker.Loot = new List<LockerLoot>
                {
                    Item(ItemType.Medkit, 1, 1, 1, 0),
                    Item(ItemType.Adrenaline, 1, 1, 1, 0),
                    Item(ItemType.Painkillers, 0, 0, 2, 0),
                };
                locker.ChamberSettings = new List<LockerChamber>
                {
                    Chamber(KeycardPermissions.None, ItemType.Medkit),
                    Chamber(KeycardPermissions.None, ItemType.Adrenaline),
                    Chamber(KeycardPermissions.None, ItemType.Painkillers),
                };
                break;

            case LockerType.ExperimentalWeapon:
                locker.Loot = new List<LockerLoot>
                {
                    Item(ItemType.ParticleDisruptor, 1, 1, 0, 1),
                    Item(ItemType.Jailbird, 1, 1, 0, 1),
                };
                locker.ChamberSettings = new List<LockerChamber>
                {
                    Chamber(KeycardPermissions.ArmoryLevelThree),
                };
                break;

            default:
                locker.Loot = new List<LockerLoot> { Item(GetPedestalItem(locker.LockerType), 1, 1, 1, 0) };
                locker.ChamberSettings = new List<LockerChamber> { Chamber(KeycardPermissions.Checkpoints | KeycardPermissions.ContainmentLevelTwo) };
                break;
        }
    }

    /// <summary>
    /// Gets the path to the locker prefab, or null if there is no model for this type yet.
    /// </summary>
    public static string GetPrefabPath(LockerType lockerType)
    {
        string prefabName = lockerType switch
        {
            LockerType.LargeGun => "LargeGunLocker",
            LockerType.RifleRack => "RifleRack",
            LockerType.Misc => "MiscLocker",
            LockerType.Medkit => "CabinetMedkit",
            LockerType.Adrenaline => "CabinetAdrenaline",
            LockerType.ExperimentalWeapon => "ExperimentalWeaponLocker",
            _ => IsPedestal(lockerType) ? "Pedestal" : null,
        };

        return prefabName != null ? $"Assets/Resources/Blocks/Lockers/{prefabName}.prefab" : null;
    }

    /// <summary>
    /// Gets the names of the chambers, in the same order as in the game.
    /// </summary>
    public static string[] GetChamberNames(LockerType lockerType)
    {
        return lockerType switch
        {
            LockerType.LargeGun => new[]
            {
                "Large door 1", "Large door 2", "Large door 3", "Large door 4", "Large door 5",
                "Small door 1", "Small door 2", "Small door 3", "Small door 4",
                "Drawer",
            },
            LockerType.RifleRack => new[] { "Rifle", "Ammo 1", "Ammo 2", "Ammo 3", "Ammo 4", "Grenade 1", "Grenade 2" },
            LockerType.Misc => new[] { "Door 1", "Door 2", "Shelf 1", "Shelf 2", "Shelf 3", "Shelf 4" },
            LockerType.Medkit => new[] { "Medkit", "Adrenaline", "Painkillers" },
            LockerType.Adrenaline => new[] { "Medkit", "Adrenaline", "Painkillers" },
            LockerType.ExperimentalWeapon => new[] { "Weapon" },
            _ => new[] { "Item" },
        };
    }

    public static bool IsPedestal(LockerType lockerType) => lockerType is LockerType.Pedestal or LockerType.PedestalRounded || GetPedestalItem(lockerType) != ItemType.None;

    public static ItemType GetPedestalItem(LockerType lockerType)
    {
        return lockerType switch
        {
            LockerType.PedestalScp500 => ItemType.SCP500,
            LockerType.PedestalScp018 => ItemType.SCP018,
            LockerType.PedestalScp207 => ItemType.SCP207,
            LockerType.PedestalScp244 => ItemType.SCP244a,
            LockerType.PedestalScp268 => ItemType.SCP268,
            LockerType.PedestalScp1853 => ItemType.SCP1853,
            LockerType.PedestalScp2176 => ItemType.SCP2176,
            LockerType.PedestalScp1576 => ItemType.SCP1576,
            LockerType.PedestalAntiScp207 => ItemType.AntiSCP207,
            LockerType.PedestalScp1344 => ItemType.SCP1344,
            LockerType.PedestalScp1509 => ItemType.SCP1509,
            _ => ItemType.None,
        };
    }

    private static LockerLoot Item(ItemType item, int uses, int min, int max, int points) => new LockerLoot
    {
        TargetItem = item,
        RemainingUses = uses,
        MinPerChamber = min,
        MaxPerChamber = max,
        ProbabilityPoints = points,
    };

    private static LockerChamber Chamber(KeycardPermissions permissions, params ItemType[] items) => new LockerChamber
    {
        AcceptableItems = items.ToList(),
        RequiredPermissions = permissions,
    };
}
