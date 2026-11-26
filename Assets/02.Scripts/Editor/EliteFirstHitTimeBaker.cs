using System;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// 공격 데이터마다 "모션 시작부터 첫 판정(AnimEvent_HitOn)까지의 시간"을 엘리트 애니메이터에서 측정해 _firstHitTime 에 채운다.
// 강 공격의 예고 시간이 이 값으로 정해지므로, 공격 데이터나 엘리트 애니메이션이 바뀌면 다시 측정한다.
// Tools > Elite > 첫 판정 시간 다시 측정 으로 직접 실행할 수도 있다.
public class EliteFirstHitTimeBaker : AssetPostprocessor
{
    private const string AnimationFolder = "Assets/07.Animations/Elite";
    private const string PrefabFolder = "Assets/03.Prefabs";
    public const string FirstHitTimeProperty = "_firstHitTime";

    // 측정하지 못한 공격에 넣는 값. EliteAttackData 의 기본값과 같다.
    public const float Unmeasured = -1f;

    // 이보다 작은 차이는 같은 값으로 보고 저장하지 않는다. 저장이 다시 임포트를 부르는 반복을 막는다.
    public const float SaveTolerance = 0.0001f;

    private static bool _bakeQueued;

    private static void OnPostprocessAllAssets(
        string[] importedAssets,
        string[] deletedAssets,
        string[] movedAssets,
        string[] movedFromAssetPaths
    )
    {
        bool changed = IsWatched(importedAssets)
            || IsWatched(deletedAssets)
            || IsWatched(movedAssets)
            || IsWatched(movedFromAssetPaths);

        if (!changed || _bakeQueued)
            return;

        // 임포트 도중에는 에셋을 저장하지 않고, 임포트가 끝난 뒤 한 번만 측정한다.
        _bakeQueued = true;
        EditorApplication.delayCall += () =>
        {
            _bakeQueued = false;
            BakeAll();
        };
    }

    [MenuItem("Tools/Elite/첫 판정 시간 다시 측정")]
    public static void BakeAll()
    {
        RuntimeAnimatorController controller = FindEliteController();
        if (controller == null)
        {
            Debug.LogWarning("[EliteFirstHitTimeBaker] EliteAttack 이 붙은 프리팹의 애니메이터 컨트롤러를 찾지 못해 첫 판정 시간을 측정하지 못했습니다.");
            return;
        }

        int updated = 0;
        foreach (EliteAttackData attack in EliteAttackDataCollector.LoadAttacks())
        {
            float measured = Measure(controller, attack.StateName);
            if (Mathf.Abs(attack.FirstHitTime - measured) < SaveTolerance)
                continue;

            var serialized = new SerializedObject(attack);
            serialized.FindProperty(FirstHitTimeProperty).floatValue = measured;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(attack);
            updated++;
        }

        if (updated > 0)
        {
            Debug.Log($"[EliteFirstHitTimeBaker] 공격 데이터 {updated}개의 첫 판정 시간을 갱신했습니다.");
        }
    }

    // 인스펙터가 공격 하나를 열 때 쓴다. 측정하지 못하면 Unmeasured.
    public static float Measure(string stateName)
    {
        RuntimeAnimatorController controller = FindEliteController();
        return controller != null ? Measure(controller, stateName) : Unmeasured;
    }

    // 상태 속도까지 반영한 실제 시간(초). 판정 시각표(EliteHitTimeline)처럼 0번 레이어만 본다.
    private static float Measure(RuntimeAnimatorController controller, string stateName)
    {
        if (string.IsNullOrEmpty(stateName))
            return Unmeasured;

        var overrides = controller as AnimatorOverrideController;
        var animatorController = (overrides != null ? overrides.runtimeAnimatorController : controller) as AnimatorController;
        if (animatorController == null || animatorController.layers.Length == 0)
            return Unmeasured;

        AnimatorState state = FindState(animatorController.layers[0].stateMachine, stateName);
        if (state == null || state.speed <= 0f || !(state.motion is AnimationClip clip))
            return Unmeasured;

        if (overrides != null && overrides[clip] != null)
        {
            clip = overrides[clip];
        }

        float hitTime = float.MaxValue;
        foreach (AnimationEvent animationEvent in AnimationUtility.GetAnimationEvents(clip))
        {
            if (animationEvent.functionName == nameof(EliteAttack.AnimEvent_HitOn))
            {
                hitTime = Mathf.Min(hitTime, animationEvent.time);
            }
        }

        return hitTime == float.MaxValue ? Unmeasured : hitTime / state.speed;
    }

    private static AnimatorState FindState(AnimatorStateMachine stateMachine, string stateName)
    {
        foreach (ChildAnimatorState child in stateMachine.states)
        {
            if (child.state.name == stateName)
                return child.state;
        }

        foreach (ChildAnimatorStateMachine child in stateMachine.stateMachines)
        {
            AnimatorState found = FindState(child.stateMachine, stateName);
            if (found != null)
                return found;
        }

        return null;
    }

    private static RuntimeAnimatorController FindEliteController()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder }))
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            if (prefab == null || !prefab.TryGetComponent(out EliteAttack _) || !prefab.TryGetComponent(out Animator animator))
                continue;

            if (animator.runtimeAnimatorController != null)
            {
                return animator.runtimeAnimatorController;
            }
        }

        return null;
    }

    private static bool IsWatched(string[] paths)
    {
        foreach (string path in paths)
        {
            if (path.StartsWith(EliteAttackDataCollector.AttackFolder + "/", StringComparison.Ordinal)
                || path.StartsWith(AnimationFolder + "/", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
