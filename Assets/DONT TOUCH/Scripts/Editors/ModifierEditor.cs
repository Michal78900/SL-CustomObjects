namespace DONT_TOUCH.Scripts.Editors
{
    using System.Linq;
    using Modifiers;
    using UnityEditor;
    using UnityEditor.SceneManagement;
    using UnityEngine;

    [CustomEditor(typeof(ModifierBase), true)]
    [CanEditMultipleObjects]
    public class ModifierEditor : Editor
    {
        private const string ApplyTooltip = "Turns the whole preview into real blocks. Applies all modifiers on this object and its children. A disabled copy of the schematic is left in the scene as a backup.";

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
            ModifierBase[] modifiers = targets.Cast<ModifierBase>().ToArray();
            foreach (GameObject root in modifiers.Select(x => x.transform.root.gameObject).Distinct())
                Instantiate(root).SetActive(false);

            foreach (ModifierBase modifier in modifiers)
            {
                // Null means that it was already applied together with another one.
                if (modifier == null)
                    continue;

                if (!Application.isPlaying)
                    EditorSceneManager.MarkSceneDirty(modifier.gameObject.scene);

                modifier.ApplyAll();
            }
        }
    }
}
