using UnityEngine;

// 화면이 걷히는 동안 플레이어를 무릎 꿇린 채 두었다가, 화면이 거의 다 걷히면 일어나게 한다.
public class PlayerEntrance
{
    private static readonly int ReviveTagHash = Animator.StringToHash("Revive");

    private PlayerInputReader _inputReader;
    private Animator _animator;
    private float _savedSpeed = 1f;
    private bool _isHolding;
    private bool _isStarted;

    public void Begin(bool playAnimation)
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
        if (playAnimation)
            player.PlayReviveAnimation();
    }

    // 매 프레임 부른다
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
