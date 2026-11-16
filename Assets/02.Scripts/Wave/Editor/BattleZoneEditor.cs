using UnityEditor;
using UnityEngine;

// BattleZone을 선택하면 씬 뷰에서 스폰 지점을 핸들로 옮길 수 있게 한다.
// 인스펙터의 버튼으로 스폰 지점(자식 Transform)을 추가하고, 플레이 중에는 디버그 킬을 누를 수 있다.
[CustomEditor(typeof(BattleZone))]
public class BattleZoneEditor : Editor
{
    private const string SpawnPointsPropertyName = "_spawnPoints";
    private const string SpawnPointNamePrefix = "SpawnPoint_";

    // 새 스폰 지점을 구역 위치에서 이만큼(m) 앞에 만든다. 같은 자리에 겹쳐 만들지 않게 순서대로 띄운다.
    private const float NewPointSpacing = 2f;

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        EditorGUILayout.Space();
        if (GUILayout.Button("스폰 지점 추가"))
        {
            AddSpawnPoint();
        }

        using (new EditorGUI.DisabledScope(!Application.isPlaying))
        {
            if (GUILayout.Button("필드 적 모두 처치 (플레이 중)"))
            {
                ((BattleZone)target).SendMessage("KillAllFieldMobs");
            }

            if (GUILayout.Button("구역 초기화 ResetZone (플레이 중)"))
            {
                ((BattleZone)target).ResetZone();
            }
        }
    }

    private void OnSceneGUI()
    {
        SerializedProperty points = serializedObject.FindProperty(SpawnPointsPropertyName);
        for (int i = 0; i < points.arraySize; i++)
        {
            var point = points.GetArrayElementAtIndex(i).objectReferenceValue as Transform;
            if (point == null)
                continue;

            Handles.Label(point.position + Vector3.up, $"Spawn {i}");

            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.PositionHandle(point.position, Quaternion.identity);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(point, "스폰 지점 이동");
                point.position = moved;
            }
        }
    }

    private void AddSpawnPoint()
    {
        var zone = (BattleZone)target;
        serializedObject.Update();
        SerializedProperty points = serializedObject.FindProperty(SpawnPointsPropertyName);
        int index = points.arraySize;

        var pointObject = new GameObject($"{SpawnPointNamePrefix}{index}");
        Undo.RegisterCreatedObjectUndo(pointObject, "스폰 지점 추가");
        pointObject.transform.SetParent(zone.transform, false);
        pointObject.transform.localPosition = Vector3.forward * (NewPointSpacing * (index + 1));

        points.arraySize = index + 1;
        points.GetArrayElementAtIndex(index).objectReferenceValue = pointObject.transform;
        serializedObject.ApplyModifiedProperties();
    }
}
