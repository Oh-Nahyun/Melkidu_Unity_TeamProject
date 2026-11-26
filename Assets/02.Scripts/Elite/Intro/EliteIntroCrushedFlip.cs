using UnityEngine;

// 밟힌 잡몹 모델(Animator 오브젝트)을 앞뒤 축으로 180도 뒤집어 배가 바닥을 보게 한다. 런타임에 붙인다.
// 사망 모션은 뒤로 넘어져 등을 대고 누우므로 뒤집은 만큼 몸이 땅에 묻히지 않게 위로 올린다.
// 사망 모션이 모델 위치·회전을 매 프레임 덮어쓰므로 애니메이션 뒤(LateUpdate)에 다시 넣는다.
// 풀로 돌아가면(비활성화) 원래 자세로 되돌리고 스스로 지운다. 잡몹 코드는 고치지 않는다.
public class EliteIntroCrushedFlip : MonoBehaviour
{
    private static readonly Quaternion Flip = Quaternion.AngleAxis(180f, Vector3.forward);

    private Vector3 _originalLocalPosition;
    private Quaternion _originalLocalRotation;
    private float _lift;

    public static void Apply(Transform model, float lift)
    {
        if (model == null || model.GetComponent<EliteIntroCrushedFlip>() != null)
            return;

        EliteIntroCrushedFlip flip = model.gameObject.AddComponent<EliteIntroCrushedFlip>();
        flip._originalLocalPosition = model.localPosition;
        flip._originalLocalRotation = model.localRotation;
        flip._lift = lift;
        flip.ApplyPose();
    }

    private void LateUpdate()
    {
        ApplyPose();
    }

    private void OnDisable()
    {
        transform.localPosition = _originalLocalPosition;
        transform.localRotation = _originalLocalRotation;
        Destroy(this);
    }

    // 높이는 월드 기준(m)이다. 부모(잡몹 루트)를 위아래로 눌러도 줄어들지 않게 부모 크기로 나눈다.
    private void ApplyPose()
    {
        float parentScaleY = transform.parent != null ? transform.parent.lossyScale.y : 1f;
        float localLift = parentScaleY > 0f ? _lift / parentScaleY : _lift;

        transform.localRotation = Flip * _originalLocalRotation;
        transform.localPosition = _originalLocalPosition + Vector3.up * localLift;
    }
}
