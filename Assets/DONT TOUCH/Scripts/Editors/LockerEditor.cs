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
        private static readonly string[] PedestalNames = PedestalTypes.Select(GetPedestalName).ToArray();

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
                DrawChambersToFill(locker);
            }

            serializedObject.ApplyModifiedProperties();

            if (!locker.CustomSettings)
                return;

            EditorGUILayout.Space();
            if (GUILayout.Button("Reset to default settings"))
                locker.ResetToDefaultSettings();
        }

        private static string GetPedestalName(LockerType lockerType)
        {
            return lockerType switch
            {
                LockerType.Pedestal => "Empty",
                LockerType.PedestalRounded => "Empty (with ball holder)",
                _ => lockerType.ToString().Replace("Pedestal", string.Empty),
            };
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
                EditorGUILayout.HelpBox($"This locker has {names.Length} chambers, but {chambers.arraySize} are set. Reset to default settings to fix it.", MessageType.Warning);

            for (int i = 0; i < Mathf.Min(chambers.arraySize, names.Length); i++)
            {
                SerializedProperty chamber = chambers.GetArrayElementAtIndex(i);
                EditorGUILayout.PropertyField(chamber, new GUIContent(names[i]), true);

                if (i < locker.ChamberSettings.Count && IsAlwaysEmpty(locker, locker.ChamberSettings[i]))
                    EditorGUILayout.HelpBox($"{names[i]} will always be empty, because none of its items are in Loot.", MessageType.Info);
            }
        }

        private void DrawChambersToFill(LockerComponent locker)
        {
            int count = LockerDefaults.GetChamberNames(locker.LockerType).Length;
            if (count < 2)
                return;

            SerializedProperty min = serializedObject.FindProperty(nameof(LockerComponent.MinChambersToFill));
            SerializedProperty max = serializedObject.FindProperty(nameof(LockerComponent.MaxChambersToFill));

            EditorGUILayout.Space();
            bool wasFillingAll = min.intValue == 0;
            bool fillAll = EditorGUILayout.Toggle(new GUIContent("Fill All Chambers", "Turn this off to put items only in some random chambers."), wasFillingAll);

            if (fillAll != wasFillingAll)
            {
                min.intValue = fillAll ? 0 : 1;
                max.intValue = fillAll ? 0 : count;
            }

            if (fillAll)
                return;

            EditorGUILayout.IntSlider(min, 1, count);
            EditorGUILayout.IntSlider(max, 1, count);
            max.intValue = Mathf.Max(min.intValue, max.intValue);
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
