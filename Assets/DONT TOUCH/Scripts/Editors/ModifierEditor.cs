namespace DONT_TOUCH.Scripts.Editors
{
    using System.Linq;
    using Modifiers;
    using UnityEditor;
    using UnityEngine;

    [CustomEditor(typeof(ModifierBase), true)]
    [CanEditMultipleObjects]
    public class ModifierEditor : Editor
    {
        private const string ApplyTooltip = "Turns the whole preview into real blocks. Applies all modifiers on this object and its children. Can be undone with Ctrl+Z.";

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();

            bool isOnlyOne = ((ModifierBase)target).GetComponentsInChildren<ModifierBase>(true).Length == 1;
            GUIContent content = new(isOnlyOne ? "Apply" : "Apply all modifiers", ApplyTooltip);

            // Prefabs in the Project window can't get new objects.
            using (new EditorGUI.DisabledScope(EditorUtility.IsPersistent(target)))
            {
                if (!GUILayout.Button(content))
                    return;
            }

            Apply();
            GUIUtility.ExitGUI();
        }

        private void Apply()
        {
            foreach (ModifierBase modifier in targets.Cast<ModifierBase>().ToArray())
            {
                // Null means that it was already applied together with another one.
                if (modifier != null)
                    modifier.ApplyAll(true);
            }

            Undo.SetCurrentGroupName("Apply modifiers");
        }
    }
}
