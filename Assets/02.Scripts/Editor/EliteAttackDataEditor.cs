using UnityEditor;
using UnityEngine;

// EliteAttackData 인스펙터. 공격 형태(Shape)에 맞는 항목만 접고 펼 수 있는 묶음으로 보여 준다.
// 숨긴 항목의 값은 지워지지 않고 에셋에 그대로 남는다. 여러 에셋을 함께 고를 때 형태가 서로 다르면 모든 항목을 보여 준다.
[CustomEditor(typeof(EliteAttackData))]
[CanEditMultipleObjects]
public class EliteAttackDataEditor : Editor
{
    private const string FoldoutPrefsPrefix = "Melkidu.EliteAttackData.Foldout.";

    // 지금 그리는 묶음이 펼쳐져 있는지. EndGroup 이 들여쓰기를 되돌릴 때 쓴다.
    private static bool _isGroupExpanded;

    // 첫 판정 시간을 잰 애니메이터 상태 이름. 상태 이름을 바꾸면 다시 잰다.
    private string _measuredStateName;

    private SerializedProperty _stateName;
    private SerializedProperty _shape;
    private SerializedProperty _damage;
    private SerializedProperty _distance;
    private SerializedProperty _radius;
    private SerializedProperty _height;
    private SerializedProperty _fanAngle;
    private SerializedProperty _projectileSpeed;
    private SerializedProperty _projectileRange;
    private SerializedProperty _areaScale;
    private SerializedProperty _parryable;
    private SerializedProperty _isHeavy;
    private SerializedProperty _heavyAuraLeadTime;
    private SerializedProperty _firstHitTime;
    private SerializedProperty _useInNormal;
    private SerializedProperty _useInRage;
    private SerializedProperty _minUseDistance;
    private SerializedProperty _maxUseDistance;
    private SerializedProperty _knockback;
    private SerializedProperty _finisher;
    private SerializedProperty _finisherDelay;
    private SerializedProperty _swingCue;
    private SerializedProperty _impactCue;
    private SerializedProperty _projectileFlyCue;
    private SerializedProperty _projectileHitCue;
    private SerializedProperty _cameraShake;
    private SerializedProperty _cameraShakeStrength;
    private SerializedProperty _elementVfx;
    private SerializedProperty _vfxSource;
    private SerializedProperty _vfxDuration;
    private SerializedProperty _vfxLeadTime;
    private SerializedProperty _overrideVfxColor;
    private SerializedProperty _vfxColor;
    private SerializedProperty _vfxRadiusMultiplier;
    private SerializedProperty _vfxScale;
    private SerializedProperty _projectileVisual;
    private SerializedProperty _projectileHitVfx;
    private SerializedProperty _projectilePierce;
    private SerializedProperty _projectileDelay;
    private SerializedProperty _releasesSwordWave;
    private SerializedProperty _contactDelays;
    private SerializedProperty _tracking;
    private SerializedProperty _projectileEndScale;
    private SerializedProperty _projectileHomingSpeed;
    private SerializedProperty _projectileHomingMaxAngle;

    private bool IsShapeMixed => _shape.hasMultipleDifferentValues;
    private EliteAttack.AttackShape Shape => (EliteAttack.AttackShape)_shape.intValue;

    private bool ReleasesSwordWave => _releasesSwordWave.hasMultipleDifferentValues || _releasesSwordWave.boolValue;
    private bool HasElementVfx => _elementVfx.hasMultipleDifferentValues || _elementVfx.objectReferenceValue != null;
    private bool HasFinisher => _finisher.hasMultipleDifferentValues || _finisher.objectReferenceValue != null;

    // 낫 궤적만 쓰는 공격은 거리·반지름·높이를 쓰지 않는다. 검기를 함께 날리면 검기 위치와 폭으로 쓴다.
    private bool UsesHitArea => !ShapeIs(EliteAttack.AttackShape.WeaponTrace) || IsShapeMixed || ReleasesSwordWave;

    private bool FiresProjectile => ShapeIs(EliteAttack.AttackShape.Projectile)
        || (ShapeIs(EliteAttack.AttackShape.WeaponTrace) && ReleasesSwordWave);

    private bool IsLane => FiresProjectile || ShapeIs(EliteAttack.AttackShape.Line);

