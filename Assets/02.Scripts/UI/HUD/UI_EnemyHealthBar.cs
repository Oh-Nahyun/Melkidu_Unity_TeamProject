using UnityEngine;

// 잡몹 머리 위 체력바 (월드 공간 캔버스)
[DisallowMultipleComponent]
public class UI_EnemyHealthBar : MonoBehaviour
{
    [SerializeField]
    private UI_ResourceBar _bar;

    [SerializeField]
    private UI_DamageCounter _damageCounter;

    [SerializeField]
    private CanvasGroup _group;

    [Tooltip("몬스터 루트 기준 높이 (몬스터 루트의 로컬 단위). 몬스터 크기에 비례해 올라간다")]
    [SerializeField]
    private float _localHeight = 3.3f;

    [Tooltip("캔버스 1px의 월드 크기 (m). 몬스터 크기와 상관없이 바 크기를 이 값으로 유지한다")]
    [SerializeField, Min(0.0001f)]
    private float _worldScale = 0.008f;

    [Tooltip("나타나고 사라지는 시간 (초, 실제 시간)")]
    [SerializeField, Min(0.01f)]
    private float _fadeDuration = 0.2f;

    private NormalMonster _monster;
    private NormalMonsterAI _ai;
    private Camera _camera;
    private float _lastHealth;
    private float _alpha;

    // 이번 생애에 한 번이라도 맞았는지
    private bool _hasBeenHit;

    private void Awake()
    {
        _monster = GetComponentInParent<NormalMonster>();
        _ai = GetComponentInParent<NormalMonsterAI>();
    }

    private void OnEnable()
    {
        _alpha = 0f;
        ApplyAlpha();
        ResetBar();
    }

    private void LateUpdate()
    {
        if (_monster == null)
            return;

        UpdateHealth();
        UpdateVisibility();
        FaceCamera();
    }

    private void UpdateHealth()
    {
        float health = _monster.Health;
        if (health > _lastHealth)
        {
            ResetBar();
            return;
        }

        if (health >= _lastHealth)
            return;

        if (_bar != null)
            _bar.SetValue(GetRatio(health));

        if (_damageCounter != null)
            _damageCounter.Add(_lastHealth - health, false);

        _lastHealth = health;
        _hasBeenHit = true;
    }

    private void UpdateVisibility()
    {
        bool isVisible = _hasBeenHit && !_monster.IsDead && (_ai == null || !_ai.IsSpawning) && !CinematicManager.IsAnyPlaying;
        _alpha = Mathf.MoveTowards(_alpha, isVisible ? 1f : 0f, UnpausedTime.DeltaTime / _fadeDuration);
        ApplyAlpha();
    }

    // 머리 위에 두고, 몬스터 크기와 상관없이 같은 크기로 카메라를 바라보게 한다
    private void FaceCamera()
    {
        transform.localPosition = Vector3.up * _localHeight;

        Transform parent = transform.parent;
        float parentScale = parent != null ? parent.lossyScale.x : 1f;
        if (parentScale > 0f)
            transform.localScale = Vector3.one * (_worldScale / parentScale);

        if (_camera == null)
            _camera = Camera.main;

        if (_camera != null)
            transform.rotation = _camera.transform.rotation;
    }

    // 체력을 가득 찬 상태로 다시 맞추고 누적을 지운다
    private void ResetBar()
    {
        _hasBeenHit = false;
        _lastHealth = _monster != null ? _monster.Health : 0f;
        if (_bar != null)
            _bar.SetImmediate(_monster != null ? GetRatio(_lastHealth) : 1f);

        if (_damageCounter != null)
            _damageCounter.Clear();
    }

    private void ApplyAlpha()
    {
        if (_group != null)
            _group.alpha = _alpha;
    }

    private float GetRatio(float health)
    {
        float max = _monster.MaxHealth;
        return max > 0f ? health / max : 0f;
    }
}
