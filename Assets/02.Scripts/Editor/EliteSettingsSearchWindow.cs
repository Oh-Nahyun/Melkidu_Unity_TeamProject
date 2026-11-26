using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// Tools > Elite > 설정 찾기. 엘리트에 붙은 우리 스크립트의 인스펙터 값을 한 창에 모으고 검색해서 그 자리에서 고친다.
// 필드 이름·표시 이름·Header·Tooltip·컴포넌트 이름을 검색한다. 띄어쓰기로 나눈 단어가 모두 들어 있어야 남는다.
public class EliteSettingsSearchWindow : EditorWindow
{
    private const string MenuPath = "Tools/Elite/설정 찾기";
    private const string OurScriptsFolder = "Assets/02.Scripts/";
    private const string DefaultPrefabPath = "Assets/03.Prefabs/Elite/EliteMonster.prefab";
    private const float MinWindowWidth = 360f;
    private const float MinWindowHeight = 300f;
    private const float HeaderLabelWidth = 0.4f;

    private const BindingFlags FieldFlags =
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    // 검색 대상 필드 하나
    private class Entry
    {
        public string PropertyPath;
        public string Header;
        public string Tooltip;
        public GUIContent Label;
        public string SearchText;
    }

    // 컴포넌트 하나와 그 필드들
    private class ComponentGroup
    {
        public MonoBehaviour Component;
        public SerializedObject SerializedObject;
        public string Title;
        public readonly List<Entry> Entries = new List<Entry>();
    }

    private readonly List<ComponentGroup> _groups = new List<ComponentGroup>();
    private readonly List<Entry> _visible = new List<Entry>();

    private GameObject _target;
    private bool _followSelection = true;
    private bool _hideAssignedReferences = true;
    private string _query = string.Empty;
    private Vector2 _scroll;

    [MenuItem(MenuPath)]
    private static void Open()
    {
        EliteSettingsSearchWindow window = GetWindow<EliteSettingsSearchWindow>("엘리트 설정 찾기");
        window.minSize = new Vector2(MinWindowWidth, MinWindowHeight);
    }

    private void OnEnable()
    {
        if (!TryFollowSelection())
        {
            SetTarget(AssetDatabase.LoadAssetAtPath<GameObject>(DefaultPrefabPath));
        }
    }

    private void OnSelectionChange()
    {
        if (_followSelection && TryFollowSelection())
        {
            Repaint();
        }
    }

    // 컴포넌트를 붙이거나 뗀 뒤에도 목록이 맞도록 창에 돌아올 때 다시 모은다.
    private void OnFocus()
    {
        Rebuild();
    }

    private bool TryFollowSelection()
    {
        GameObject selected = Selection.activeGameObject;
        if (selected == null)
            return false;

        EliteRig rig = selected.GetComponentInParent<EliteRig>(true);
        if (rig == null)
            return false;

        SetTarget(rig.gameObject);
        return true;
    }

    private void SetTarget(GameObject target)
    {
        if (_target == target)
            return;

        _target = target;
        Rebuild();
    }

    private void OnGUI()
    {
        DrawToolbar();

        if (_target == null)
        {
            EditorGUILayout.HelpBox("엘리트(EliteRig)가 있는 오브젝트나 프리팹을 선택하세요.", MessageType.Info);
            return;
        }

        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        int shown = 0;
        foreach (ComponentGroup group in _groups)
        {
            shown += DrawGroup(group);
        }

        if (shown == 0)
        {
            EditorGUILayout.HelpBox($"'{_query}' 에 맞는 설정이 없습니다.", MessageType.None);
        }

        EditorGUILayout.EndScrollView();
    }

    private void DrawToolbar()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            var picked = (GameObject)EditorGUILayout.ObjectField(_target, typeof(GameObject), true);
            if (picked != _target)
            {
                _followSelection = false;
                SetTarget(picked);
            }