    private void OnEnable()
    {
        _stateName = serializedObject.FindProperty("_stateName");
        _shape = serializedObject.FindProperty("_shape");
        _damage = serializedObject.FindProperty("_damage");
        _distance = serializedObject.FindProperty("_distance");
        _radius = serializedObject.FindProperty("_radius");
        _height = serializedObject.FindProperty("_height");
        _fanAngle = serializedObject.FindProperty("_fanAngle");
        _projectileSpeed = serializedObject.FindProperty("_projectileSpeed");
        _projectileRange = serializedObject.FindProperty("_projectileRange");
        _areaScale = serializedObject.FindProperty("_areaScale");
        _parryable = serializedObject.FindProperty("_parryable");
        _isHeavy = serializedObject.FindProperty("_isHeavy");
        _heavyAuraLeadTime = serializedObject.FindProperty("_heavyAuraLeadTime");
        _firstHitTime = serializedObject.FindProperty(EliteFirstHitTimeBaker.FirstHitTimeProperty);
        _useInNormal = serializedObject.FindProperty("_useInNormal");
        _useInRage = serializedObject.FindProperty("_useInRage");
        _minUseDistance = serializedObject.FindProperty("_minUseDistance");
        _maxUseDistance = serializedObject.FindProperty("_maxUseDistance");
        _knockback = serializedObject.FindProperty("_knockback");
        _finisher = serializedObject.FindProperty("_finisher");
        _finisherDelay = serializedObject.FindProperty("_finisherDelay");
        _swingCue = serializedObject.FindProperty("_swingCue");
        _impactCue = serializedObject.FindProperty("_impactCue");
        _projectileFlyCue = serializedObject.FindProperty("_projectileFlyCue");
        _projectileHitCue = serializedObject.FindProperty("_projectileHitCue");
        _cameraShake = serializedObject.FindProperty("_cameraShake");
        _cameraShakeStrength = serializedObject.FindProperty("_cameraShakeStrength");
        _elementVfx = serializedObject.FindProperty("_elementVfx");
        _vfxSource = serializedObject.FindProperty("_vfxSource");
        _vfxDuration = serializedObject.FindProperty("_vfxDuration");
        _vfxLeadTime = serializedObject.FindProperty("_vfxLeadTime");
        _overrideVfxColor = serializedObject.FindProperty("_overrideVfxColor");
        _vfxColor = serializedObject.FindProperty("_vfxColor");
        _vfxRadiusMultiplier = serializedObject.FindProperty("_vfxRadiusMultiplier");
        _vfxScale = serializedObject.FindProperty("_vfxScale");
        _projectileVisual = serializedObject.FindProperty("_projectileVisual");
        _projectileHitVfx = serializedObject.FindProperty("_projectileHitVfx");
        _projectilePierce = serializedObject.FindProperty("_projectilePierce");
        _projectileDelay = serializedObject.FindProperty("_projectileDelay");
        _releasesSwordWave = serializedObject.FindProperty("_releasesSwordWave");
        _contactDelays = serializedObject.FindProperty("_contactDelays");
        _tracking = serializedObject.FindProperty("_tracking");
        _projectileEndScale = serializedObject.FindProperty("_projectileEndScale");
        _projectileHomingSpeed = serializedObject.FindProperty("_projectileHomingSpeed");
        _projectileHomingMaxAngle = serializedObject.FindProperty("_projectileHomingMaxAngle");

        SyncFirstHitTime();
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        DrawSummary();
        DrawBasic();
        if (_measuredStateName != _stateName.stringValue)
        {
            SyncFirstHitTime();
        }

        DrawHitArea();
        DrawParryAndAi();
        DrawProjectile();
        DrawTracking();
        DrawFinisher();
        DrawSound();
        DrawCameraShake();
        DrawElementVfx();

        serializedObject.ApplyModifiedProperties();
    }

    // 형태와 예고 색, 패링 누적 여부처럼 여러 값에서 정해지는 결과를 한 줄로 보여 준다.
    private void DrawSummary()
    {
        if (serializedObject.isEditingMultipleObjects)
            return;

        var attack = (EliteAttackData)target;
        string shape = GetShapeLabel(attack.Shape) + (attack.ReleasesSwordWave ? " + 검기" : string.Empty);
        string warning = attack.UsesDangerWarning ? "빨간 예고" : "노란 예고";
        string stack = attack.AddsParryStack ? "패링 누적 오름" : "패링 누적 없음";
        string telegraph = attack.UsesGroundTelegraph ? "바닥 예고 있음" : "바닥 예고 없음";

        EditorGUILayout.HelpBox($"{shape} · {warning} · {stack} · {telegraph}", MessageType.None);
        EditorGUILayout.Space(2f);
    }

