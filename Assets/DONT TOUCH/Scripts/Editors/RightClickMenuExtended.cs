using UnityEditor;
using UnityEngine;

public class RightClickMenuExtended
{
	[MenuItem("GameObject/🛠️ MER Blocks/Empty (Schematic)", false, -2)]
	private static void CreateEmptyOrSchematic(MenuCommand menuCommand)
	{
		GameObject parent = Selection.activeGameObject;

		if (menuCommand.context as GameObject != null)
			parent = menuCommand.context as GameObject;

		if (parent == null)
		{
			CreateBlock(menuCommand, "Assets/Resources/Blocks/Schematic.prefab");
		}
		else
		{
			CreateBlock(menuCommand, "Assets/Resources/Blocks/Empty.prefab");
		}
	}

	#region Primitives
	[MenuItem("GameObject/🛠️ MER Blocks/Primitives/Cube", false, -1)]
	private static void CreateCube(MenuCommand menuCommand) => CreatePrimitive(menuCommand, PrimitiveToyType.Cube);

	[MenuItem("GameObject/🛠️ MER Blocks/Primitives/Sphere", false, -1)]
	private static void CreateSphere(MenuCommand menuCommand) => CreatePrimitive(menuCommand, PrimitiveToyType.Sphere);

	[MenuItem("GameObject/🛠️ MER Blocks/Primitives/Capsule", false, -1)]
	private static void CreateCapsule(MenuCommand menuCommand) => CreatePrimitive(menuCommand, PrimitiveToyType.Capsule);

	[MenuItem("GameObject/🛠️ MER Blocks/Primitives/Cylinder", false, -1)]
	private static void CreateCylinder(MenuCommand menuCommand) => CreatePrimitive(menuCommand, PrimitiveToyType.Cylinder);

	[MenuItem("GameObject/🛠️ MER Blocks/Primitives/Plane", false, -1)]
	private static void CreatePlane(MenuCommand menuCommand) => CreatePrimitive(menuCommand, PrimitiveToyType.Plane);

	[MenuItem("GameObject/🛠️ MER Blocks/Primitives/Quad", false, -1)]
	private static void CreateQuad(MenuCommand menuCommand) => CreatePrimitive(menuCommand, PrimitiveToyType.Quad);

	[MenuItem("GameObject/🛠️ MER Blocks/Primitives/Cone", false, -1)]
	private static void CreateCone(MenuCommand menuCommand) => CreatePrimitive(menuCommand, PrimitiveToyType.Cone);

	[MenuItem("GameObject/🛠️ MER Blocks/Primitives/Triangle", false, -1)]
	private static void CreateTriangle(MenuCommand menuCommand) => CreatePrimitive(menuCommand, PrimitiveToyType.Triangle);

	[MenuItem("GameObject/🛠️ MER Blocks/Primitives/Triangle Solid", false, -1)]
	private static void CreateTriangleSolid(MenuCommand menuCommand) => CreatePrimitive(menuCommand, PrimitiveToyType.TriangleSolid);

	[MenuItem("GameObject/🛠️ MER Blocks/Primitives/Triangle 90°", false, -1)]
	private static void CreateTriangle90(MenuCommand menuCommand) => CreatePrimitive(menuCommand, PrimitiveToyType.Triangle90);

	[MenuItem("GameObject/🛠️ MER Blocks/Primitives/Triangle 90° Solid", false, -1)]
	private static void CreateTriangle90Solid(MenuCommand menuCommand) => CreatePrimitive(menuCommand, PrimitiveToyType.Triangle90Solid);

	private static void CreatePrimitive(MenuCommand menuCommand, PrimitiveToyType primitiveType) => CreateBlock(menuCommand, $"Assets/Resources/Blocks/Primitives/{primitiveType}.prefab");
	#endregion

	#region Lights
	[MenuItem("GameObject/🛠️ MER Blocks/Lights/Directional", false, -1)]
	private static void CreateDirectionalLight(MenuCommand menuCommand) => CreateLight(menuCommand, LightType.Directional);

	[MenuItem("GameObject/🛠️ MER Blocks/Lights/Point", false, -1)]
	private static void CreatePointLight(MenuCommand menuCommand) => CreateLight(menuCommand, LightType.Point);

	[MenuItem("GameObject/🛠️ MER Blocks/Lights/Spot", false, -1)]
	private static void CreateSpotLight(MenuCommand menuCommand) => CreateLight(menuCommand, LightType.Spot);

