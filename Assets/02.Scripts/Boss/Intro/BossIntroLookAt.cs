using UnityEngine;

// 보스 등장 연출 동안 보스가 고개를 돌려 한 곳(연출 카메라 등)을 바라보게 한다.
// 연출이 보스 애니메이터 오브젝트에 잠시 붙였다가 끝나면 떼어 낸다. 애니메이터 레이어의 IK Pass 가 켜져 있어야 한다
public class BossIntroLookAt : MonoBehaviour
{
    /// <summary>
    /// 몸·머리·눈이 바라보는 데 쓰는 비율과, 고개를 돌릴 수 있는 한계 (0 = 제한 없음, 1 = 돌리지 않음)
    /// </summary>
    // 쭈그린 애니메이션은 고개를 옆으로 크게 돌리고 있어, 몸통도 함께 돌리고 한계를 넉넉히 둬야 정면으로 돌아온다
    private const float BodyWeight = 0.35f;

    private const float HeadWeight = 1f;
    private const float EyesWeight = 0f;
    private const float ClampWeight = 0.15f;

    private Animator _animator;

    // 바라볼 곳과 바라보는 정도 (0 = 애니메이션 그대로, 1 = 완전히 바라봄)
    public Vector3 Target { get; set; }

    public float Weight { get; set; }

    private void Awake()
    {
        _animator = GetComponent<Animator>();
    }

    private void OnAnimatorIK(int layerIndex)
    {
        if (_animator == null || Weight <= 0f) return;

        _animator.SetLookAtWeight(Weight, BodyWeight, HeadWeight, EyesWeight, ClampWeight);
        _animator.SetLookAtPosition(Target);
    }
}
