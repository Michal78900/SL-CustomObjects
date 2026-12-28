namespace DONT_TOUCH.Scripts.Editors
{
    using UnityEditor;
    using UnityEngine;

    [CustomEditor(typeof(SpeakerComponent))]
    [CanEditMultipleObjects]
    public class SpeakerEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox("Set up the sound in the Audio Source. MER uses only these settings:\n" +
                                    "AudioClip (.wav, .ogg or .mp3), Loop, Volume, Spatial Blend (2D or 3D), Min Distance and Max Distance.", MessageType.Info);
        }
    }
}
