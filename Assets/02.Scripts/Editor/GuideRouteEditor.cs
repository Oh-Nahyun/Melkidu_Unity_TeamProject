using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 빛무리 길(GuideRoute)의 경유점을 씬 뷰에서 편집하는 도구. StageZone 꼭짓점 편집과 같은 방식이다.
// - Inspector "경로 새로 그리기": 씬 뷰에서 클릭한 곳마다 경유점을 찍는다 (출구 앞 → 다음 구역 입구 순서)
//   (Enter 끝내기 / Backspace 마지막 점 취소 / Esc 그리기 전으로 되돌리기)
// - Inspector "초안 만들기": 시작 구역의 출입구(훈련장은 뚫린 변) 앞에서 다음 구역 출입구까지 곧게 이은 초안을 만든다. 이동 길을 따라 점을 옮겨 다듬는다
// - 경유점(금빛 공)을 끌면 마우스 아래 지형 위로 옮겨진다. Ctrl+클릭하면 지운다
// - 두 점 사이 작은 점을 누르면 그 자리에 경유점이 추가된다
// 선택하지 않아도 모든 길을 금빛 선으로 그린다 (빛무리가 뜨는 높이 1.5m 선도 함께).
[CustomEditor(typeof(GuideRoute))]
public class GuideRouteEditor : Editor
{
    private const float PointHandleRatio = 0.12f;
    private const float InsertHandleRatio = 0.05f;
    private const float LabelOffsetRatio = 0.25f;
    private const float RayDistance = 5000f;
    private const float SnapRayHeight = 500f;
    private const float IndexLabelWidth = 40f;
    private const float RemoveButtonWidth = 40f;
    private const float DeletePickPixels = 12f;
    private const float PreviewDotRatio = 0.06f;

    // 기즈모: 빛무리가 뜨는 높이, 화살표 크기
    private const float SwarmHeight = 1.5f;
    private const float ArrowSize = 1.2f;

    // 초안: 출입구 안쪽으로 들이는 거리, 경유점 간격
    private const float DraftInset = 3f;
    private const float DraftSpacing = 10f;

    // 지면 찾기에서 빼는 레이어 (투명 벽·감지 영역·캐릭터)
    private const int GroundMask = ~((1 << Layers.Barrier) | (1 << Layers.Trigger) | (1 << Layers.Player) | (1 << Layers.Enemy));

    private static readonly Color RouteColor = new Color(0.96f, 0.89f, 0.69f);
    private static readonly Color RouteAirColor = new Color(0.96f, 0.89f, 0.69f, 0.35f);

    private SerializedProperty _points;
    private bool _isDrawing;
    private Vector3[] _backupPoints;

    private void OnEnable()
    {
        _points = serializedObject.FindProperty("_points");
    }

