using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 튜토리얼 조작 키 표시 줄. 키 이름마다 키캡 모양 칸을 만들어 가로로 늘어놓는다.
// "+", "/" 같은 기호는 키캡 없이 글자만 둔다. 키가 없으면 줄을 숨긴다.
// 칸 크기는 부모의 HorizontalLayoutGroup이 글자 길이에 맞춰 정한다.
public class UI_TutorialKeyRow : MonoBehaviour
{
    [Tooltip("키캡 칸 원본 (꺼 둔다). 자식에 Text가 있어야 한다")]
    [SerializeField] private GameObject _keyTemplate;

    [Tooltip("기호 칸 원본 (꺼 둔다). Text가 있어야 한다")]
    [SerializeField] private GameObject _separatorTemplate;

    private readonly List<GameObject> _items = new List<GameObject>();

    public void SetKeys(IReadOnlyList<string> keys)
    {
        foreach (GameObject item in _items)
        {
            if (item != null)
                Destroy(item);
        }

        _items.Clear();

        bool hasKeys = keys != null && keys.Count > 0;
        gameObject.SetActive(hasKeys);
        if (!hasKeys)
            return;

        foreach (string key in keys)
        {
            if (string.IsNullOrWhiteSpace(key))
                continue;

            string trimmed = key.Trim();
            GameObject template = IsSeparator(trimmed) ? _separatorTemplate : _keyTemplate;
            if (template == null)
                continue;

            GameObject item = Instantiate(template, transform);
            item.name = trimmed;
            Text label = item.GetComponentInChildren<Text>(true);
            if (label != null)
                label.text = trimmed;

            item.SetActive(true);
            _items.Add(item);
        }
    }

    private static bool IsSeparator(string token)
    {
        return token == "+" || token == "/" || token == "→" || token == "또는";
    }
}
