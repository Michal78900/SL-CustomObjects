namespace DONT_TOUCH.Scripts.Editors
{
    using UnityEditor;
    using UnityEngine;

    [CustomEditor(typeof(DoorComponent))]
    [CanEditMultipleObjects]
    public class DoorEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(DoorComponent.DoorType)));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(DoorComponent.IsOpen)));
            bool modelChanged = EditorGUI.EndChangeCheck();

            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(DoorComponent.IsLocked)));

            SerializedProperty permissions = serializedObject.FindProperty(nameof(DoorComponent.RequiredPermissions));
            EditorGUILayout.PropertyField(permissions);

            if (permissions.intValue != 0 || permissions.hasMultipleDifferentValues)
                EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(DoorComponent.RequireAll)));

            serializedObject.ApplyModifiedProperties();

            if (modelChanged)
                UpdateModels();

            if (!serializedObject.isEditingMultipleObjects)
                DrawHints((DoorComponent)target);
        }

        private void UpdateModels()
        {
            foreach (DoorComponent door in targets)
            {
                Undo.RecordObjects(door.GetComponentsInChildren<MeshFilter>(), "Change Door");
                Undo.RecordObjects(door.GetComponentsInChildren<MeshRenderer>(), "Change Door");
                door.UpdateModel();
            }
        }

        private static void DrawHints(DoorComponent door)
        {
            if (door.DoorType == DoorType.Scp914)
                EditorGUILayout.HelpBox("Players can't open this door. Use Is Open to choose its state.", MessageType.Info);

            if (door.DoorType is DoorType.Checkpoint or DoorType.CheckpointGate && door.IsOpen && !door.IsLocked)
                EditorGUILayout.HelpBox("Checkpoints close by themselves. To keep this one open, turn on Is Locked too.", MessageType.Info);

            if (door.DoorType is not (DoorType.LczKeycard or DoorType.EzKeycard or DoorType.GateKeycard or DoorType.Checkpoint or DoorType.CheckpointGate))
                return;

            if (door.RequiredPermissions == KeycardPermissions.None)
                EditorGUILayout.HelpBox("Everyone can open this door without a card, because Required Permissions is set to None.", MessageType.Info);
            else
                EditorGUILayout.HelpBox("The card reader always shows the default level from the game, not the permissions set here.", MessageType.Info);
        }
    }
}
