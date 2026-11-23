using UnityEngine;

// 넉백당한 일반 몬스터를 눈에 띄게 한다. 몸이 붉게 번쩍였다가 식고, 밀려나는 동안 발밑에서 흙먼지와 끌린 자국이 남는다.
// NormalMonsterAI가 넉백을 (다시) 시작할 때 Play를 호출한다.
// 몸 섬광은 NormalMonsterBodyFlash에 붉은색으로 맡긴다. 피격 흰빛과 겹치면 나중에 부른 넉백 붉은빛이 이긴다.
// 흙먼지 이펙트는 몬스터마다 처음 한 번만 만들어 재사용한다. 몬스터가 돌아도 끌린 자국이 같이 돌지 않게 부모 없이 둔다.
[RequireComponent(typeof(NormalMonsterMove))]
public class NormalMonsterKnockbackEffect : MonoBehaviour
{
    [Header("몸 섬광")]
    [Tooltip("넉백할 때 몸이 빛나는 색(HDR)")]
    [SerializeField, ColorUsage(false, true)]
    private Color _flashColor = new Color(2.4f, 0.08f, 0.03f);

    [Tooltip("가장자리뿐 아니라 몸 전체가 밝아지는 정도. 0이면 가장자리만 빛난다")]
    [SerializeField, Range(0f, 1f)]
    private float _flashFill = 0.12f;

    [Tooltip("섬광이 가장 밝은 상태에서 꺼질 때까지 걸리는 시간(초)")]
    [SerializeField, Min(0.01f)]
    private float _flashDuration = 0.35f;

    [Header("흙먼지")]
    [Tooltip("흙먼지 이펙트 프리팹(NormalMonsterKnockbackDust가 붙은 것). 비워 두면 흙먼지를 내지 않는다")]
    [SerializeField]
    private NormalMonsterKnockbackDust _dustPrefab;

    [Tooltip("밀려나는 동안 이 거리(m)만큼 움직일 때마다 발밑에 흙먼지와 끌린 자국을 남긴다")]
    [SerializeField, Min(0.05f)]
    private float _dustSpacing = 0.3f;

    private NormalMonsterMove _move;

    // 몸을 빛나게 하는 컴포넌트. 없으면 흙먼지만 낸다.
    private NormalMonsterBodyFlash _bodyFlash;

    private NormalMonsterKnockbackDust _dust;
    private bool _isTrailing;
    private Vector3 _trailDirection;
    private Vector3 _lastDustPosition;

    private void Awake()
    {
        _move = GetComponent<NormalMonsterMove>();
        _bodyFlash = GetComponent<NormalMonsterBodyFlash>();

        if (_dustPrefab != null)
        {
            _dust = Instantiate(_dustPrefab);
        }
    }

    private void OnDisable()
    {
        _isTrailing = false;
    }

    private void OnDestroy()
    {
        // 부모 없이 만든 흙먼지 이펙트는 몬스터와 함께 지운다.
        if (_dust != null)
        {
            Destroy(_dust.gameObject);
        }
    }

    private void Update()
    {
        if (_isTrailing)
        {
            UpdateTrail();
        }
    }

    // direction 쪽으로 밀려나기 시작할 때 호출한다. 넉백 중에 다시 밀리면 처음부터 다시 번쩍인다.
    public void Play(Vector3 direction)
    {
        if (_bodyFlash != null)
        {
            _bodyFlash.Play(_flashColor, _flashFill, _flashDuration);
        }

        if (_dust == null)
            return;

        direction.y = 0f;
        _trailDirection = direction.sqrMagnitude > 0f ? direction.normalized : -transform.forward;
        _lastDustPosition = transform.position;
        _isTrailing = true;
        _dust.PlayBurst(_lastDustPosition, _trailDirection);
    }

    // 밀려나는 동안 일정 거리마다 흙먼지를 남기고, 밀려나기가 끝나면 멈춘다.
    private void UpdateTrail()
    {
        Vector3 position = transform.position;
        Vector3 moved = position - _lastDustPosition;
        moved.y = 0f;
        if (moved.sqrMagnitude >= _dustSpacing * _dustSpacing)
        {
            _dust.EmitTrail(position, _trailDirection);
            _lastDustPosition = position;
        }

        if (!_move.IsKnockedBack)
        {
            _isTrailing = false;
        }
    }
}
