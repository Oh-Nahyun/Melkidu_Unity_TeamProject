using UnityEngine;

// 잡몹 머리 위 체력바 (월드 공간 캔버스). 이름 · 칭호 없이 체력과 누적 데미지만 보여 준다.
// - 몬스터 프리팹 루트의 자식으로 둔다(Tools/HUD/잡몹 체력바 생성 · 연결).
//   높이(_localHeight)는 몬스터 루트 기준이라 크기 종류(NormalMonsterSizeVariant)에 따라 함께 올라가고,
//   바 크기는 몬스터 크기와 상관없이 늘 같게 맞춘다(_worldScale: 캔버스 1px = 몇 m)
// - 항상 플레이어 카메라를 바라본다 (카메라와 같은 방향으로 세워 화면에 똑바로 보인다)
// - 체력은 NormalMonster.Health를 매 프레임 읽는다(잡몹 코드에 이벤트를 더하지 않는다).
//   줄면 바가 줄고 깎인 만큼 잠깐 남았다가 빠지는 잔상(UI_ResourceBar, 지연 감소)과 누적 데미지(UI_DamageCounter)를 갱신한다.
//   늘면(풀에서 다시 나와 체력이 다시 찬 경우) 바로 가득 채우고 누적을 지운다
// - 처음에는 보이지 않다가 처음 맞아 체력이 줄면 나타난다(페이드). 그 뒤로는 죽을 때까지 보인다.
//   소환 중 · 죽은 뒤 · 연출 중에는 숨긴다. 풀에서 다시 나오면 다시 숨긴 상태로 시작한다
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

    // 이번 생애에 한 번이라도 맞았는지. 맞기 전에는 바를 숨긴다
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

    // 체력을 가득 찬 상태로 다시 맞추고 누적을 지운다. 다시 맞을 때까지 숨긴다 (풀에서 다시 나왔을 때)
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
