namespace DONT_TOUCH.Scripts.Editors
{
    using System;
    using System.Linq;
    using UnityEditor;
    using UnityEngine;

    [CustomEditor(typeof(LockerComponent))]
    public class LockerEditor : Editor
    {
        private static readonly LockerType[] PedestalTypes = ((LockerType[])Enum.GetValues(typeof(LockerType))).Where(LockerDefaults.IsPedestal).ToArray();
        private static readonly string[] PedestalNames = PedestalTypes.Select(x => x.ToString().Replace("Pedestal", string.Empty)).ToArray();

        public override void OnInspectorGUI()
        {
            LockerComponent locker = (LockerComponent)target;
            serializedObject.Update();

            if (LockerDefaults.IsPedestal(locker.LockerType))
                DrawPedestalType(locker);
            else
                EditorGUILayout.LabelField("Type", ObjectNames.NicifyVariableName(locker.LockerType.ToString()));

            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(LockerComponent.Chance)));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(LockerComponent.CustomSettings)));

            if (locker.CustomSettings)
            {
                EditorGUILayout.Space();
                EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(LockerComponent.Loot)));
                EditorGUILayout.Space();
                DrawChambers(locker);
            }

            serializedObject.ApplyModifiedProperties();

            if (!locker.CustomSettings)
                return;

            EditorGUILayout.Space();
            if (GUILayout.Button("Load default settings"))
                locker.LoadDefaultSettings();
        }

        // All pedestals share one prefab here. In the game they differ in the default item and slightly in the model.
        private void DrawPedestalType(LockerComponent locker)
        {
            int current = Array.IndexOf(PedestalTypes, locker.LockerType);
            int selected = EditorGUILayout.Popup(new GUIContent("Pedestal Type", "Which pedestal from the game to use. To put any other item inside, turn on Custom Settings and change Loot."), current, PedestalNames);
            if (selected == current)
                return;

            Undo.RecordObject(locker, "Change pedestal type");

            // Replace only the default item. Items chosen by the user stay.
            if (locker.Loot.Count == 1 && locker.Loot[0].TargetItem == LockerDefaults.GetPedestalItem(locker.LockerType))
                locker.Loot[0].TargetItem = LockerDefaults.GetPedestalItem(PedestalTypes[selected]);

            locker.LockerType = PedestalTypes[selected];

            PrefabUtility.RecordPrefabInstancePropertyModifications(locker);
            serializedObject.Update();
        }

        private void DrawChambers(LockerComponent locker)
        {
            EditorGUILayout.LabelField("Chambers", EditorStyles.boldLabel);

            SerializedProperty chambers = serializedObject.FindProperty(nameof(LockerComponent.ChamberSettings));
            string[] names = LockerDefaults.GetChamberNames(locker.LockerType);

            if (chambers.arraySize != names.Length)
                EditorGUILayout.HelpBox($"This locker has {names.Length} chambers, but {chambers.arraySize} are set. Load the default settings to fix it.", MessageType.Warning);

            for (int i = 0; i < Mathf.Min(chambers.arraySize, names.Length); i++)
            {
                SerializedProperty chamber = chambers.GetArrayElementAtIndex(i);
                EditorGUILayout.PropertyField(chamber, new GUIContent(names[i]), true);

                if (i < locker.ChamberSettings.Count && IsAlwaysEmpty(locker, locker.ChamberSettings[i]))
                    EditorGUILayout.HelpBox($"{names[i]} will always be empty, because none of its items are in Loot.", MessageType.Info);
            }
        }

        private static bool IsAlwaysEmpty(LockerComponent locker, LockerChamber chamber)
        {
            // None alone is the way to leave a chamber empty on purpose.
            if (chamber.AcceptableItems.Count > 0 && chamber.AcceptableItems.All(x => x == ItemType.None))
                return false;

            return !locker.Loot.Any(x => x.RemainingUses > 0 && (chamber.AcceptableItems.Count == 0 || chamber.AcceptableItems.Contains(x.TargetItem)));
        }
    }

    /// <summary>
    /// Shows the item and its count as the name of the list element.
    /// </summary>
    [CustomPropertyDrawer(typeof(LockerLoot))]
    public class LockerLootDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            ItemType item = (ItemType)property.FindPropertyRelative(nameof(LockerLoot.TargetItem)).intValue;
            int min = property.FindPropertyRelative(nameof(LockerLoot.MinPerChamber)).intValue;
            int max = property.FindPropertyRelative(nameof(LockerLoot.MaxPerChamber)).intValue;
            string count = max > min ? $"{min}-{max}" : min.ToString();

            EditorGUI.PropertyField(position, property, new GUIContent($"{item} x{count}"), true);
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => EditorGUI.GetPropertyHeight(property, label, true);
    }
}
