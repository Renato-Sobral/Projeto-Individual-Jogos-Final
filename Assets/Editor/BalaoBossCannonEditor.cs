#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(BalaoBossCannon))]
public class BalaoBossCannonEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        var boss = (BalaoBossCannon)target;

        bool isSceneInstance = boss != null && boss.gameObject.scene.IsValid();
        bool canRun = Application.isPlaying && isSceneInstance && boss.gameObject.activeInHierarchy;

        EditorGUILayout.Space(12);
        EditorGUILayout.LabelField("Debug (Play Mode)", EditorStyles.boldLabel);

        using (new EditorGUI.DisabledScope(!canRun))
        {
            EditorGUILayout.BeginVertical("box");

            if (GUILayout.Button("Fire Beam"))
                boss.Debug_FireBeamNow();

            if (GUILayout.Button("Fire Spin Beam"))
                boss.Debug_FireSpinBeamNow();

            if (GUILayout.Button("Shoot Once"))
                boss.Debug_ShootOnceNow();

            if (GUILayout.Button("Spread Shot"))
                boss.Debug_SpreadShotNow();

            if (GUILayout.Button("Bullet Shield"))
                boss.Debug_BulletShieldNow();

            if (GUILayout.Button("Spawn Minions"))
                boss.Debug_SpawnMinionsNow();

            if (GUILayout.Button("Dash Away"))
                boss.Debug_DashAwayNow();

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Phase", EditorStyles.boldLabel);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Set Phase 1")) boss.Debug_SetPhase(1);
            if (GUILayout.Button("Set Phase 2")) boss.Debug_SetPhase(2);
            if (GUILayout.Button("Set Phase 3")) boss.Debug_SetPhase(3);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(8);
            if (GUILayout.Button("Reset Attack Timers (trigger asap)"))
                boss.Debug_ResetAttackTimers();

            if (GUILayout.Button("Cleanup Beam/Shield"))
                boss.Debug_CleanupAttacks();

            EditorGUILayout.EndVertical();
        }

        if (!Application.isPlaying)
            EditorGUILayout.HelpBox("Enter Play Mode to use debug buttons.", MessageType.Info);
        else if (!isSceneInstance)
            EditorGUILayout.HelpBox("Select a Boss instance in the Scene/Hierarchy (not a prefab asset) to run coroutines.", MessageType.Warning);
        else if (boss != null && !boss.gameObject.activeInHierarchy)
            EditorGUILayout.HelpBox("The selected Boss GameObject is inactive.", MessageType.Warning);
    }
}
#endif
