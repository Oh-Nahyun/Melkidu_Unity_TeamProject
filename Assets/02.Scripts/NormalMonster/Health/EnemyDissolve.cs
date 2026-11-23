using System;
using System.Collections;
using UnityEngine;

// 사망 애니메이션 이벤트에 맞춰 디졸브 셰이더의 _Cutoff를 내리고, 다 사라지면 몬스터를 비활성화한다.
// 렌더러가 이미 디졸브 머티리얼을 쓰므로 머티리얼을 바꾸거나 복제하지 않고 MaterialPropertyBlock으로 값만 덮어쓴다.
public class EnemyDissolve : MonoBehaviour
{
    // 디졸브 셰이더의 표시 정도. 1이면 다 보이고 0이면 완전히 사라진다.
    private static readonly int CutoffId = Shader.PropertyToID("_Cutoff");
    private const float VisibleCutoff = 1f;
    private const float DissolvedCutoff = 0f;

    [Tooltip("디졸브 머티리얼을 쓰는 몬스터 메시 렌더러")]
    [SerializeField]
    private Renderer _targetRenderer;

    [Tooltip("다 보이는 상태에서 완전히 사라질 때까지 걸리는 시간(초)")]
    [SerializeField]
    private float _duration = 2f;

    [Tooltip("디졸브가 끝나면 비활성화할 오브젝트. 몬스터 루트를 넣는다. 비워 두면 이 오브젝트만 비활성화한다")]
    [SerializeField]
    private GameObject _deactivateTarget;

    [Tooltip("디졸브를 시작할 때 재생하는 소리. 비워 두면 재생하지 않는다")]
    [SerializeField]
    private SoundCue _dissolveSoundCue;

    [Tooltip("디졸브를 시작한 뒤 소리를 재생하기까지 기다리는 시간(초). 디졸브 시간보다 길면 디졸브가 끝날 때 재생한다")]
    [SerializeField, Min(0f)]
    private float _dissolveSoundDelay = 0.1f;

    private MaterialPropertyBlock _propertyBlock;
    private Coroutine _dissolveRoutine;

    // 디졸브가 끝나 비활성화된 직후에 한 번 호출된다. MonsterPool이 구독해 풀 반환에 쓴다.
    public event Action Dissolved;

    private void Awake()
    {
        _propertyBlock = new MaterialPropertyBlock();

        if (_targetRenderer == null)
        {
            Debug.LogError($"{nameof(EnemyDissolve)}: {nameof(_targetRenderer)}가 비어 있습니다.", this);
        }
    }

    private void OnDisable()
    {
        // 디졸브 도중 비활성화되면 코루틴을 정리한다.
        if (_dissolveRoutine != null)
        {
            StopCoroutine(_dissolveRoutine);
            _dissolveRoutine = null;
        }

        // 풀에서 다시 꺼냈을 때 원래 모습으로 보이도록 덮어쓴 값을 지워 머티리얼 값(_Cutoff = 1)으로 되돌린다.
        if (_targetRenderer != null)
        {
            _targetRenderer.SetPropertyBlock(null);
        }
    }

    // 사망 애니메이션 이벤트에서 호출한다.
    public void PlayDeathDissolve()
    {
        if (_dissolveRoutine != null)
        {
            return;
        }

        _dissolveRoutine = StartCoroutine(DissolveAndDeactivate());
    }

    // 디졸브가 끝나 몬스터가 꺼져도 끝까지 들리도록 핸들을 보관하지 않는다.
    private void PlayDissolveSound()
    {
        if (_dissolveSoundCue == null || SoundManager.Instance == null)
            return;

        SoundManager.Instance.Play(_dissolveSoundCue, transform.position);
    }

    private IEnumerator DissolveAndDeactivate()
    {
        // 1. _duration 동안 _Cutoff를 1 → 0으로 내린다. _dissolveSoundDelay가 지나면 디졸브음을 한 번 낸다.
        float elapsed = 0f;
        bool isSoundPlayed = false;
        while (elapsed < _duration)
        {
            if (!isSoundPlayed && elapsed >= _dissolveSoundDelay)
            {
                PlayDissolveSound();
                isSoundPlayed = true;
            }

            SetCutoff(Mathf.Lerp(VisibleCutoff, DissolvedCutoff, elapsed / _duration));
            yield return null;
            elapsed += Time.deltaTime;
        }

        SetCutoff(DissolvedCutoff);

        // 지연이 디졸브 시간보다 길면 끝날 때 낸다.
        if (!isSoundPlayed)
        {
            PlayDissolveSound();
        }

        // 2. 비활성화 전에 핸들을 비워 OnDisable에서 실행 중인 자기 자신을 멈추지 않게 한다.
        _dissolveRoutine = null;

        // 3. 먼저 비활성화한 뒤 알린다. 알림을 받은 풀이 같은 프레임에 이 몬스터를 다시 꺼내도
        //    뒤늦은 SetActive(false)가 방금 스폰된 몬스터를 꺼 버리지 않는다.
        //    비활성화해도 지금 실행 중인 코루틴 코드는 다음 yield까지 계속 실행된다.
        GameObject target = _deactivateTarget != null ? _deactivateTarget : gameObject;
        target.SetActive(false);

        Dissolved?.Invoke();
    }

    private void SetCutoff(float cutoff)
    {
        if (_targetRenderer == null)
        {
            return;
        }

        _targetRenderer.GetPropertyBlock(_propertyBlock);
        _propertyBlock.SetFloat(CutoffId, cutoff);
        _targetRenderer.SetPropertyBlock(_propertyBlock);
    }
}