    private void DrawBasic()
    {
        if (BeginGroup("Basic", "기본"))
        {
            Field(_stateName, "애니메이터 상태");
            Field(_shape, "공격 형태");
            Field(_damage, "데미지");
            Field(_knockback, "넉백");

            if (!IsShapeMixed && Shape == EliteAttack.AttackShape.Unset)
            {
                EditorGUILayout.HelpBox("공격 형태가 지정되지 않았습니다.", MessageType.Warning);
            }
        }

        EndGroup();
    }

    private void DrawHitArea()
    {
        if (BeginGroup("HitArea", "판정 범위"))
        {
            if (!IsShapeMixed && Shape == EliteAttack.AttackShape.WeaponTrace)
            {
                Field(_releasesSwordWave, "검기도 함께 날림");
                EditorGUILayout.PropertyField(_contactDelays, new GUIContent("맞는 순간 (판정 시작 후 초)", _contactDelays.tooltip), true);

                string message = ReleasesSwordWave
                    ? "낫은 궤적 띠가 지나간 자리로 판정합니다. 아래 값은 검기의 시작 위치와 폭에 쓰입니다."
                    : "낫보다 바깥으로 넓힌 궤적 띠가 지나간 자리로 판정하므로 거리·반지름·높이를 쓰지 않습니다. 띠 크기는 엘리트 프리팹의 EliteAttack(낫 궤적 판정)에서 정합니다.";
                EditorGUILayout.HelpBox(message, MessageType.Info);
            }

            if (UsesHitArea)
            {
                Field(_distance, GetDistanceLabel());
                Field(_radius, GetRadiusLabel());
                Field(_height, "높이");
            }

            if (ShapeIs(EliteAttack.AttackShape.Fan))
            {
                Field(_fanAngle, "부채꼴 각도");
            }

            if (UsesHitArea)
            {
                Field(_areaScale, "범위 배율 (판정 + 효과)");
            }
        }

        EndGroup();
    }

    private void DrawParryAndAi()
    {
        if (BeginGroup("ParryAi", "패링 · AI"))
        {
            Field(_parryable, "패링 가능");
            Field(_isHeavy, "강 공격");
            if (_isHeavy.hasMultipleDifferentValues || _isHeavy.boolValue)
            {
                Field(_heavyAuraLeadTime, "붉은 기운 시간");
                DrawHeavyTiming();
            }

            Field(_useInNormal, "일반 상태 풀");
            Field(_useInRage, "격노 상태 풀");
            Field(_minUseDistance, "최소 사용 거리");
            Field(_maxUseDistance, "최대 사용 거리");

            bool hasMixedDistance = _minUseDistance.hasMultipleDifferentValues || _maxUseDistance.hasMultipleDifferentValues;
            if (!hasMixedDistance && _minUseDistance.floatValue > _maxUseDistance.floatValue)
            {
                EditorGUILayout.HelpBox("최소 사용 거리가 최대 사용 거리보다 커서 AI 가 이 공격을 고르지 못합니다.", MessageType.Warning);
            }
        }

        EndGroup();
    }

    // 붉은 기운 시간과 측정한 첫 판정 시간으로 정해지는 예고 시간을 보여 준다.
    private void DrawHeavyTiming()
    {
        if (serializedObject.isEditingMultipleObjects)
            return;

        float firstHit = _firstHitTime.floatValue;
        if (firstHit < 0f)
        {
            EditorGUILayout.HelpBox(
                $"애니메이터 상태 '{_stateName.stringValue}'에서 첫 판정(AnimEvent_HitOn)을 찾지 못해 기본 예고 시간을 씁니다.",
                MessageType.Warning);
            return;
        }

        float lead = _heavyAuraLeadTime.floatValue;
        float telegraph = Mathf.Max(0f, lead - firstHit);
        string message = $"예고 {telegraph:F2}초 + 모션의 첫 판정까지 {firstHit:F2}초 = 판정 {telegraph + firstHit:F2}초 전부터 붉은 기운 (자동 계산)";
        if (firstHit > lead)
        {
            message += " · 모션이 붉은 기운 시간보다 길어 예고 없이 바로 공격합니다.";
        }

        EditorGUILayout.HelpBox(message, MessageType.Info);
    }

