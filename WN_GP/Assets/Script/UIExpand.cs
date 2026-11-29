using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// 按一下展開、再按一下收起來的 UI。
// 掛在「收起來時」看到的那個按鈕上（例如「筆」），按鈕的 On Click 不用自己設定。
// 展開時會打開 Expanded（例如「筆展開」），並可以加一點滑出的動畫。
[RequireComponent(typeof(Button))]
public class UIExpand : MonoBehaviour
{
    [Tooltip("展開後要顯示的東西（例如「筆展開」）")]
    [SerializeField] private GameObject expanded;

    [Tooltip("展開時把自己（收起來的樣子）藏起來")]
    [SerializeField] private bool hideSelfWhenOpen = true;

    [Tooltip("展開的東西身上如果有按鈕，按它就收起來（可留空）")]
    [SerializeField] private Button closeButton;

    [Header("滑出動畫（可選）")]
    [Tooltip("展開時從哪個方向滑進來（像素）。例如筆在右邊，填 X 200 就會從右邊滑進來；全部 0 = 不要動畫")]
    [SerializeField] private Vector2 slideFrom = new Vector2(200f, 0f);
    [SerializeField] private float duration = 0.25f;

    private RectTransform _expandedRect;
    private Vector2 _openPos;
    private bool _open;
    private Coroutine _anim;

    public bool IsOpen => _open;

    private void Awake()
    {
        GetComponent<Button>().onClick.AddListener(Toggle);
        if (closeButton) closeButton.onClick.AddListener(Close);

        if (expanded)
        {
            _expandedRect = expanded.GetComponent<RectTransform>();
            if (_expandedRect) _openPos = _expandedRect.anchoredPosition;
            expanded.SetActive(false);
        }
    }

    public void Toggle()
    {
        if (_open) Close();
        else Open();
    }

    public void Open()
    {
        if (_open || expanded == null) return;
        _open = true;
        expanded.SetActive(true);
        if (hideSelfWhenOpen) SetSelfVisible(false);
        Animate(true);
    }

    public void Close()
    {
        if (!_open || expanded == null) return;
        _open = false;
        Animate(false);
    }

    // ── 內部 ─────────────────────────────────────────────────

    private void Animate(bool opening)
    {
        if (_anim != null) StopCoroutine(_anim);

        bool noAnim = _expandedRect == null || slideFrom == Vector2.zero || duration <= 0f;
        if (noAnim)
        {
            if (!opening) Finish();
            return;
        }
        _anim = StartCoroutine(Slide(opening));
    }

    private IEnumerator Slide(bool opening)
    {
        Vector2 from = opening ? _openPos + slideFrom : _expandedRect.anchoredPosition;
        Vector2 to   = opening ? _openPos : _openPos + slideFrom;

        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / duration;
            float e = 1f - (1f - t) * (1f - t);          // 先快後慢
            _expandedRect.anchoredPosition = Vector2.LerpUnclamped(from, to, Mathf.Clamp01(e));
            yield return null;
        }
        _expandedRect.anchoredPosition = to;

        if (!opening) Finish();
        _anim = null;
    }

    private void Finish()
    {
        expanded.SetActive(false);
        if (_expandedRect) _expandedRect.anchoredPosition = _openPos;
        if (hideSelfWhenOpen) SetSelfVisible(true);
    }

    // 用透明度隱藏自己（不用 SetActive，不然這支程式會跟著停掉）
    private void SetSelfVisible(bool visible)
    {
        var group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = visible ? 1f : 0f;
        group.interactable = visible;
        group.blocksRaycasts = visible;
    }
}
