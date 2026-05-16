#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(BalaoGamePlayer))]
public class BalaoGamePlayerEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        var player = (BalaoGamePlayer)target;

        EditorGUILayout.Space(12);
        EditorGUILayout.LabelField("Debug (Play Mode)", EditorStyles.boldLabel);

        using (new EditorGUILayout.VerticalScope("box"))
        {
            string status = player != null && player.IsGodMode ? "ON" : "OFF";
            EditorGUILayout.LabelField("God Mode", status);

            using (new EditorGUI.DisabledScope(!Application.isPlaying))
            {
                if (GUILayout.Button("Toggle God Mode"))
                    player.Debug_ToggleGodMode();

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("God Mode ON")) player.Debug_SetGodMode(true);
                if (GUILayout.Button("God Mode OFF")) player.Debug_SetGodMode(false);
                EditorGUILayout.EndHorizontal();
            }
        }

        if (!Application.isPlaying)
            EditorGUILayout.HelpBox("Enter Play Mode to use the God Mode buttons.", MessageType.Info);
    }
}
#endif