    // 공격 하나를 열 때 애니메이터에서 첫 판정 시간을 다시 재서, 에셋 값이 다르면 바로 고친다.
    private void SyncFirstHitTime()
    {
        if (serializedObject.isEditingMultipleObjects)
            return;

        _measuredStateName = _stateName.stringValue;
        float measured = EliteFirstHitTimeBaker.Measure(_measuredStateName);
        if (Mathf.Abs(_firstHitTime.floatValue - measured) < EliteFirstHitTimeBaker.SaveTolerance)
            return;

        _firstHitTime.floatValue = measured;
        serializedObject.ApplyModifiedPropertiesWithoutUndo();
    }

    private void DrawProjectile()
    {
        if (!IsLane)
            return;

        string title = FiresProjectile ? "투사체 · 검기" : "빔";
        if (BeginGroup("Projectile", title))
        {
            if (FiresProjectile)
            {
                Field(_projectileSpeed, "속도");
                Field(_projectileRange, "사거리");
                Field(_projectileDelay, "발사 지연");
                Field(_projectilePierce, "관통");
                Field(_projectileVisual, "외형 프리팹");
                Field(_projectileHitVfx, "명중 효과");
                Field(_projectileEndScale, "도착 크기 배율");
                Field(_projectileHomingSpeed, "유도 속도 (도/초)");

                if (_projectileHomingSpeed.hasMultipleDifferentValues || _projectileHomingSpeed.floatValue > 0f)
                {
                    Field(_projectileHomingMaxAngle, "최대 유도 각도");
                    EditorGUILayout.HelpBox("유도는 공격 중 추적(추적 켜기)이 켜진 공격에서만 플레이어를 쫓습니다.", MessageType.Info);
                }

                // 땅 속성 효과가 없으면 효과 묶음이 접히므로, 투사체에도 쓰이는 두 값은 여기서 보여 준다.
                if (!HasElementVfx)
                {
                    Field(_vfxSource, "발사 위치");
                    Field(_vfxScale, "효과 크기 배율");
                }
            }
            else
            {
                Field(_projectileRange, "빔 길이");
            }
        }

        EndGroup();
    }

    // 타격 사이에 다시 조준하고 내딛는 설정. 투사체 조준 항목은 투사체를 쏘는 공격에만 보여 준다.
    private void DrawTracking()
    {
        if (BeginGroup("Tracking", "공격 중 추적"))
        {
            SerializedProperty enabled = _tracking.FindPropertyRelative("_enabled");
            Field(enabled, "추적");

            if (enabled.hasMultipleDifferentValues || enabled.boolValue)
            {
                Field(_tracking.FindPropertyRelative("_turnSpeed"), "회전 속도 (도/초)");
                Field(_tracking.FindPropertyRelative("_maxTurnPerHit"), "타격당 최대 회전");

                SerializedProperty lunges = _tracking.FindPropertyRelative("_lungeDistances");
                EditorGUILayout.PropertyField(lunges, new GUIContent("타격별 내딛기 거리", lunges.tooltip), true);
                Field(_tracking.FindPropertyRelative("_keepDistance"), "유지 거리");
                Field(_tracking.FindPropertyRelative("_lungeDuration"), "내딛는 시간");

                if (FiresProjectile)
                {
                    SerializedProperty aim = _tracking.FindPropertyRelative("_aimProjectile");
                    Field(aim, "투사체 조준");
                    if (aim.hasMultipleDifferentValues || aim.boolValue)
                    {
                        Field(_tracking.FindPropertyRelative("_leadRatio"), "예측 비율");
                        Field(_tracking.FindPropertyRelative("_maxAimAngle"), "최대 조준 각도");
                    }
                }

                EditorGUILayout.HelpBox("휘두르는 중(판정 창)에는 추적하지 않고, 이전 타격이 끝난 뒤 다음 타격 전까지만 돕니다. 격노·패링 배율은 엘리트 프리팹의 EliteAttack 에서 정합니다.", MessageType.Info);
            }
        }

        EndGroup();
    }

