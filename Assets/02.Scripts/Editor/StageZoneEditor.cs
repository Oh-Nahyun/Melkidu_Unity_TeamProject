using UnityEditor;
using UnityEngine;

// StageZone을 씬 뷰에서 편집하는 도구.
// - GameObject > Stage > 구역 만들기: 씬 뷰 가운데에 사각형 구역과 스폰 지점을 만든다
// - GameObject > Stage > 이동 길 만들기: 양 끝이 뚫린 긴 길 구역을 만든다 (구역 출입구에 끝을 맞춘다)
// - Inspector "경계 새로 그리기": 씬 뷰에서 클릭한 곳마다 꼭짓점을 찍어 경계를 처음부터 그린다
//   (Enter 끝내기 / Backspace 마지막 점 취소 / Esc 그리기 전으로 되돌리기)
// - 꼭짓점(흰 공)을 끌면 마우스 아래 지형 위로 옮겨진다. Ctrl+클릭하면 지운다
// - 변 가운데 작은 점을 누르면 그 자리에 꼭짓점이 추가된다
// - Inspector에서 변마다 벽 / 출입구 / 뚫림을 고르고, 꼭짓점을 지운다
[CustomEditor(typeof(StageZone))]
public class StageZoneEditor : Editor
{
    private const int MenuPriority = 10;
    private const float DefaultHalfSize = 10f;
    private const float PathHalfWidth = 3f;
    private const float PathHalfLength = 15f;
    private const float PointHandleRatio = 0.12f;
    private const float InsertHandleRatio = 0.05f;
    private const float LabelOffsetRatio = 0.25f;
    private const float RayDistance = 5000f;
    private const float SnapRayHeight = 500f;
    private const float IndexLabelWidth = 40f;
    private const float ModeWidth = 70f;
    private const float RemoveButtonWidth = 40f;
    private const float SpawnArrowLength = 3f;
    private const float SpawnRadius = 0.6f;
    private const int MinPointCount = 3;

    // Ctrl+클릭으로 꼭짓점을 지울 때 마우스와 꼭짓점 사이 최대 거리 (화면 픽셀)
    private const float DeletePickPixels = 12f;
    private const float PreviewDotRatio = 0.06f;

    // 지면 찾기에서 빼는 레이어 (투명 벽·감지 영역·캐릭터)
    private const int GroundMask = ~((1 << Layers.Barrier) | (1 << Layers.Trigger) | (1 << Layers.Player) | (1 << Layers.Enemy));

    private static readonly Color TutorialColor = new Color(0.3f, 0.9f, 0.4f);
    private static readonly Color Stage1Color = new Color(1f, 0.85f, 0.2f);
    private static readonly Color Stage2Color = new Color(1f, 0.5f, 0.15f);
    private static readonly Color BossColor = new Color(0.95f, 0.2f, 0.25f);
    private static readonly Color PathColor = new Color(0.75f, 0.6f, 1f);
    private static readonly Color GateColor = new Color(0.3f, 0.8f, 1f);
    private static readonly Color OpenEdgeColor = new Color(1f, 1f, 1f, 0.25f);
    private static readonly Color SpawnColor = new Color(0.4f, 0.7f, 1f);

    private SerializedProperty _points;
    private SerializedProperty _edgeModes;
    private SerializedProperty _spawnPoint;

    // 경계 새로 그리기 중인지, 취소하면 되돌릴 이전 경계
    private bool _isDrawing;
    private Vector3[] _backupPoints;
    private int[] _backupModes;

    private void OnEnable()
    {
        _points = serializedObject.FindProperty("_points");
        _edgeModes = serializedObject.FindProperty("_edgeModes");
        _spawnPoint = serializedObject.FindProperty("_spawnPoint");
    }