    [MenuItem("GameObject/Stage/빛무리 길 만들기", false, 12)]
    private static void CreateRoute(MenuCommand command)
    {
        var go = new GameObject("GuideRoute");
        Undo.RegisterCreatedObjectUndo(go, "Create Guide Route");
        GameObjectUtility.SetParentAndAlign(go, command.context as GameObject);
        go.AddComponent<GuideRoute>();
        Selection.activeGameObject = go;
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        DrawPropertiesExcluding(serializedObject, "m_Script", "_points");

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("경유점", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "첫 점: 정화한 구역의 출구 앞 (빛무리가 피어오르는 곳) → 마지막 점: 다음 구역 입구.\n" +
            "씬 뷰에서 금빛 점을 끌어 옮기고, Ctrl+클릭으로 지웁니다. 두 점 사이 작은 점을 누르면 경유점이 추가됩니다.",
            MessageType.None);

        if (_isDrawing)
        {
            EditorGUILayout.HelpBox(
                $"그리는 중: 경유점 {_points.arraySize}개\n" +
                "씬 뷰에서 길을 따라 클릭하세요. Enter 끝내기 / Backspace 마지막 점 취소 / Esc 되돌리기",
                MessageType.Warning);

            if (GUILayout.Button("그리기 끝내기"))
                FinishDrawing();
        }
        else
        {
            if (GUILayout.Button("경로 새로 그리기"))
                StartDrawing();

            if (GUILayout.Button("초안 만들기 (출입구 → 다음 구역 출입구 직선)"))
                MakeDraft((GuideRoute)target);
        }

        int removeIndex = -1;
        for (int i = 0; i < _points.arraySize; i++)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField($"점 {i}", GUILayout.Width(IndexLabelWidth));
                EditorGUILayout.PropertyField(_points.GetArrayElementAtIndex(i), GUIContent.none);

                using (new EditorGUI.DisabledScope(_points.arraySize <= GuideRoute.MinPointCount))
                {
                    if (GUILayout.Button("삭제", GUILayout.Width(RemoveButtonWidth)))
                        removeIndex = i;
                }
            }
        }

        if (removeIndex >= 0)
            _points.DeleteArrayElementAtIndex(removeIndex);

        EditorGUILayout.Space();
        if (GUILayout.Button("모든 경유점을 지면에 붙이기"))
        {
            for (int i = 0; i < _points.arraySize; i++)
            {
                SerializedProperty point = _points.GetArrayElementAtIndex(i);
                point.vector3Value = SnapDown(point.vector3Value);
            }
        }

        serializedObject.ApplyModifiedProperties();
    }

    private void OnSceneGUI()
    {
        serializedObject.Update();

        if (_isDrawing)
        {
            HandleDrawing();
            serializedObject.ApplyModifiedProperties();
            return;
        }

        if (TryDeletePointUnderMouse())
        {
            serializedObject.ApplyModifiedProperties();
            return;
        }

        int count = _points.arraySize;
        for (int i = 0; i < count; i++)
        {
            SerializedProperty point = _points.GetArrayElementAtIndex(i);
            Vector3 world = point.vector3Value;
            float size = HandleUtility.GetHandleSize(world) * PointHandleRatio;

            Handles.color = RouteColor;
            Handles.Label(world + Vector3.up * HandleUtility.GetHandleSize(world) * LabelOffsetRatio, i.ToString());

            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.FreeMoveHandle(world, size, Vector3.zero, Handles.SphereHandleCap);
            if (EditorGUI.EndChangeCheck())
                point.vector3Value = ProjectMouseToGround(moved);
        }

        for (int i = 0; i < count - 1; i++)
        {
            Vector3 middle = (_points.GetArrayElementAtIndex(i).vector3Value + _points.GetArrayElementAtIndex(i + 1).vector3Value) * 0.5f;
            float size = HandleUtility.GetHandleSize(middle) * InsertHandleRatio;

            Handles.color = Color.white;
            if (!Handles.Button(middle, Quaternion.identity, size, size, Handles.DotHandleCap))
                continue;

            _points.InsertArrayElementAtIndex(i + 1);
            _points.GetArrayElementAtIndex(i + 1).vector3Value = SnapDown(middle);
            break;
        }

        serializedObject.ApplyModifiedProperties();
    }

    // ---------------- 그리기 ----------------

    private void StartDrawing()
    {
        _backupPoints = new Vector3[_points.arraySize];
        for (int i = 0; i < _points.arraySize; i++)
            _backupPoints[i] = _points.GetArrayElementAtIndex(i).vector3Value;

        _points.arraySize = 0;
        _isDrawing = true;
        SceneView.RepaintAll();
    }

    private void FinishDrawing()
    {
        if (_points.arraySize < GuideRoute.MinPointCount)
        {
            ShowSceneNotification($"경유점이 {GuideRoute.MinPointCount}개보다 적어 그리기 전으로 되돌렸습니다.");
            CancelDrawing();
            return;
        }

        _isDrawing = false;
        Repaint();
        SceneView.RepaintAll();
    }

    private void CancelDrawing()
    {
        SetPoints(_backupPoints);
        _isDrawing = false;
        Repaint();
        SceneView.RepaintAll();
    }

    private void HandleDrawing()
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
                {
                    int index = _points.arraySize;
                    _points.arraySize = index + 1;
                    _points.GetArrayElementAtIndex(index).vector3Value = mouseGround;
                    Repaint();
                }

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
            preview[i] = _points.GetArrayElementAtIndex(i).vector3Value;

        if (hasGround)
            preview[count] = mouseGround;

        Handles.color = RouteColor;
        if (preview.Length >= 2)
            Handles.DrawPolyLine(preview);

        foreach (Vector3 point in preview)
            Handles.SphereHandleCap(0, point, Quaternion.identity, HandleUtility.GetHandleSize(point) * PreviewDotRatio, EventType.Repaint);
    }

    private bool TryDeletePointUnderMouse()
    {
        Event current = Event.current;
        bool isCtrlClick = current.type == EventType.MouseDown && current.button == 0 && current.control;
        if (!isCtrlClick || _points.arraySize <= GuideRoute.MinPointCount)
            return false;

        for (int i = 0; i < _points.arraySize; i++)
        {
            Vector3 world = _points.GetArrayElementAtIndex(i).vector3Value;
            if (Vector2.Distance(HandleUtility.WorldToGUIPoint(world), current.mousePosition) > DeletePickPixels)
                continue;

            _points.DeleteArrayElementAtIndex(i);
            current.Use();
            return true;
        }

        return false;
    }

    private void SetPoints(IList<Vector3> points)
    {
        _points.arraySize = points.Count;
        for (int i = 0; i < points.Count; i++)
            _points.GetArrayElementAtIndex(i).vector3Value = points[i];
    }

    // ---------------- 초안 ----------------

    private void MakeDraft(GuideRoute route)
    {
        List<Vector3> draft = BuildDraft(route);
        if (draft == null)
        {
            ShowSceneNotification("시작 구역(정화한 웨이브 시작 영역 또는 나가는 구역)과 다음 구역을 먼저 넣어 주세요.");
            return;
        }

        SetPoints(draft);
    }

    // 정화한 구역과 다음 구역에서 가장 가까운 출입구 한 쌍을 골라, 출구 안쪽 → 다음 구역 출입구까지 곧게 잇는다.
    // 이동 길이 굽어 있으면 직선이 벽을 지나므로, 만든 뒤 점을 이동 길을 따라 옮긴다
    public static List<Vector3> BuildDraft(GuideRoute route)
    {
        StageZone from = route.SourceZone;
        StageZone to = route.Destination;
        if (from == null || to == null)
            return null;

        List<Vector3> fromGates = GetGateCenters(from);
        if (route.Trigger == GuideRoute.StartTrigger.LeaveZone)
            fromGates = GetExitCenters(from);

        List<Vector3> toGates = GetGateCenters(to);
        Vector3 start = fromGates[0];
        Vector3 end = toGates[0];
        float best = float.MaxValue;

        foreach (Vector3 a in fromGates)
        {
            foreach (Vector3 b in toGates)
            {
                float distance = Vector3.Distance(a, b);
                if (distance >= best)
                    continue;

                best = distance;
                start = a;
                end = b;
            }
        }

        // 빛무리는 출구 앞(구역 안쪽)에서 피어오른다
        Vector3 inward = GetCentroid(from) - start;
        inward.y = 0f;
        Vector3 first = start + inward.normalized * Mathf.Min(DraftInset, inward.magnitude);

        var points = new List<Vector3> { SnapDown(first) };
        int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(start, end) / DraftSpacing));
        for (int i = 0; i <= steps; i++)
            points.Add(SnapDown(Vector3.Lerp(start, end, (float)i / steps)));

        return points;
    }

    // 출입구 변의 가운데 점들. 출입구가 없으면 구역 가운데 하나
    private static List<Vector3> GetGateCenters(StageZone zone)
    {
        var centers = new List<Vector3>();
        int count = zone.PointCount;
        for (int i = 0; i < count; i++)
        {
            if (zone.GetEdgeMode(i) == ZoneEdgeMode.Gate)
                centers.Add((zone.GetWorldPoint(i) + zone.GetWorldPoint((i + 1) % count)) * 0.5f);
        }

        if (centers.Count == 0)
            centers.Add(GetCentroid(zone));

        return centers;
    }

    // 결계를 닫지 않는 구역(훈련장)의 나가는 곳: 출입구와 뚫린 변의 가운데 점들. 없으면 구역 가운데 하나
    private static List<Vector3> GetExitCenters(StageZone zone)
    {
        var centers = new List<Vector3>();
        int count = zone.PointCount;
        for (int i = 0; i < count; i++)
        {
            if (zone.GetEdgeMode(i) != ZoneEdgeMode.Wall)
                centers.Add((zone.GetWorldPoint(i) + zone.GetWorldPoint((i + 1) % count)) * 0.5f);
        }

        if (centers.Count == 0)
            centers.Add(GetCentroid(zone));

        return centers;
    }

    private static Vector3 GetCentroid(StageZone zone)
    {
        if (zone.PointCount == 0)
            return zone.transform.position;

        Vector3 sum = Vector3.zero;
        for (int i = 0; i < zone.PointCount; i++)
            sum += zone.GetWorldPoint(i);

        return sum / zone.PointCount;
    }

    // ---------------- 기즈모 ----------------

    // 선택 여부와 상관없이 모든 길을 그린다. 실선: 지면 경유점, 옅은 선: 빛무리가 나는 높이
    [DrawGizmo(GizmoType.NonSelected | GizmoType.Selected | GizmoType.Pickable)]
    private static void DrawRouteGizmo(GuideRoute route, GizmoType gizmoType)
    {
        int count = route.PointCount;
        if (count < 2)
            return;

        Vector3 air = Vector3.up * SwarmHeight;
        for (int i = 0; i < count - 1; i++)
        {
            Vector3 from = route.GetPoint(i);
            Vector3 to = route.GetPoint(i + 1);

            Gizmos.color = RouteColor;
            Gizmos.DrawLine(from, to);
            Gizmos.color = RouteAirColor;
            Gizmos.DrawLine(from + air, to + air);

            Vector3 direction = to - from;
            if (direction.sqrMagnitude <= Mathf.Epsilon)
                continue;

            // 가는 방향 화살표
            Vector3 middle = (from + to) * 0.5f;
            var rotation = Quaternion.LookRotation(direction);
            Gizmos.color = RouteColor;
            Gizmos.DrawLine(middle, middle + rotation * new Vector3(-0.5f, 0f, -1f) * ArrowSize);
            Gizmos.DrawLine(middle, middle + rotation * new Vector3(0.5f, 0f, -1f) * ArrowSize);
        }

        Gizmos.color = RouteColor;
        Gizmos.DrawWireSphere(route.GetPoint(0) + air, 0.5f);
        Handles.color = RouteColor;
        Handles.Label(route.GetPoint(0) + air * 1.5f, $"빛무리 시작 ({route.name})");
    }

    // ---------------- 지면 ----------------

    private static void ShowSceneNotification(string message)
    {
        SceneView view = SceneView.lastActiveSceneView;
        if (view != null)
            view.ShowNotification(new GUIContent(message));
    }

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
    public static Vector3 SnapDown(Vector3 position)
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