    private void DrawFinisher()
    {
        if (BeginGroup("Finisher", "마무리 타격"))
        {
            Field(_finisher, "마무리 공격");

            if (HasFinisher)
            {
                Field(_finisherDelay, "효과 지연");
            }
        }

        EndGroup();
    }

    private void DrawSound()
    {
        if (BeginGroup("Sound", "소리"))
        {
            Field(_swingCue, "휘두르기");
            Field(_impactCue, "충격음");

            if (FiresProjectile)
            {
                Field(_projectileFlyCue, "투사체 비행음");
                Field(_projectileHitCue, "투사체 명중음");
            }
        }

        EndGroup();
    }

    private void DrawCameraShake()
    {
        if (BeginGroup("CameraShake", "카메라 흔들림"))
        {
            Field(_cameraShake, "프리셋");

            if (_cameraShake.hasMultipleDifferentValues || _cameraShake.objectReferenceValue != null)
            {
                Field(_cameraShakeStrength, "세기 배율");
            }
        }

        EndGroup();
    }

    private void DrawElementVfx()
    {
        if (BeginGroup("ElementVfx", "땅 속성 효과"))
        {
            Field(_elementVfx, "효과 프리팹");

            if (HasElementVfx)
            {
                Field(_vfxSource, "효과 위치");
                Field(_vfxDuration, "재생 시간");
                Field(_vfxLeadTime, "먼저 재생");
                Field(_vfxRadiusMultiplier, "반지름 배율");
                Field(_vfxScale, "크기 배율");
                Field(_overrideVfxColor, "색 바꾸기");

                if (_overrideVfxColor.hasMultipleDifferentValues || _overrideVfxColor.boolValue)
                {
                    Field(_vfxColor, "색");
                }
            }
        }

        EndGroup();
    }

    private bool ShapeIs(EliteAttack.AttackShape shape)
    {
        return IsShapeMixed || Shape == shape;
    }

    private string GetDistanceLabel()
    {
        if (IsShapeMixed)
            return "거리";

        if (IsLane)
            return "시작 거리";

        return Shape == EliteAttack.AttackShape.Fan ? "꼭짓점 거리" : "중심 거리";
    }

    private string GetRadiusLabel()
    {
        if (IsShapeMixed)
            return "반지름";

        if (IsLane)
            return "폭의 절반";

        return Shape == EliteAttack.AttackShape.Fan ? "부채꼴 길이" : "반지름";
    }

    private static string GetShapeLabel(EliteAttack.AttackShape shape)
    {
        switch (shape)
        {
            case EliteAttack.AttackShape.ForwardCircle:
                return "정면 원";
            case EliteAttack.AttackShape.AroundSelf:
                return "주변 원";
            case EliteAttack.AttackShape.Projectile:
                return "투사체";
            case EliteAttack.AttackShape.Line:
                return "직선 빔";
            case EliteAttack.AttackShape.WeaponTrace:
                return "낫 궤적";
            case EliteAttack.AttackShape.Fan:
                return "부채꼴";
            default:
                return "형태 없음";
        }
    }

    // 원래 필드의 툴팁은 유지하고 이름만 한국어로 바꾼다.
    private static void Field(SerializedProperty property, string label)
    {
        EditorGUILayout.PropertyField(property, new GUIContent(label, property.tooltip));
    }

    // 묶음을 펼친 상태는 이 PC 의 EditorPrefs 에 남아 다른 공격 에셋을 열어도 유지된다.
    private static bool BeginGroup(string key, string title)
    {
        string prefsKey = FoldoutPrefsPrefix + key;
        bool expanded = EditorPrefs.GetBool(prefsKey, true);
        bool next = EditorGUILayout.BeginFoldoutHeaderGroup(expanded, title);

        if (next != expanded)
        {
            EditorPrefs.SetBool(prefsKey, next);
        }

        if (next)
        {
            EditorGUI.indentLevel++;
        }

        _isGroupExpanded = next;
        return next;
    }

    private static void EndGroup()
    {
        if (_isGroupExpanded)
        {
            EditorGUI.indentLevel--;
        }

        _isGroupExpanded = false;
        EditorGUILayout.EndFoldoutHeaderGroup();
        EditorGUILayout.Space(2f);
    }
}
