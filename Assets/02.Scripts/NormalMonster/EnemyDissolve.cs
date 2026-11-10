using System;
using System.Collections;
using TheVayuputra;
using UnityEngine;

// 디졸브가 끝나면 몬스터를 비활성화한다. 비활성화되면 원래 머티리얼로 되돌려 풀에서 다시 쓸 수 있게 한다.
public class EnemyDissolve : MonoBehaviour
{
    // DissolveController가 0(사라짐) ~ 1(보임)으로 움직이는 셰이더 값.
    private static readonly int CutoffId = Shader.PropertyToID("_Cutoff");

    [SerializeField] private DissolveController _dissolveController;

    [Tooltip("사망 시 바꿔 낄 디졸브 머티리얼. 평소에는 원래 머티리얼(노멀맵 포함)을 그대로 쓴다")]
    [SerializeField]
    private Material _dissolveMaterial;

    [Tooltip("디졸브가 끝나면 비활성화할 오브젝트. 몬스터 루트를 넣는다. 비워 두면 이 오브젝트만 비활성화한다")]
    [SerializeField]
    private GameObject _deactivateTarget;

    private Material _originalMaterial;
    private bool _isPlaying;

    // 디졸브가 끝나 비활성화되기 직전에 한 번 호출된다. 오브젝트 풀 반환에 쓴다.
    public event Action Dissolved;

    private void Awake()
    {
        _originalMaterial = _dissolveController.targetRenderer.sharedMaterial;
    }

    private void OnDisable()
    {
        // 비활성화되면 코루틴은 자동으로 멈춘다. 풀에서 다시 꺼냈을 때 원래 모습으로 보이도록 되돌린다.
        if (!_isPlaying)
        {
            return;
        }

        _isPlaying = false;
        _dissolveController.SetMaterial(_originalMaterial);
    }

    // 애니메이션 이벤트에서 호출한다.
    public void PlayDeathDissolve()
    {
        if (_isPlaying)
        {
            return;
        }

        _isPlaying = true;

        // 1. 디졸브 머티리얼로 바꾼 뒤 타들어 가게 한다.
        _dissolveController.SetMaterial(_dissolveMaterial);
        _dissolveController.PlayDissolve();

        // 2. 끝나면 비활성화한다.
        StartCoroutine(DeactivateAfterDissolve());
    }

    private IEnumerator DeactivateAfterDissolve()
    {
        // DissolveController가 _Cutoff를 0(완전히 사라짐)까지 내릴 때까지 기다린다.
        Material material = _dissolveController.targetRenderer.sharedMaterial;
        if (material != null && material.HasProperty(CutoffId))
        {
            while (material.GetFloat(CutoffId) > 0f)
            {
                yield return null;
            }
        }

        Dissolved?.Invoke();

        GameObject target = _deactivateTarget != null ? _deactivateTarget : gameObject;
        target.SetActive(false);
    }
}
