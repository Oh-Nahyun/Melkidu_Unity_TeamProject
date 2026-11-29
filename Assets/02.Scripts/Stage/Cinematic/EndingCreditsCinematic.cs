using System;
using UnityEngine;

// 엔딩 크레딧 연출. 엔딩 화면에서 아무 키를 눌러 화면이 다 타면, EndingFlow 가 이것을 연출 매니저(CinematicManager)에 맡긴다.
// 차례가 오면 크레딧 프리팹(HUD_EndingCredits)을 만들어 엔딩 화면 위에 띄운다. 크레딧 배경이 타 버린 화면과 같은 그을린 화면이라 끊기지 않고 이어진다.
// 크레딧은 켜지자마자 스스로 재생하고, 끝나면 로딩 씬을 거쳐 타이틀 씬을 불러온다(UI_EndingCredits).
// 씬이 바뀌며 연출 매니저도 함께 사라지므로 끝났다고 따로 알리지 않는다. 플레이어 조작을 막고 HUD 를 숨긴다.
// ESC 두 번으로 건너뛰면 남은 크레딧 없이 바로 타이틀로 돌아간다
public sealed class EndingCreditsCinematic : ICinematic
{
    private readonly GameObject _creditsPrefab;
    private readonly int _sortingOrder;
    private UI_EndingCredits _credits;

    public EndingCreditsCinematic(GameObject creditsPrefab, int sortingOrder)
    {
        _creditsPrefab = creditsPrefab;
        _sortingOrder = sortingOrder;
    }

    public string Name => nameof(EndingCreditsCinematic);

    public bool LocksPlayerInput => true;

    public bool HidesHud => true;

    public bool CanSkip => _credits != null;

    public void Play(Action onFinished)
    {
        if (_creditsPrefab == null)
        {
            onFinished?.Invoke();
            return;
        }

        GameObject credits = UnityEngine.Object.Instantiate(_creditsPrefab);
        _credits = credits.GetComponentInChildren<UI_EndingCredits>();

        // 크레딧 프리팹은 따로 쓰던 씬 기준이라 정렬 순서가 낮다. 엔딩 화면보다 위에 그리게 올린다
        if (credits.TryGetComponent(out Canvas canvas))
            canvas.sortingOrder = _sortingOrder;
    }

    public void Skip()
    {
        if (_credits != null)
            _credits.Skip();
    }
}
