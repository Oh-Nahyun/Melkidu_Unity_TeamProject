using UnityEngine;

// 모델 자식 오브젝트(Animator가 있는 Demon)에 붙여, 받은 애니메이션 이벤트를 루트의 기능 컴포넌트로 넘긴다.
// 애니메이션 이벤트는 Animator와 같은 오브젝트의 컴포넌트만 받을 수 있어서 필요하다.
// 메서드 이름은 클립(Punch2, Walk1·Walk2·Run, Come-out1·Come-out2)에 저장된 이벤트 이름과 같아야 한다. 이름을 바꾸면 클립의 이벤트도 함께 바꿔야 한다.
public class NormalMonsterAnimationEventRelay : MonoBehaviour
{
    // Locomotion 블렌드 트리에서는 섞인 클립 모두의 이벤트가 호출된다.
    // 비중이 이보다 작은 클립의 발소리 이벤트는 무시해, 실제로 보이는 동작의 발소리만 낸다.
    private const float MinFootstepClipWeight = 0.5f;

    // 비워 두면 부모에서 찾는다. 공격 판정과 휘두르는 소리를 맡는다.
    [SerializeField] private NormalMonsterAttack _attack;

    // 비워 두면 부모에서 찾는다. 없으면 발소리를 내지 않는다.
    [SerializeField] private NormalMonsterFootstepSound _footstepSound;

    // 비워 두면 부모에서 찾는다. 없으면 할퀴기 궤적을 그리지 않는다.
    [SerializeField] private NormalMonsterClawTrail _clawTrail;

    // 비워 두면 부모에서 찾는다. 없으면 소환 소리를 내지 않는다.
    [SerializeField] private NormalMonsterSpawnSound _spawnSound;

    private void Awake()
    {
        if (_spawnSound == null)
        {
            _spawnSound = GetComponentInParent<NormalMonsterSpawnSound>();
        }

        if (_attack == null)
        {
            _attack = GetComponentInParent<NormalMonsterAttack>();
        }

        if (_footstepSound == null)
        {
            _footstepSound = GetComponentInParent<NormalMonsterFootstepSound>();
        }

        if (_clawTrail == null)
        {
            _clawTrail = GetComponentInParent<NormalMonsterClawTrail>();
        }
    }

    // Punch2 이벤트: 손을 휘두르기 시작할 때 할퀴기 궤적을 켠다.
    // 패링당해 역재생할 때 이 지점을 다시 지나도 궤적을 켜지 않는다.
    public void OnClawTrailBegin(AnimationEvent animationEvent)
    {
        if (_clawTrail == null || IsPlayingBackward(animationEvent))
            return;

        _clawTrail.Begin();
    }

    // Punch2 이벤트: 휘두르는 소리를 낸다. 소리가 커지기까지 시간이 걸려서 궤적보다 먼저 온다.
    // 패링당해 역재생할 때 이 지점을 다시 지나도 소리를 내지 않는다.
    public void OnAttackSwing(AnimationEvent animationEvent)
    {
        if (_attack == null || IsPlayingBackward(animationEvent))
            return;

        _attack.PlaySwingSound();
    }

    // Punch2 이벤트: 휘두르기가 끝날 때 할퀴기 궤적을 끈다.
    public void OnClawTrailEnd()
    {
        if (_clawTrail == null)
            return;

        _clawTrail.End();
    }

    // Come-out1 이벤트: 땅에서 올라오기 시작할 때 소환 소리를 낸다.
    public void OnSpawnRiseSound()
    {
        if (_spawnSound == null)
            return;

        _spawnSound.PlayRise();
    }

    // Come-out2 이벤트: 올라온 뒤 자세를 잡을 때 두 번째 소환 소리를 낸다.
    public void OnSpawnSettleSound()
    {
        if (_spawnSound == null)
            return;

        _spawnSound.PlaySettle();
    }

    // Walk1·Walk2·Run 이벤트: 발이 땅에 닿는 프레임.
    public void OnFootstep(AnimationEvent animationEvent)
    {
        if (_footstepSound == null || animationEvent.animatorClipInfo.weight < MinFootstepClipWeight)
            return;

        _footstepSound.PlayFootstep();
    }

    // Punch2 이벤트: 공격 판정 구간 시작. 이때부터 패링할 수 있다.
    // 패링당해 역재생할 때도 이벤트 지점을 지나며 호출되므로, 역재생 중에는 무시한다.
    public void OnParryWindowBegin(AnimationEvent animationEvent)
    {
        if (_attack == null || IsPlayingBackward(animationEvent))
            return;

        _attack.BeginHitWindow();
    }

    // Punch2 이벤트: 공격 판정 구간 끝. 여기까지 패링되지 않았으면 피해가 들어간다.
    public void OnParryWindowEnd()
    {
        if (_attack == null)
            return;

        _attack.EndHitWindow();
    }

    private static bool IsPlayingBackward(AnimationEvent animationEvent)
    {
        return animationEvent.animatorStateInfo.speed < 0f;
    }
}
