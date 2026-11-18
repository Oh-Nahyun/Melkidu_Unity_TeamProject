using System.Collections.Generic;
using UnityEngine;

// 엘리트 공격이 플레이어에게 닿는 순간(접촉)의 피해를 한 프레임 보류한다.
// 기획: "적의 공격이 플레이어에게 맞는 순간"이 플레이어가 패링 버튼을 누른 뒤 0.2초 안이면 패링, 그 뒤면 가드다.
// 플레이어는 누른 뒤 0.2초 동안 매 프레임(Update) 패링할 대상을 찾으므로, 접촉한 프레임 다음 Update 까지 패링 가능 상태로 둔다.
// 그 사이 패링되면 피해를 버리고(Clear), 아니면 다음 프레임 LateUpdate 에서 피해를 넣는다(Flush). 피해는 1프레임 늦게 들어간다.
public class EliteHitQueue
{
    private readonly struct PendingHit
    {
        public readonly IDamageable Target;
        public readonly DamageInfo Info;
        public readonly EliteAttackData Attack;
        public readonly int Frame;

        public PendingHit(IDamageable target, DamageInfo info, EliteAttackData attack, int frame)
        {
            Target = target;
            Info = info;
            Attack = attack;
            Frame = frame;
        }
    }

    private readonly List<PendingHit> _hits = new List<PendingHit>();

    public bool HasPending => _hits.Count > 0;

    // 패링하면 막히는 공격. 보류 중인 피해가 없으면 null.
    public EliteAttackData PendingAttack => HasPending ? _hits[0].Attack : null;

    public bool IsParryable => HasPending && _hits[0].Attack.Parryable;

    public void Enqueue(IDamageable target, in DamageInfo info, EliteAttackData attack)
    {
        _hits.Add(new PendingHit(target, info, attack, Time.frameCount));
    }

    // 지난 프레임까지 보류한 피해를 넣는다. 이번 프레임에 보류한 피해는 다음 프레임까지 남긴다.
    public void Flush()
    {
        int frame = Time.frameCount;

        for (int i = 0; i < _hits.Count; i++)
        {
            PendingHit hit = _hits[i];
            if (hit.Frame >= frame)
            {
                continue;
            }

            _hits.RemoveAt(i);
            i--;

            // 그 사이 파괴된 대상(UnityEngine.Object)은 건너뛴다.
            if (hit.Target is Object targetObject && targetObject == null)
            {
                continue;
            }

            hit.Target.TakeDamage(hit.Info);
        }
    }

    public void Clear()
    {
        _hits.Clear();
    }
}
