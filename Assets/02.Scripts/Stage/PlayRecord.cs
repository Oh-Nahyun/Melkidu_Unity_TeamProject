using UnityEngine;

// 엔딩 화면에 보여 줄 플레이 기록을 모은다: 클리어 시간, 패링 성공 횟수, 패링으로 그로기를 만든 횟수, 사망 횟수.
// 플레이어의 PlayerParry.ParriedEvent와 PlayerHealth.DiedEvent를 구독만 해서 센다(플레이어 코드는 수정하지 않는다).
// 시간은 씬이 시작된 때부터 Finish()를 부른 때까지의 실제 시간이라 히트스톱·슬로 모션에 영향받지 않는다.
// 이어하기: 저장할 때 Snapshot()으로 지금까지의 기록을 받고, 이어서 할 때 Restore()로 되돌려 이어서 센다.
// 씬에 하나만 둔다.
public class PlayRecord : MonoBehaviour
{
    // 패링 결과를 알려 주는 플레이어. 비어 있으면 씬에서 찾는다
    [SerializeField] private PlayerParry _playerParry;

    // 죽음을 알려 주는 플레이어. 비어 있으면 씬에서 찾는다
    [SerializeField] private PlayerHealth _playerHealth;

    private float _startTime;
    private float _clearSeconds;
    private int _parryCount;
    private int _groggyCount;
    private int _deathCount;
    private bool _isFinished;

    private void Awake()
    {
        if (_playerParry == null)
            _playerParry = FindAnyObjectByType<PlayerParry>();

        if (_playerHealth == null)
            _playerHealth = FindAnyObjectByType<PlayerHealth>();

        _startTime = Time.unscaledTime;
    }

    private void OnEnable()
    {
        if (_playerParry != null)
            _playerParry.ParriedEvent += HandleParried;

        if (_playerHealth != null)
            _playerHealth.DiedEvent += HandleDied;
    }

    private void OnDisable()
    {
        if (_playerParry != null)
            _playerParry.ParriedEvent -= HandleParried;

        if (_playerHealth != null)
            _playerHealth.DiedEvent -= HandleDied;
    }

    // 기록을 멈추고 지금까지의 기록을 돌려준다. 여러 번 불러도 처음 멈춘 때의 기록을 돌려준다
    public PlayResult Finish()
    {
        if (!_isFinished)
        {
            _isFinished = true;
            _clearSeconds = Time.unscaledTime - _startTime;
        }

        return new PlayResult(_clearSeconds, _parryCount, _groggyCount, _deathCount);
    }

    // 멈추지 않고 지금까지의 기록을 돌려준다 (저장용)
    public PlayResult Snapshot()
    {
        float seconds = _isFinished ? _clearSeconds : Time.unscaledTime - _startTime;
        return new PlayResult(seconds, _parryCount, _groggyCount, _deathCount);
    }

    // 저장된 기록에서 이어서 센다 (이어하기)
    public void Restore(in PlayResult result)
    {
        _startTime = Time.unscaledTime - result.ClearSeconds;
        _parryCount = result.ParryCount;
        _groggyCount = result.GroggyCount;
        _deathCount = result.DeathCount;
    }

    private void HandleParried(ParryResult result, Vector3 hitPoint)
    {
        if (_isFinished)
            return;

        _parryCount++;
        if (result == ParryResult.Groggy)
            _groggyCount++;
    }

    private void HandleDied()
    {
        if (!_isFinished)
            _deathCount++;
    }
}