    [MenuItem("GameObject/Stage/구역 만들기", false, MenuPriority)]
    private static void CreateZone(MenuCommand command)
    {
        Vector3[] corners =
        {
            new Vector3(-DefaultHalfSize, 0f, -DefaultHalfSize),
            new Vector3(-DefaultHalfSize, 0f, DefaultHalfSize),
            new Vector3(DefaultHalfSize, 0f, DefaultHalfSize),
            new Vector3(DefaultHalfSize, 0f, -DefaultHalfSize)
        };
        ZoneEdgeMode[] modes = { ZoneEdgeMode.Wall, ZoneEdgeMode.Wall, ZoneEdgeMode.Wall, ZoneEdgeMode.Wall };
        CreateZoneObject(command, "StageZone", StageZoneId.Stage1, corners, modes, true);
    }

    // 긴 쪽 두 변은 벽, 짧은 양 끝은 뚫림. 스폰 지점은 만들지 않는다
    [MenuItem("GameObject/Stage/이동 길 만들기", false, MenuPriority + 1)]
    private static void CreatePath(MenuCommand command)
    {
        Vector3[] corners =
        {
            new Vector3(-PathHalfWidth, 0f, -PathHalfLength),
            new Vector3(-PathHalfWidth, 0f, PathHalfLength),
            new Vector3(PathHalfWidth, 0f, PathHalfLength),
            new Vector3(PathHalfWidth, 0f, -PathHalfLength)
        };
        ZoneEdgeMode[] modes = { ZoneEdgeMode.Wall, ZoneEdgeMode.Open, ZoneEdgeMode.Wall, ZoneEdgeMode.Open };
        CreateZoneObject(command, "PathZone", StageZoneId.Path, corners, modes, false);
    }

    private static void CreateZoneObject(MenuCommand command, string objectName, StageZoneId zoneId, Vector3[] corners, ZoneEdgeMode[] edgeModes, bool withSpawnPoint)
    {
        var go = new GameObject(objectName);
        Undo.RegisterCreatedObjectUndo(go, "Create Stage Zone");
        GameObjectUtility.SetParentAndAlign(go, command.context as GameObject);

        SceneView view = SceneView.lastActiveSceneView;
        Vector3 center = SnapDown(view != null ? view.pivot : Vector3.zero);
        go.transform.SetPositionAndRotation(center, Quaternion.identity);

        StageZone zone = go.AddComponent<StageZone>();
        var serialized = new SerializedObject(zone);
        SerializedProperty points = serialized.FindProperty("_points");
        SerializedProperty modes = serialized.FindProperty("_edgeModes");
        serialized.FindProperty("_zoneId").enumValueIndex = (int)zoneId;

        points.arraySize = corners.Length;
        modes.arraySize = corners.Length;
        for (int i = 0; i < corners.Length; i++)
        {
            Vector3 world = SnapDown(center + corners[i]);
            points.GetArrayElementAtIndex(i).vector3Value = go.transform.InverseTransformPoint(world);
            modes.GetArrayElementAtIndex(i).enumValueIndex = (int)edgeModes[i];
        }

        if (withSpawnPoint)
        {
            var spawn = new GameObject("SpawnPoint");
            spawn.transform.SetParent(go.transform, false);
            serialized.FindProperty("_spawnPoint").objectReferenceValue = spawn.transform;
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();

        Selection.activeGameObject = go;
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        if (_edgeModes.arraySize != _points.arraySize)
            _edgeModes.arraySize = _points.arraySize;

        DrawPropertiesExcluding(serializedObject, "m_Script", "_points", "_edgeModes");

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("경계 꼭짓점과 변", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "씬 뷰에서 흰 점을 끌어 옮기고, Ctrl+클릭으로 지웁니다. 변 가운데 작은 점을 누르면 꼭짓점이 추가됩니다.\n" +
            "변 i는 점 i → 다음 점 사이입니다. 벽: 항상 막힘 / 출입구: 코드로 닫고 엶 / 뚫림: 벽 없음",
            MessageType.None);

        if (_isDrawing)
        {
            EditorGUILayout.HelpBox(
                $"그리는 중: 꼭짓점 {_points.arraySize}개\n" +
                "씬 뷰에서 경계를 따라 클릭하세요. Enter 끝내기 / Backspace 마지막 점 취소 / Esc 되돌리기",
                MessageType.Warning);

            if (GUILayout.Button("그리기 끝내기"))
                FinishDrawing();
        }
        else if (GUILayout.Button("경계 새로 그리기"))
        {
            StartDrawing();
        }

        int removeIndex = -1;
        for (int i = 0; i < _points.arraySize; i++)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField($"점 {i}", GUILayout.Width(IndexLabelWidth));
                EditorGUILayout.PropertyField(_points.GetArrayElementAtIndex(i), GUIContent.none);
                EditorGUILayout.PropertyField(_edgeModes.GetArrayElementAtIndex(i), GUIContent.none, GUILayout.Width(ModeWidth));

                using (new EditorGUI.DisabledScope(_points.arraySize <= MinPointCount))
                {
                    if (GUILayout.Button("삭제", GUILayout.Width(RemoveButtonWidth)))
                        removeIndex = i;
                }
            }
        }

