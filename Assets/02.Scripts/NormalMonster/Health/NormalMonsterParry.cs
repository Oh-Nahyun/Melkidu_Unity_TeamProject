using System;
using UnityEngine;

// 일반 몬스터가 패링당했을 때의 결과를 정한다. 패링 성공 판정은 플레이어가 하고 OnParried를 호출한다.
// 패링 가능 구간은 NormalMonsterAttack이 공격 판정 구간에 맞춰 열고 닫는다.
// 누적·그로기 시간은 ParryStack이 관리하고, 그로기 진입·해제는 NormalMonsterAnimation.SetGroggy로 넘긴다.
[RequireComponent(typeof(NormalMonster))]
[RequireComponent(typeof(NormalMonsterAnimation))]
[RequireComponent(typeof(ParryStack))]
public class NormalMonsterParry : MonoBehaviour, IParryable
{
    [Tooltip("공격이 패링당했을 때 맞부딪힌 지점에서 재생하는 소리. 비워 두면 재생하지 않는다")]
    [SerializeField]
    private SoundCue _parriedSoundCue;

    private NormalMonster _monster;
    private NormalMonsterAnimation _animation;
    private ParryStack _parryStack;

    // 밀쳐낼 때 발밑에서 퍼지는 파형. 없으면 이펙트 없이 밀쳐낸다.
    private NormalMonsterPushWaveEffect _pushWaveEffect;

    // 공격 판정 구간에 맞춰 열리고 닫히는 패링 가능 구간.
    private bool _isParryWindowOpen;

    public bool IsParryableAttackActive => _isParryWindowOpen && !_monster.IsDead;

    // 열려 있던 공격이 패링당한 직후에 호출된다. NormalMonsterAttack이 구독해 그 공격의 피해를 취소한다.
    public event Action Parried;

    private void Awake()
    {
        _monster = GetComponent<NormalMonster>();
        _animation = GetComponent<NormalMonsterAnimation>();
        _parryStack = GetComponent<ParryStack>();
        _pushWaveEffect = GetComponent<NormalMonsterPushWaveEffect>();

        // 그로기 시간은 기획 수치(NormalMonsterStat)를 따른다. ParryStack 인스펙터에 남은 값은 덮어쓴다.
        _parryStack.SetGroggyDuration(_monster.Stat.ParryGroggyDuration);
    }

    // 풀에서 다시 꺼낼 때도 구간이 닫힌 상태로 시작한다.
    private void OnEnable()
    {
        _isParryWindowOpen = false;
        _parryStack.GroggyChanged += OnGroggyChanged;
    }

    private void OnDisable()
    {
        _isParryWindowOpen = false;
        _parryStack.GroggyChanged -= OnGroggyChanged;
    }

    // 패링 가능 구간을 연다. NormalMonsterAttack이 공격 판정 구간을 열 때 호출한다.
    public void OpenParryWindow()
    {
        _isParryWindowOpen = true;
    }

    // 패링 가능 구간을 닫는다. NormalMonsterAttack이 판정 구간을 닫거나 공격을 그만둘 때 호출한다.
    public void CloseParryWindow()
    {
        _isParryWindowOpen = false;
    }

    public ParryResult OnParried(in ParryContext context)
    {
        if (!IsParryableAttackActive)
            return ParryResult.Blocked;

        // 같은 공격이 두 번 패링되지 않게 구간을 먼저 닫는다.
        _isParryWindowOpen = false;

        // 그로기에 들어가면 Add 안에서 GroggyChanged가 먼저 호출되어, Groggy 파라미터가 같은 프레임에 켜진다.
        ParryResult result = _parryStack.Add();
        if (result != ParryResult.Blocked)
        {
            _animation.PlayParried();

            // 주변 잡몹을 밀쳐낸다. 반경·거리는 NormalMonsterStat에 있고, AttackManager가 없는 씬에서는 밀쳐내지 않는다.
            if (AttackManager.Instance != null)
            {
                AttackManager.Instance.PushAround(_monster);

                // 밀쳐내기 범위까지 퍼지는 파형을 보여 준다.
                if (_pushWaveEffect != null)
                {
                    _pushWaveEffect.Play();
                }
            }
        }

        // 결과가 Blocked여도 이번 공격은 막힌 것이므로 피해가 들어가지 않게 알린다.
        Parried?.Invoke();
        PlayParriedSound(context.HitPoint);

        return result;
    }

    // 패링 소리는 결과(Blocked·Staggered·Groggy)와 상관없이 공격이 막힐 때마다 낸다.
    private void PlayParriedSound(Vector3 hitPoint)
    {
        if (_parriedSoundCue == null || SoundManager.Instance == null)
            return;

        SoundManager.Instance.Play(_parriedSoundCue, hitPoint);
    }

    private void OnGroggyChanged(bool isGroggy)
    {
        _animation.SetGroggy(isGroggy);
    }
}
