using UnityEngine;

// 날아가는 돌처럼 효과 일부를 무작위 축으로 굴린다. 켤 때마다 축과 시작 방향이 바뀐다.
public class EliteVfxSpin : MonoBehaviour
{
    [Tooltip("초당 회전 각도 (최소~최대, 도)")]
    [SerializeField] private Vector2 _degreesPerSecond = new Vector2(240f, 420f);

    private Vector3 _axis;
    private float _speed;

    private void OnEnable()
    {
        _axis = Random.onUnitSphere;
        _speed = Random.Range(_degreesPerSecond.x, _degreesPerSecond.y);
        transform.localRotation = Random.rotation;
    }

    private void Update()
    {
        transform.Rotate(_axis, _speed * Time.deltaTime, Space.World);
    }
}
