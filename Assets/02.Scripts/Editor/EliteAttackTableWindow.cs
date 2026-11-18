using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Tools > Elite > 공격 수치 표. 엘리트 공격 데이터를 한 줄씩 나란히 보여 주고 그 자리에서 고친다.
// 고친 값은 각 에셋에 바로 저장되고 Undo 로 되돌릴 수 있다. 해당 공격이 쓰지 않는 칸은 - 로 표시한다.
public class EliteAttackTableWindow : EditorWindow
{
    private const string MenuPath = "Tools/Elite/공격 수치 표";
    private const float NameWidth = 170f;
    private const float RowHeight = 20f;
    private const float RowShade = 0.06f;
    private const float MinWindowWidth = 400f;
    private const float MinWindowHeight = 200f;

    private readonly struct Column
    {
        public readonly string Title;
        public readonly string Property;
        public readonly float Width;

        // 이 칸을 쓰는 공격인지. null 이면 모든 공격이 쓴다.
        public readonly Func<EliteAttackData, bool> IsUsedBy;

        public Column(string title, string property, float width, Func<EliteAttackData, bool> isUsedBy = null)
        {
            Title = title;
            Property = property;
            Width = width;
            IsUsedBy = isUsedBy;
        }
    }

    private static readonly Column[] Columns =
    {
        new Column("형태", "_shape", 100f),
        new Column("데미지", "_damage", 55f),
        new Column("최소 거리", "_minUseDistance", 64f),
        new Column("최대 거리", "_maxUseDistance", 64f),
        new Column("일반", "_useInNormal", 34f),
        new Column("격노", "_useInRage", 34f),
        new Column("패링", "_parryable", 34f),
        new Column("강 공격", "_isHeavy", 54f),
        new Column("넉백", "_knockback", 80f),
        new Column("검기", "_releasesSwordWave", 34f, attack => attack.Shape == EliteAttack.AttackShape.WeaponTrace),
        new Column("속도", "_projectileSpeed", 50f, FiresProjectile),
        new Column("사거리", "_projectileRange", 50f, UsesRange),
        new Column("발사 지연", "_projectileDelay", 64f, FiresProjectile),
    };

    private readonly List<SerializedObject> _rows = new List<SerializedObject>();

    private GUIContent[] _headers;
    private GUIStyle _centeredLabel;
    private Vector2 _scroll;

    [MenuItem(MenuPath)]
    private static void Open()
    {
        EliteAttackTableWindow window = GetWindow<EliteAttackTableWindow>("엘리트 공격 수치");
        window.minSize = new Vector2(MinWindowWidth, MinWindowHeight);
    }

    private void OnEnable()
    {
        Reload();
    }

    // 공격 에셋을 추가·삭제·이름 변경하면 목록을 다시 읽는다.
    private void OnProjectChange()
    {
        Reload();
        Repaint();
    }

    private void OnGUI()
    {
        _centeredLabel ??= new GUIStyle(EditorStyles.label) { alignment = TextAnchor.MiddleCenter };

        DrawToolbar();

        if (_rows.Count == 0)
        {
            EditorGUILayout.HelpBox($"{EliteAttackDataCollector.AttackFolder} 폴더에 공격 데이터가 없습니다.", MessageType.Info);
            return;
        }

        _scroll = EditorGUILayout.BeginScrollView(_scroll);

        DrawHeader();
        for (int i = 0; i < _rows.Count; i++)
        {
            DrawRow(_rows[i], i);
        }

        EditorGUILayout.EndScrollView();
    }

    private void DrawToolbar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        GUILayout.Label($"공격 {_rows.Count}개 · 이름을 누르면 에셋을 선택합니다", EditorStyles.miniLabel);
        GUILayout.FlexibleSpace();

        if (GUILayout.Button("새로고침", EditorStyles.toolbarButton))
        {
            Reload();
        }

        EditorGUILayout.EndHorizontal();
    }

    private void DrawHeader()
    {
        EditorGUILayout.BeginHorizontal();
        GUILayout.Label("공격", EditorStyles.boldLabel, GUILayout.Width(NameWidth));

        for (int i = 0; i < Columns.Length; i++)
        {
            GUILayout.Label(_headers[i], EditorStyles.boldLabel, GUILayout.Width(Columns[i].Width));
        }

        EditorGUILayout.EndHorizontal();
    }

    private void DrawRow(SerializedObject row, int index)
    {
        var attack = row.targetObject as EliteAttackData;
        if (attack == null)
            return;

        row.Update();

        Rect rect = EditorGUILayout.BeginHorizontal(GUILayout.Height(RowHeight));
        if (index % 2 == 1)
        {
            EditorGUI.DrawRect(rect, new Color(0f, 0f, 0f, RowShade));
        }

        if (GUILayout.Button(attack.name, EditorStyles.label, GUILayout.Width(NameWidth)))
        {
            Selection.activeObject = attack;
            EditorGUIUtility.PingObject(attack);
        }

        foreach (Column column in Columns)
        {
            DrawCell(row, attack, column);
        }

        EditorGUILayout.EndHorizontal();

        row.ApplyModifiedProperties();
    }

    private void DrawCell(SerializedObject row, EliteAttackData attack, Column column)
    {
        if (column.IsUsedBy != null && !column.IsUsedBy(attack))
        {
            GUILayout.Label("-", _centeredLabel, GUILayout.Width(column.Width));
            return;
        }

        SerializedProperty property = row.FindProperty(column.Property);
        EditorGUILayout.PropertyField(property, GUIContent.none, GUILayout.Width(column.Width));
    }

    private void Reload()
    {
        _rows.Clear();

        foreach (EliteAttackData attack in EliteAttackDataCollector.LoadAttacks())
        {
            _rows.Add(new SerializedObject(attack));
        }

        _headers = CreateHeaders();
    }

    // 머리글에 마우스를 올리면 해당 필드의 툴팁이 나온다.
    private GUIContent[] CreateHeaders()
    {
        var headers = new GUIContent[Columns.Length];
        SerializedObject sample = _rows.Count > 0 ? _rows[0] : null;

        for (int i = 0; i < Columns.Length; i++)
        {
            string tooltip = sample?.FindProperty(Columns[i].Property)?.tooltip ?? string.Empty;
            headers[i] = new GUIContent(Columns[i].Title, tooltip);
        }

        return headers;
    }

    private static bool FiresProjectile(EliteAttackData attack)
    {
        return attack.Shape == EliteAttack.AttackShape.Projectile || attack.ReleasesSwordWave;
    }

    private static bool UsesRange(EliteAttackData attack)
    {
        return FiresProjectile(attack) || attack.Shape == EliteAttack.AttackShape.Line;
    }
}
