using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 타이틀에서 START를 골랐을 때 저장된 진행이 있으면 띄우는 창. 연출 없이 한 번에 열린다.
// - 이어서 하시겠습니까?: 마지막 저장 지점과 플레이 시간을 보여 주고 [이어서 하기] [처음부터]를 고른다. ESC = 타이틀 메뉴로
// - 처음부터 다시 할까요?: 저장이 지워진다고 한 번 더 묻는다. [돌아가기](처음 선택) [처음부터]. ESC = 앞 창으로
// 키 · 마우스는 UI_MenuList를 따른다. 열려 있는 동안 _hideWhileOpen(타이틀의 제목 · 메뉴 묶음)을 가린다.
// 무엇을 할지는 이벤트를 받는 쪽(TitleFlow)이 정한다. 이어서 하기 · 처음부터를 고르면 창을 닫되 제목 · 메뉴는 가린 채로 둔다(곧 화면이 넘어간다).
public class UI_ContinuePrompt : MonoBehaviour
{
    [Header("이어서 하시겠습니까?")]
    [SerializeField]
    private GameObject _promptPanel;

    [SerializeField]
    private UI_MenuList _promptList;

    [SerializeField]
    private UI_MenuItem _continueItem;

    [SerializeField]
    private UI_MenuItem _newGameItem;

    [SerializeField]
    private Text _summary;

    [Header("처음부터 다시 할까요?")]
    [SerializeField]
    private GameObject _confirmPanel;

    [SerializeField]
    private UI_MenuList _confirmList;

    [SerializeField]
    private UI_MenuItem _confirmCancelItem;

    [SerializeField]
    private UI_MenuItem _confirmNewGameItem;

    [SerializeField]
    private Text _confirmBody;

    [Tooltip("열려 있는 동안 가릴 화면 (타이틀의 제목 · 메뉴 묶음). 비어 있으면 가리지 않는다")]
    [SerializeField]
    private CanvasGroup _hideWhileOpen;

    private int _changedFrame;
    private float _hiddenAlpha;
    private bool _hiddenBlocksRaycasts;
    private bool _isHiding;

    // 이어서 하기를 골랐을 때
    public event Action ContinueChosen;

    // 처음부터를 확인까지 골랐을 때 (저장은 받는 쪽이 지운다)
    public event Action NewGameChosen;

    // 아무것도 고르지 않고 닫혔을 때 (ESC)
    public event Action Closed;

    public bool IsOpen => gameObject.activeSelf;

    private void OnEnable()
    {
        if (_promptList != null)
            _promptList.Chosen += HandlePromptChosen;

        if (_confirmList != null)
            _confirmList.Chosen += HandleConfirmChosen;
    }

    private void OnDisable()
    {
        if (_promptList != null)
            _promptList.Chosen -= HandlePromptChosen;

        if (_confirmList != null)
            _confirmList.Chosen -= HandleConfirmChosen;
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || Time.frameCount == _changedFrame || !MenuInput.BackPressed(keyboard))
            return;

        MenuSound.PlayCancel();
        if (_confirmPanel != null && _confirmPanel.activeSelf)
            ShowPrompt();
        else
            Close();
    }

    // 저장된 진행이 있으면 창을 열고 true. 없으면 열지 않고 false
    public bool TryOpen()
    {
        if (!SaveSystem.TryLoad(out SaveData data))
            return false;

        if (_summary != null)
            _summary.text = SaveInfoText.ContinueSummary(data);

        if (_confirmBody != null)
            _confirmBody.text = SaveInfoText.NewGameNote(data);

        gameObject.SetActive(true);
        HideTitle();
        ShowPrompt();
        return true;
    }

    // 고르지 않고 닫는다 (고른 뒤 게임 씬을 불러오지 못했을 때도). 가렸던 제목 · 메뉴를 되돌리고 Closed를 보낸다
    public void Close()
    {
        RestoreTitle();
        gameObject.SetActive(false);
        Closed?.Invoke();
    }

    private void ShowPrompt()
    {
        _changedFrame = Time.frameCount;
        SetActive(_confirmPanel, false);
        SetActive(_promptPanel, true);
    }

    private void ShowConfirm()
    {
        _changedFrame = Time.frameCount;
        SetActive(_promptPanel, false);
        SetActive(_confirmPanel, true);
    }

    private void HandlePromptChosen(UI_MenuItem item)
    {
        if (item == _continueItem)
            Finish(ContinueChosen);
        else if (item == _newGameItem)
            ShowConfirm();
    }

    private void HandleConfirmChosen(UI_MenuItem item)
    {
        if (item == _confirmNewGameItem)
            Finish(NewGameChosen);
        else if (item == _confirmCancelItem)
            ShowPrompt();
    }

    // 골랐으면 창만 닫는다. 곧 화면이 넘어가므로 제목 · 메뉴는 가린 채로 둔다
    private void Finish(Action chosen)
    {
        gameObject.SetActive(false);
        chosen?.Invoke();
    }

    private void HideTitle()
    {
        if (_hideWhileOpen == null || _isHiding)
            return;

        _isHiding = true;
        _hiddenAlpha = _hideWhileOpen.alpha;
        _hiddenBlocksRaycasts = _hideWhileOpen.blocksRaycasts;
        _hideWhileOpen.alpha = 0f;
        _hideWhileOpen.blocksRaycasts = false;
    }

    private void RestoreTitle()
    {
        if (_hideWhileOpen == null || !_isHiding)
            return;

        _isHiding = false;
        _hideWhileOpen.alpha = _hiddenAlpha;
        _hideWhileOpen.blocksRaycasts = _hiddenBlocksRaycasts;
    }

    private static void SetActive(GameObject target, bool isActive)
    {
        if (target != null)
            target.SetActive(isActive);
    }
}
