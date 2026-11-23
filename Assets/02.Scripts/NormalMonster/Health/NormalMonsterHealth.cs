using UnityEngine;

// 일반 몬스터가 받는 피격을 처리한다. 체력만 깎고, 그 뒤의 반응(피격 경직·사망)은 NormalMonsterAI에 알려 상태가 처리하게 한다.
// 피격·사망 애니메이션은 Hit·Dead 상태가 재생한다.
[RequireComponent(typeof(NormalMonster))]
[RequireComponent(typeof(NormalMonsterAI))]
public class NormalMonsterHealth : MonoBehaviour, IDamageable
{
    [Tooltip("피해를 입을 때 맞은 위치에서 재생하는 피격음. 큐에 클립이 여러 개면 매번 무작위로 하나를 고른다. 비워 두면 소리 없이 맞는다")]
    [SerializeField]
    private SoundCue _hitSoundCue;

    [Header("피격 섬광")]
    [Tooltip("맞았을 때 몸이 빛나는 색(HDR). 순백보다 살짝 따뜻한 흰색이 덜 튄다")]
    [SerializeField, ColorUsage(false, true)]
    private Color _hitFlashColor = new Color(1.1f, 1f, 0.9f);

    [Tooltip("가장자리뿐 아니라 몸 전체가 밝아지는 정도. 0이면 가장자리만 빛난다")]
    [SerializeField, Range(0f, 1f)]
    private float _hitFlashFill = 0.1f;

    [Tooltip("피격 섬광이 가장 밝은 상태에서 꺼질 때까지 걸리는 시간(초)")]
    [SerializeField, Min(0.01f)]
    private float _hitFlashDuration = 0.18f;

    private NormalMonster _normalMonster;
    private NormalMonsterAI _ai;

    // 맞은 자리에서 피를 뿜는 컴포넌트. 없으면 피 없이 맞는다.
    private NormalMonsterBloodEffect _bloodEffect;

    // 맞았을 때 몸을 빛나게 하는 컴포넌트. 없으면 빛나지 않고 맞는다.
    private NormalMonsterBodyFlash _bodyFlash;

    private void Awake()
    {
        _normalMonster = GetComponent<NormalMonster>();
        _ai = GetComponent<NormalMonsterAI>();
        _bloodEffect = GetComponent<NormalMonsterBloodEffect>();
        _bodyFlash = GetComponent<NormalMonsterBodyFlash>();
    }

    public void TakeDamage(DamageInfo damageInfo)
    {
        // 1. 이미 체력이 0 이하이거나 소환 중(무적)이면 아무것도 하지 않는다.
        if (_normalMonster.IsDead || _ai.IsSpawning)
        {
            return;
        }

        // 2. 피해량만큼 체력을 줄인다.
        _normalMonster.DecreaseHealth(damageInfo.Damage);

        // 3. 맞은 위치에서 피격음을 낸다. 죽는 일격에도 소리가 나야 하므로 사망 판단보다 먼저 재생한다.
        PlayHitSound(damageInfo.HitPoint);

        // 맞은 자리에서 피를 뿜는다. 죽는 일격이면 더 많이 뿜는다.
        if (_bloodEffect != null)
        {
            _bloodEffect.Spray(damageInfo, _normalMonster.IsDead);
        }

        // 몸이 흰빛으로 번쩍였다 식는다. 넉백 공격이면 아래 AI 알림에서 넉백 붉은빛이 이어서 덮어쓴다.
        if (_bodyFlash != null)
        {
            _bodyFlash.Play(_hitFlashColor, _hitFlashFill, _hitFlashDuration);
        }

        // 4. 피해를 받았다고 AI에 알린다. 죽었으면 Dead, 아니면 Hit 상태로 갈지는 AI가 정한다.
        _ai.NotifyDamaged(damageInfo);
    }

    // 피격음을 재생한다. 몬스터가 풀로 돌아가도 끝까지 들리도록 핸들을 보관하지 않는다.
    private void PlayHitSound(Vector3 hitPoint)
    {
        if (_hitSoundCue == null || SoundManager.Instance == null)
            return;

        SoundManager.Instance.Play(_hitSoundCue, hitPoint);
    }
}