            _followSelection = GUILayout.Toggle(_followSelection, "선택 따라가기", GUILayout.ExpandWidth(false));
        }

        _query = EditorGUILayout.TextField("검색", _query, EditorStyles.toolbarSearchField);
        _hideAssignedReferences = EditorGUILayout.ToggleLeft("연결된 참조 숨기기 (머티리얼·사운드 큐·프리팹 등)", _hideAssignedReferences);
    }

    // 드래그로 연결하는 참조가 채워져 있는지. 참조 목록은 칸이 하나 이상이고 모두 채워져 있어야 한다.
    private static bool IsAssignedReference(SerializedProperty property)
    {
        if (property == null)
            return false;

        if (property.propertyType == SerializedPropertyType.ObjectReference)
            return property.objectReferenceValue != null;

        if (!property.isArray || property.propertyType == SerializedPropertyType.String || property.arraySize == 0)
            return false;

        for (int i = 0; i < property.arraySize; i++)
        {
            SerializedProperty element = property.GetArrayElementAtIndex(i);
            if (element.propertyType != SerializedPropertyType.ObjectReference || element.objectReferenceValue == null)
                return false;
        }

        return true;
    }

    // 검색에 맞는 필드가 있으면 컴포넌트 제목과 함께 그리고, 그린 개수를 돌려준다.
    private int DrawGroup(ComponentGroup group)
    {
        if (group.Component == null)
            return 0;

        SerializedObject serializedObject = group.SerializedObject;
        serializedObject.Update();

        string[] words = SplitQuery(_query);
        _visible.Clear();
        bool titleMatches = Matches(group.Title.ToLowerInvariant(), words);
        foreach (Entry entry in group.Entries)
        {
            if (!titleMatches && !Matches(entry.SearchText, words))
                continue;

            if (_hideAssignedReferences && IsAssignedReference(serializedObject.FindProperty(entry.PropertyPath)))
                continue;

            _visible.Add(entry);
        }

        if (_visible.Count == 0)
            return 0;

        EditorGUILayout.Space();
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField(group.Title, EditorStyles.boldLabel);
            if (GUILayout.Button("선택", GUILayout.ExpandWidth(false)))
            {
                Selection.activeObject = group.Component;
                EditorGUIUtility.PingObject(group.Component);
            }
        }

        string lastHeader = null;
        float labelWidth = EditorGUIUtility.labelWidth;
        EditorGUIUtility.labelWidth = position.width * HeaderLabelWidth;
        foreach (Entry entry in _visible)
        {
            if (!string.IsNullOrEmpty(entry.Header) && entry.Header != lastHeader)
            {
                EditorGUILayout.LabelField(entry.Header, EditorStyles.miniBoldLabel);
                lastHeader = entry.Header;
            }

            SerializedProperty property = serializedObject.FindProperty(entry.PropertyPath);
            if (property != null)
            {
                EditorGUILayout.PropertyField(property, entry.Label, true);
            }
        }

        EditorGUIUtility.labelWidth = labelWidth;
        serializedObject.ApplyModifiedProperties();
        return _visible.Count;
    }

    private void Rebuild()
    {
        _groups.Clear();
        if (_target == null)
            return;

        foreach (MonoBehaviour component in _target.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (component == null || !IsOurScript(component))
                continue;

            ComponentGroup group = BuildGroup(component);
            if (group.Entries.Count > 0)
            {
                _groups.Add(group);
            }
        }
    }

    private static bool IsOurScript(MonoBehaviour component)
    {
        var script = MonoScript.FromMonoBehaviour(component);
        return script != null && AssetDatabase.GetAssetPath(script).StartsWith(OurScriptsFolder, StringComparison.Ordinal);
    }

    private ComponentGroup BuildGroup(MonoBehaviour component)
    {
        Type type = component.GetType();
        string title = component.transform == _target.transform
            ? type.Name
            : $"{type.Name}  ({component.name})";

        var group = new ComponentGroup
        {
            Component = component,
            SerializedObject = new SerializedObject(component),
            Title = title,
        };

        Dictionary<string, FieldMeta> meta = CollectFieldMeta(type);
        SerializedProperty iterator = group.SerializedObject.GetIterator();
        bool enterChildren = true;
        while (iterator.NextVisible(enterChildren))
        {
            enterChildren = false;
            if (iterator.propertyPath == "m_Script")
                continue;

            meta.TryGetValue(iterator.name, out FieldMeta fieldMeta);
            var entry = new Entry
            {
                PropertyPath = iterator.propertyPath,
                Header = fieldMeta.Header,
                Tooltip = fieldMeta.Tooltip,
                Label = new GUIContent(iterator.displayName, fieldMeta.Tooltip),
            };
            entry.SearchText = string.Join(" ", type.Name, entry.Header, iterator.displayName, iterator.name, entry.Tooltip)
                .ToLowerInvariant();
            group.Entries.Add(entry);
        }

        return group;
    }

    // 필드별 Header 와 Tooltip. Header 는 다음 Header 가 나올 때까지 아래 필드에 이어진다.
    private struct FieldMeta
    {
        public string Header;
        public string Tooltip;
    }

    private static Dictionary<string, FieldMeta> CollectFieldMeta(Type type)
    {
        var result = new Dictionary<string, FieldMeta>();
        var chain = new Stack<Type>();
        for (Type current = type; current != null && current != typeof(MonoBehaviour); current = current.BaseType)
        {
            chain.Push(current);
        }

        while (chain.Count > 0)
        {
            string header = null;
            foreach (FieldInfo field in chain.Pop().GetFields(FieldFlags))
            {
                HeaderAttribute headerAttribute = field.GetCustomAttribute<HeaderAttribute>();
                if (headerAttribute != null)
                {
                    header = headerAttribute.header;
                }

                result[field.Name] = new FieldMeta
                {
                    Header = header,
                    Tooltip = field.GetCustomAttribute<TooltipAttribute>()?.tooltip,
                };
            }
        }

        return result;
    }

    private static string[] SplitQuery(string query)
    {
        return query.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
    }

    private static bool Matches(string text, string[] words)
    {
        foreach (string word in words)
        {
            if (!text.Contains(word))
                return false;
        }

        return true;
    }
}
