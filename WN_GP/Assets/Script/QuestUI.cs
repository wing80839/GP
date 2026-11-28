using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// 任務指引：畫面角落顯示「目前任務：……」。
//
// 所有任務都寫在 Inspector 的「任務表」裡（代號 + 顯示文字），由上到下就是遊戲進行的順序。
// 換任務的方法：
//   1. 對話文本裡寫 [QUEST:代號]
//   2. 在要切換任務的地方掛 QuestTrigger（例如掛在某個區域的攝影機上 = 走到那裡就換）
//   3. 任何 UnityEvent 裡選 QuestUI → SetQuest，填代號
// 找不到代號時，會直接把填的字當成任務文字顯示。
public class QuestUI : MonoBehaviour
{
    [Serializable]
    public class QuestEntry
    {
        [Tooltip("代號：給程式和文本用，例如 找鑰匙")]
        public string id;
        [Tooltip("畫面上顯示的任務文字")]
        [TextArea(1, 3)] public string text;
    }

    public static QuestUI Instance { get; private set; }

    [Header("任務表（由上到下 = 遊戲順序）")]
    [SerializeField] private List<QuestEntry> quests = new List<QuestEntry>();

    [Tooltip("遊戲一開始的任務代號（可留空）")]
    [SerializeField] private string startQuestId = "";

    [Tooltip("打勾 = 任務只會往後換，不會被換回前面的任務（避免玩家走回舊區域時任務倒退）")]
    [SerializeField] private bool onlyMoveForward = true;

    [Header("UI")]
    [Tooltip("整個任務框（裡面放標題和任務文字）。不要是掛這支程式的物件自己")]
    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text questText;
    [SerializeField] private string title = "目前任務";

    [Header("顯示")]
    [Tooltip("對話、劇情、背包開著的時候先藏起來")]
    [SerializeField] private bool hideDuringDialogue = true;
    [Tooltip("換任務時文字閃爍幾秒")]
    [SerializeField] private float flashTime = 2f;
    [SerializeField] private Color flashColor = new Color(1f, 0.85f, 0.2f);

    private string _currentId = "";
    private string _currentText = "";
    private int _currentIndex = -1;
    private float _flashUntil;
    private Color _normalColor = Color.white;

    public string CurrentQuestId => _currentId;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() => Instance = null;

    private void Awake()
    {
        Instance = this;
        if (questText) _normalColor = questText.color;
        if (titleText) titleText.text = title;
        if (panel == gameObject)
            Debug.LogError("[任務] Panel 不能是掛 QuestUI 的物件自己，請改成它底下的任務框");
        if (!string.IsNullOrEmpty(startQuestId)) Apply(startQuestId, force: true, flash: false);
    }

    private void LateUpdate()
    {
        if (panel == null) return;

        bool busy = !Player.CanMove ||
                    (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen);
        bool show = !string.IsNullOrEmpty(_currentText) && !(hideDuringDialogue && busy);

        if (panel.activeSelf != show) panel.SetActive(show);
        if (!show || questText == null) return;

        if (questText.text != _currentText) questText.text = _currentText;

        if (Time.unscaledTime < _flashUntil)
        {
            float t = Mathf.PingPong(Time.unscaledTime * 4f, 1f);
            questText.color = Color.Lerp(_normalColor, flashColor, t);
        }
        else if (questText.color != _normalColor)
        {
            questText.color = _normalColor;
        }
    }

    // ── 換任務 ───────────────────────────────────────────────

    // 給 UnityEvent 用：填代號（或直接填文字）
    public void SetQuest(string idOrText) => Apply(idOrText, force: false, flash: true);

    // 不管順序，強制換成這個任務
    public void ForceQuest(string idOrText) => Apply(idOrText, force: true, flash: true);

    public void ClearQuest()
    {
        _currentId = "";
        _currentText = "";
        Debug.Log("[任務] 清除任務");
    }

    // 對話文本 [QUEST:…] 會呼叫這個
    public static void Set(string idOrText)
    {
        if (Instance != null) Instance.SetQuest(idOrText);
        else Debug.LogWarning($"[任務] 場景裡沒有 QuestUI，任務「{idOrText}」沒有顯示");
    }

    private void Apply(string idOrText, bool force, bool flash)
    {
        if (string.IsNullOrEmpty(idOrText)) { ClearQuest(); return; }

        int index = quests.FindIndex(q => q != null && q.id == idOrText);
        string text = index >= 0 ? quests[index].text : idOrText;

        if (index < 0)
            Debug.LogWarning($"[任務] 任務表裡沒有代號「{idOrText}」，直接把它當成任務文字顯示");

        if (!force && onlyMoveForward && index >= 0 && index <= _currentIndex)
            return;   // 已經在這個任務或更後面了，不倒退

        if (idOrText == _currentId && text == _currentText) return;

        _currentId = idOrText;
        _currentText = text.Replace("<br>", "\n");
        if (index >= 0) _currentIndex = index;
        if (flash) _flashUntil = Time.unscaledTime + flashTime;
        Debug.Log($"[任務] 新任務：{_currentText}");
    }

    // ── 範例任務表（元件右上角 ⋮ → 填入範例任務） ─────────────

    [ContextMenu("填入範例任務")]
    private void FillExample()
    {
        quests = new List<QuestEntry>
        {
            new QuestEntry { id = "逃出房間", text = "找出離開房間的方法" },
            new QuestEntry { id = "拿鑰匙",   text = "想辦法拿到書櫃頂上的鑰匙" },
            new QuestEntry { id = "開門",     text = "用鑰匙打開房門" },
            new QuestEntry { id = "探索走廊", text = "探索走廊" },
            new QuestEntry { id = "帶阿狸",   text = "帶阿狸回她的病房" },
            new QuestEntry { id = "找眼鏡",   text = "打聽阿狸的眼鏡在哪裡" },
            new QuestEntry { id = "去遊樂室", text = "到遊樂室找阿狸的眼鏡" },
            new QuestEntry { id = "交眼鏡",   text = "把眼鏡交給阿狸" },
            new QuestEntry { id = "下樓",     text = "和阿狸一起下樓" },
        };
    }
}