        if (removeIndex >= 0)
        {
            _points.DeleteArrayElementAtIndex(removeIndex);
            _edgeModes.DeleteArrayElementAtIndex(removeIndex);
        }

        var zone = (StageZone)target;
        EditorGUILayout.Space();
        if (GUILayout.Button("모든 꼭짓점을 지면에 붙이기"))
            SnapAllPoints(zone.transform);

        if (GUILayout.Button(_spawnPoint.objectReferenceValue == null ? "스폰 지점 만들기 (구역 가운데)" : "스폰 지점을 지면에 붙이기"))
            PlaceSpawnPoint(zone);

        serializedObject.ApplyModifiedProperties();
    }

    private void OnSceneGUI()
    {
        var zone = (StageZone)target;
        Transform zoneTransform = zone.transform;
        serializedObject.Update();

        if (_isDrawing)
        {
            HandleDrawing(zoneTransform);
            serializedObject.ApplyModifiedProperties();
            return;
        }

        int count = _points.arraySize;
        if (TryDeletePointUnderMouse(zoneTransform))
        {
            serializedObject.ApplyModifiedProperties();
            return;
        }

        for (int i = 0; i < count; i++)
        {
            SerializedProperty point = _points.GetArrayElementAtIndex(i);
            Vector3 world = zoneTransform.TransformPoint(point.vector3Value);
            float size = HandleUtility.GetHandleSize(world) * PointHandleRatio;

            Handles.color = Color.white;
            Handles.Label(world + Vector3.up * HandleUtility.GetHandleSize(world) * LabelOffsetRatio, i.ToString());

            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.FreeMoveHandle(world, size, Vector3.zero, Handles.SphereHandleCap);
            if (EditorGUI.EndChangeCheck())
                point.vector3Value = zoneTransform.InverseTransformPoint(ProjectMouseToGround(moved));
        }

        for (int i = 0; i < count; i++)
        {
            Vector3 from = zoneTransform.TransformPoint(_points.GetArrayElementAtIndex(i).vector3Value);
            Vector3 to = zoneTransform.TransformPoint(_points.GetArrayElementAtIndex((i + 1) % count).vector3Value);
            Vector3 middle = (from + to) * 0.5f;
            float size = HandleUtility.GetHandleSize(middle) * InsertHandleRatio;

            Handles.color = Color.white;
            if (!Handles.Button(middle, Quaternion.identity, size, size, Handles.DotHandleCap))
                continue;

            int insertIndex = i + 1;
            _points.InsertArrayElementAtIndex(insertIndex);
            _points.GetArrayElementAtIndex(insertIndex).vector3Value = zoneTransform.InverseTransformPoint(SnapDown(middle));

            // 새 변은 원래 변의 종류를 이어받는다
            _edgeModes.InsertArrayElementAtIndex(insertIndex);
            _edgeModes.GetArrayElementAtIndex(insertIndex).enumValueIndex = _edgeModes.GetArrayElementAtIndex(i).enumValueIndex;
            break;
        }

        serializedObject.ApplyModifiedProperties();
    }

    private void StartDrawing()
    {
        _backupPoints = new Vector3[_points.arraySize];
        _backupModes = new int[_points.arraySize];
        for (int i = 0; i < _points.arraySize; i++)
        {
            _backupPoints[i] = _points.GetArrayElementAtIndex(i).vector3Value;
            _backupModes[i] = _edgeModes.GetArrayElementAtIndex(i).enumValueIndex;
        }

        _points.arraySize = 0;
        _edgeModes.arraySize = 0;
        _isDrawing = true;
        SceneView.RepaintAll();
    }

    private void FinishDrawing()
    {
        if (_points.arraySize < MinPointCount)
        {
            ShowSceneNotification($"꼭짓점이 {MinPointCount}개보다 적어 그리기 전으로 되돌렸습니다.");
            CancelDrawing();
            return;
        }

        _isDrawing = false;
        Repaint();
        SceneView.RepaintAll();
    }

    private void CancelDrawing()
    {
        _points.arraySize = _backupPoints.Length;
        _edgeModes.arraySize = _backupModes.Length;
        for (int i = 0; i < _backupPoints.Length; i++)
        {
            _points.GetArrayElementAtIndex(i).vector3Value = _backupPoints[i];
            _edgeModes.GetArrayElementAtIndex(i).enumValueIndex = _backupModes[i];
        }

        _isDrawing = false;
        Repaint();
        SceneView.RepaintAll();
    }

    // 그리기 중: 클릭한 지면 위치에 꼭짓점을 이어 붙이고 미리보기 선을 그린다
    private void HandleDrawing(Transform zoneTransform)
    {
        Event current = Event.current;

        // 클릭이 다른 오브젝트 선택으로 넘어가지 않게 막는다
        int controlId = GUIUtility.GetControlID(FocusType.Passive);
        if (current.type == EventType.Layout)
            HandleUtility.AddDefaultControl(controlId);

        bool hasGround = TryGetMouseGround(current.mousePosition, out Vector3 mouseGround);

        switch (current.type)
        {
            case EventType.MouseDown when current.button == 0 && !current.alt:
                if (hasGround)
                    AppendPoint(zoneTransform, mouseGround);

                current.Use();
                break;
            case EventType.KeyDown when current.keyCode == KeyCode.Return || current.keyCode == KeyCode.KeypadEnter:
                FinishDrawing();
                current.Use();
                break;
            case EventType.KeyDown when current.keyCode == KeyCode.Backspace:
                if (_points.arraySize > 0)
                {
                    _points.arraySize--;
                    _edgeModes.arraySize--;
                    Repaint();
                }

                current.Use();
                break;
            case EventType.KeyDown when current.keyCode == KeyCode.Escape:
                CancelDrawing();
                current.Use();
                break;
            case EventType.MouseMove:
                SceneView.RepaintAll();
                break;
        }

        if (current.type != EventType.Repaint)
            return;

        int count = _points.arraySize;
        var preview = new Vector3[count + (hasGround ? 1 : 0)];
        for (int i = 0; i < count; i++)
            preview[i] = zoneTransform.TransformPoint(_points.GetArrayElementAtIndex(i).vector3Value);

        if (hasGround)
            preview[count] = mouseGround;

        Handles.color = Color.white;
        if (preview.Length >= 2)
            Handles.DrawPolyLine(preview);

        if (preview.Length >= MinPointCount)
            Handles.DrawDottedLine(preview[preview.Length - 1], preview[0], HandleUtility.GetHandleSize(preview[0]));

        foreach (Vector3 point in preview)
            Handles.SphereHandleCap(0, point, Quaternion.identity, HandleUtility.GetHandleSize(point) * PreviewDotRatio, EventType.Repaint);
    }

    private void AppendPoint(Transform zoneTransform, Vector3 world)
    {
        int index = _points.arraySize;
        _points.arraySize = index + 1;
        _edgeModes.arraySize = index + 1;
        _points.GetArrayElementAtIndex(index).vector3Value = zoneTransform.InverseTransformPoint(world);
        _edgeModes.GetArrayElementAtIndex(index).enumValueIndex = (int)ZoneEdgeMode.Wall;
        Repaint();
    }

    // Ctrl+클릭한 곳 가까이에 꼭짓점이 있으면 지운다
    private bool TryDeletePointUnderMouse(Transform zoneTransform)
    {
        Event current = Event.current;
        bool isCtrlClick = current.type == EventType.MouseDown && current.button == 0 && current.control;
        if (!isCtrlClick || _points.arraySize <= MinPointCount)
            return false;

        for (int i = 0; i < _points.arraySize; i++)
        {
            Vector3 world = zoneTransform.TransformPoint(_points.GetArrayElementAtIndex(i).vector3Value);
            if (Vector2.Distance(HandleUtility.WorldToGUIPoint(world), current.mousePosition) > DeletePickPixels)
                continue;

            _points.DeleteArrayElementAtIndex(i);
            _edgeModes.DeleteArrayElementAtIndex(i);
            current.Use();
            return true;
        }

        return false;
    }

    private static void ShowSceneNotification(string message)
    {
        SceneView view = SceneView.lastActiveSceneView;
        if (view != null)
            view.ShowNotification(new GUIContent(message));
    }

    // 선택 여부와 상관없이 모든 구역의 경계·벽 높이·스폰 지점을 그린다
    [DrawGizmo(GizmoType.NonSelected | GizmoType.Selected | GizmoType.Pickable)]
    private static void DrawZoneGizmo(StageZone zone, GizmoType gizmoType)
    {
        int count = zone.PointCount;
        if (count < 2)
            return;

        Color zoneColor = GetZoneColor(zone.ZoneId);
        Vector3 up = Vector3.up * zone.WallHeight;
        Vector3 centroid = Vector3.zero;

        for (int i = 0; i < count; i++)
        {
            Vector3 from = zone.GetWorldPoint(i);
            Vector3 to = zone.GetWorldPoint((i + 1) % count);
            centroid += from;

            ZoneEdgeMode mode = zone.GetEdgeMode(i);
            Gizmos.color = mode == ZoneEdgeMode.Gate ? GateColor : mode == ZoneEdgeMode.Open ? OpenEdgeColor : zoneColor;
            Gizmos.DrawLine(from, to);
            if (mode == ZoneEdgeMode.Open)
                continue;

            Gizmos.DrawLine(from + up, to + up);
            Gizmos.DrawLine(from, from + up);
        }

        centroid /= count;
        Handles.color = zoneColor;
        Handles.Label(centroid + up, $"{GetZoneLabel(zone.ZoneId)}  ({zone.name})");

        Transform spawn = zone.SpawnPoint;
        if (spawn == zone.transform)
            return;

        Gizmos.color = SpawnColor;
        Gizmos.DrawWireSphere(spawn.position, SpawnRadius);
        Gizmos.DrawLine(spawn.position, spawn.position + spawn.forward * SpawnArrowLength);
    }

    private static Color GetZoneColor(StageZoneId id)
    {
        switch (id)
        {
            case StageZoneId.Tutorial:
                return TutorialColor;
            case StageZoneId.Stage1:
                return Stage1Color;
            case StageZoneId.Stage2:
                return Stage2Color;
            case StageZoneId.Path:
                return PathColor;
            default:
                return BossColor;
        }
    }

    private static string GetZoneLabel(StageZoneId id)
    {
        switch (id)
        {
            case StageZoneId.Tutorial:
                return "연습장";
            case StageZoneId.Stage1:
                return "스테이지 1";
            case StageZoneId.Stage2:
                return "스테이지 2";
            case StageZoneId.Path:
                return "이동 길";
            default:
                return "보스 스테이지";
        }
    }

    private void SnapAllPoints(Transform zoneTransform)
    {
        for (int i = 0; i < _points.arraySize; i++)
        {
            SerializedProperty point = _points.GetArrayElementAtIndex(i);
            Vector3 world = SnapDown(zoneTransform.TransformPoint(point.vector3Value));
            point.vector3Value = zoneTransform.InverseTransformPoint(world);
        }
    }

    private void PlaceSpawnPoint(StageZone zone)
    {
        var spawn = _spawnPoint.objectReferenceValue as Transform;
        if (spawn == null)
        {
            var spawnObject = new GameObject("SpawnPoint");
            Undo.RegisterCreatedObjectUndo(spawnObject, "Create Spawn Point");
            spawnObject.transform.SetParent(zone.transform, false);
            spawn = spawnObject.transform;
            _spawnPoint.objectReferenceValue = spawn;

            Vector3 centroid = Vector3.zero;
            for (int i = 0; i < zone.PointCount; i++)
                centroid += zone.GetWorldPoint(i);

            spawn.position = zone.PointCount > 0 ? centroid / zone.PointCount : zone.transform.position;
        }

        Undo.RecordObject(spawn, "Snap Spawn Point");
        spawn.position = SnapDown(spawn.position);
    }

    // 끌고 있는 마우스 아래 지면 위치. 지면에 안 닿으면 끌린 위치를 아래로 붙인다
    private static Vector3 ProjectMouseToGround(Vector3 fallback)
    {
        return TryGetMouseGround(Event.current.mousePosition, out Vector3 ground) ? ground : SnapDown(fallback);
    }

    // 마우스 아래 지면 위치. 지형을 먼저 보고, 지형이 없으면 다른 충돌체에 쏜다
    private static bool TryGetMouseGround(Vector2 mousePosition, out Vector3 ground)
    {
        Ray ray = HandleUtility.GUIPointToWorldRay(mousePosition);
        foreach (Terrain terrain in Terrain.activeTerrains)
        {
            TerrainCollider terrainCollider = terrain.GetComponent<TerrainCollider>();
            if (terrainCollider != null && terrainCollider.Raycast(ray, out RaycastHit terrainHit, RayDistance))
            {
                ground = terrainHit.point;
                return true;
            }
        }

        if (Physics.Raycast(ray, out RaycastHit hit, RayDistance, GroundMask, QueryTriggerInteraction.Ignore))
        {
            ground = hit.point;
            return true;
        }

        ground = default;
        return false;
    }

    // 위치를 바로 아래 지면 높이로 옮긴다. 지형이 있으면 지형 높이를, 없으면 아래쪽 충돌체를 쓴다
    private static Vector3 SnapDown(Vector3 position)
    {
        foreach (Terrain terrain in Terrain.activeTerrains)
        {
            Vector3 origin = terrain.transform.position;
            Vector3 size = terrain.terrainData.size;
            bool insideX = position.x >= origin.x && position.x <= origin.x + size.x;
            bool insideZ = position.z >= origin.z && position.z <= origin.z + size.z;
            if (insideX && insideZ)
                return new Vector3(position.x, terrain.SampleHeight(position) + origin.y, position.z);
        }

        bool hasHit = Physics.Raycast(
            position + Vector3.up * SnapRayHeight,
            Vector3.down,
            out RaycastHit hit,
            RayDistance,
            GroundMask,
            QueryTriggerInteraction.Ignore
        );
        return hasHit ? hit.point : position;
    }
}
