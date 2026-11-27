using UnityEngine;

// 씬을 시작할 때 플레이어의 첫 등장 (무릎 꿇었다가 일어나기). 씬 시작 화면 전환(UI_ScreenCoolIn)이 부른다.
// - Begin: 조작을 막고(PlayerInputReader.DisableInputReading) 일어나기 모션(PlayerController.PlayReviveAnimation)을 건 뒤,
//          모션에 들어가 무릎 꿇은 첫 자세가 되면 애니메이터를 멈춰 화면이 걷히는 동안 그 자세로 둔다
// - Finish: 화면이 다 걷히면 애니메이터를 다시 움직여 일어나게 하고 조작 잠금을 푼다.
//           일어나는 동안은 플레이어의 일어나기 상태(Revive)가 이동 · 행동을 막고, 끝나면 이동 상태로 돌아간다
// 플레이어 코드는 고치지 않고 플레이어 담당이 연 함수(입력 잠금 · 일어나기)와 애니메이터 재생 속도만 쓴다.
public class PlayerEntrance
{
    private static readonly int ReviveTagHash = Animator.StringToHash("Revive");

    private PlayerInputReader _inputReader;
    private Animator _animator;
    private float _savedSpeed = 1f;
    private bool _isHolding;
    private bool _isStarted;

    public void Begin()
    {
        if (_isStarted)
            return;

        PlayerController player = Object.FindAnyObjectByType<PlayerController>();
        if (player == null)
            return;

        _isStarted = true;
        _inputReader = player.GetComponent<PlayerInputReader>();
        if (_inputReader != null)
            _inputReader.DisableInputReading();

        _animator = player.GetComponentInChildren<Animator>();
        player.PlayReviveAnimation();
    }

    // 매 프레임 부른다. 일어나기 모션에 들어가는 순간(무릎 꿇은 첫 자세) 애니메이터를 멈춘다
    public void Tick()
    {
        if (!_isStarted || _isHolding || _animator == null)
            return;

        if (_animator.IsInTransition(0) || _animator.GetCurrentAnimatorStateInfo(0).tagHash != ReviveTagHash)
            return;

        _savedSpeed = _animator.speed;
        _animator.speed = 0f;
        _isHolding = true;
    }

    public void Finish()
    {
        if (!_isStarted)
            return;

        _isStarted = false;
        if (_isHolding && _animator != null)
            _animator.speed = _savedSpeed;

        _isHolding = false;
        if (_inputReader != null)
            _inputReader.EnableInputReading();

        _inputReader = null;
        _animator = null;
    }
}