	[MenuItem("GameObject/🛠️ MER Blocks/Lights/Area", false, -1)]
	private static void CreateAreaLight(MenuCommand menuCommand) => CreateLight(menuCommand, LightType.Area);

	private static void CreateLight(MenuCommand menuCommand, LightType lightType) => CreateBlock(menuCommand, $"Assets/Resources/Blocks/Lights/{lightType} Light.prefab");
	#endregion

	#region Lockers
	[MenuItem("GameObject/🛠️ MER Blocks/Lockers/Pedestal", false, -1)]
	private static void CreatePedestal(MenuCommand menuCommand) => CreateLocker(menuCommand, LockerType.PedestalScp500);

	[MenuItem("GameObject/🛠️ MER Blocks/Lockers/Large Gun Locker", false, -1)]
	private static void CreateLargeGunLocker(MenuCommand menuCommand) => CreateLocker(menuCommand, LockerType.LargeGun);

	[MenuItem("GameObject/🛠️ MER Blocks/Lockers/Rifle Rack", false, -1)]
	private static void CreateRifleRack(MenuCommand menuCommand) => CreateLocker(menuCommand, LockerType.RifleRack);

	[MenuItem("GameObject/🛠️ MER Blocks/Lockers/Misc Locker", false, -1)]
	private static void CreateMiscLocker(MenuCommand menuCommand) => CreateLocker(menuCommand, LockerType.Misc);

	[MenuItem("GameObject/🛠️ MER Blocks/Lockers/Experimental Weapon Locker", false, -1)]
	private static void CreateExperimentalWeaponLocker(MenuCommand menuCommand) => CreateLocker(menuCommand, LockerType.ExperimentalWeapon);

	[MenuItem("GameObject/🛠️ MER Blocks/Lockers/Medkit Cabinet", false, -1)]
	private static void CreateMedkitCabinet(MenuCommand menuCommand) => CreateLocker(menuCommand, LockerType.Medkit);

	[MenuItem("GameObject/🛠️ MER Blocks/Lockers/Adrenaline Cabinet", false, -1)]
	private static void CreateAdrenalineCabinet(MenuCommand menuCommand) => CreateLocker(menuCommand, LockerType.Adrenaline);

	private static void CreateLocker(MenuCommand menuCommand, LockerType lockerType) => CreateBlock(menuCommand, LockerDefaults.GetPrefabPath(lockerType));
	#endregion

	[MenuItem("GameObject/🛠️ MER Blocks/Pickup", false, -1)]
	private static void CreatePickup(MenuCommand menuCommand) => CreateBlock(menuCommand, "Assets/Resources/Blocks/Pickup.prefab");

	[MenuItem("GameObject/🛠️ MER Blocks/Workstation", false, -1)]
	private static void CreateWorkstation(MenuCommand menuCommand) => CreateBlock(menuCommand, "Assets/Resources/Blocks/Workstation.prefab");

	[MenuItem("GameObject/🛠️ MER Blocks/Teleport", false, -1)]
	private static void CreateTeleport(MenuCommand menuCommand) => CreateBlock(menuCommand, "Assets/Resources/Blocks/Teleporter.prefab");

	[MenuItem("GameObject/🛠️ MER Blocks/Text", false, -1)]
	private static void CreateText(MenuCommand menuCommand) => CreateBlock(menuCommand, "Assets/Resources/Blocks/Text.prefab");

	[MenuItem("GameObject/🛠️ MER Blocks/Interactable", false, -1)]
	private static void CreateInteractable(MenuCommand menuCommand) => CreateBlock(menuCommand, "Assets/Resources/Blocks/Interactable.prefab");

	[MenuItem("GameObject/🛠️ MER Blocks/Waypoint", false, -1)]
	private static void CreateWaypoint(MenuCommand menuCommand) => CreateBlock(menuCommand, "Assets/Resources/Blocks/Waypoint.prefab");

	private static void CreateBlock(MenuCommand menuCommand, string prefabPath)
	{
		GameObject instance = SchematicBlock.Create<GameObject>(prefabPath);
		if (instance == null)
			return;

		GameObject parent = Selection.activeGameObject;

		if (menuCommand.context as GameObject != null)
			parent = menuCommand.context as GameObject;

		GameObjectUtility.SetParentAndAlign(instance, parent);

		Undo.RegisterCreatedObjectUndo(instance, $"Create {instance.name}");

		Selection.activeGameObject = instance;
	}
}
