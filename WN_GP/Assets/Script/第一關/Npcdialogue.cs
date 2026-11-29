using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using UnityEngine.EventSystems;

// NPC 對話（讀 .txt）。支援在文本裡寫選項和分支，選完選項會接著播對應的整段對話。
//
// 文本格式：
//   [NPC:名字]        之後的行是這個 NPC 說的（名字留空 = 旁白）
//   [PLAYER:名字]     之後的行是玩家說的
//   [CHOICE]          開始列選項，下一行起每行一個：  按鈕文字 -> 標籤
//   [LABEL:標籤]      分支的起點
//   [GOTO:標籤]       跳到某個標籤（例如兩個分支結束後接回同一段）
//   [END]             對話結束
//   [EVENT:名字]      觸發 Inspector「事件」清單裡同名的事件（例如切鏡頭），然後繼續往下播
//   [SET:記號]        記下一個記號（例如「見過病友B」），整個遊戲都記得
//   [IF:記號 -> 標籤] 如果已經有這個記號，就跳到標籤；沒有就繼續往下
//   [IFITEM:道具名 -> 標籤] 如果背包裡有這個道具（看 Item Name），就跳到標籤
//   [TAKE:道具名]     從背包拿走這個道具（例如交給 NPC）
//   [GIVE:道具名]     把道具放進背包（道具要先拖進 Inspector 的 Give Items 清單）
//   [QUEST:任務文字]  更新畫面上的任務指引（[QUEST:] 不加文字 = 清除）
//   一句話裡要換行用 <br>
public class NPCDialogue : MonoBehaviour, Interactable
{
    [Serializable]
    public class PortraitData
    {
        public string speakerName;  // 對應文本裡的名字
        public Sprite portrait;     // 該角色的立繪
        public bool isPlayer;       // 是否為玩家
    }

    [Serializable]
    public class NamedEvent
    {
        public string eventName;    // 對應文本裡 [EVENT:名字]
        public UnityEvent onEvent;  // 要做的事
    }

    [Serializable]
    public class OptionData
    {
        public string buttonLabel;
        public string resultText;
    }

    // ── Inspector 設定 ────────────────────────────────────────

    [Header("一進遊戲就自動播放（一般 NPC 不要勾）")]
    [SerializeField] private bool playOnStart = false;

    [Header("對話文本（.txt）")]
    [SerializeField] private TextAsset dialogueFile;

    [Header("立繪對應表（名字 → 圖片）")]
    [SerializeField] private PortraitData[] portraits;

    [Header("可以給玩家的道具（文本裡寫 [GIVE:道具名] 時用）")]
    [SerializeField] private ItemData[] giveItems;

    [Header("事件（文本裡寫 [EVENT:名字] 時觸發）")]
    [SerializeField] private NamedEvent[] events;

    [Header("對話結束後跳出選項（文本裡沒寫 [CHOICE] 時才用）")]
    [SerializeField] private bool showOptionsAfter = false;

    [Header("選項（文本裡沒寫 [CHOICE] 時才用）")]
    [SerializeField] private OptionData[] options;

    [Header("對話框 UI")]
    [SerializeField] private GameObject dialoguePanel;
    [SerializeField] private TextMeshProUGUI speakerNameText;
    [SerializeField] private TextMeshProUGUI dialogueText;
    [SerializeField] private Image leftPortrait;   // 玩家立繪（左）
    [SerializeField] private Image rightPortrait;  // NPC 立繪（右）

    [Header("選項 UI")]
    [SerializeField] private GameObject optionsPanel;
    [SerializeField] private Button[] optionButtons;
    [SerializeField] private TextMeshProUGUI[] optionLabels;

    [Header("結果 UI（舊的單句結果用）")]
    [SerializeField] private GameObject resultPanel;
    [SerializeField] private TextMeshProUGUI resultText;

    // ── 內部資料 ─────────────────────────────────────────────

    private enum EntryType { Line, Choice, Label, Goto, End, Event, Set, If, IfItem, Take, Quest, Give }

    private class Entry
    {
        public EntryType type;
        public string speakerName;
        public string text;            // Line 的內容；Label / Goto 的標籤名
        public bool isPlayer;
        public Sprite portrait;
        public List<string> choiceTexts = new List<string>();
        public List<string> choiceTargets = new List<string>();
    }

    private readonly List<Entry> _entries = new List<Entry>();
    private readonly Dictionary<string, int> _labels = new Dictionary<string, int>();
    private bool _hasChoices;

    private Canvas _canvas;
    private int _index;

    // 多個 NPC 共用同一個對話框時，只讓正在對話的那個回應點擊
    private static NPCDialogue _active;
    private bool _skipping;

    // ── 跳過劇情 ─────────────────────────────────────────────
    // 跳到下一個選項（或對話結束）。中間的 [EVENT]、[SET]、[QUEST]、[TAKE] 等都照常執行，
    // 只是台詞不顯示，所以跳過也不會漏掉劇情進度。

    // 現在有沒有可以跳過的對話（選項出現時不能跳）
    public static bool CanSkip =>
        _active != null && !(_active.optionsPanel != null && _active.optionsPanel.activeSelf);

    public static void SkipActive()
    {
        if (CanSkip) _active.Skip();
    }

    public void Skip()
    {
        if (_active != this) return;
        if (optionsPanel && optionsPanel.activeSelf) return;
        _skipping = true;
        _index++;
        Advance();
        _skipping = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() => _active = null;

    // ── 生命週期 ─────────────────────────────────────────────

    private void Awake()
    {
        _canvas = GetComponentInChildren<Canvas>(true);
        if (_canvas) _canvas.gameObject.SetActive(false);
        if (dialoguePanel) dialoguePanel.SetActive(false);
        if (optionsPanel) optionsPanel.SetActive(false);
        if (resultPanel) resultPanel.SetActive(false);
    }

    private void Start()
    {
        ParseDialogueFile();
        AddClickEvent(dialoguePanel, OnDialogueClicked);
        AddClickEvent(resultPanel, OnResultClicked);

        if (playOnStart) TriggerAction();
    }

    // ── 解析文本 ─────────────────────────────────────────────

    private void ParseDialogueFile()
    {
        _entries.Clear();
        _labels.Clear();
        _hasChoices = false;
        if (dialogueFile == null) return;

        string speaker = "";
        bool isPlayer = false;
        Sprite portrait = null;
        Entry choice = null;   // 正在讀的 [CHOICE] 區塊

        foreach (string raw in dialogueFile.text.Split('\n'))
        {
            string line = raw.Trim();
            if (string.IsNullOrEmpty(line)) continue;

            bool isTag = line.StartsWith("[") && line.EndsWith("]");

            // 正在讀選項：每行「按鈕文字 -> 標籤」，遇到下一個 [標記] 就結束
            if (choice != null)
            {
                if (!isTag)
                {
                    int arrow = line.LastIndexOf("->", StringComparison.Ordinal);
                    if (arrow < 0)
                    {
                        Debug.LogWarning($"[對話] {dialogueFile.name}：選項「{line}」沒有寫「-> 標籤」");
                        continue;
                    }
                    choice.choiceTexts.Add(line.Substring(0, arrow).Trim());
                    choice.choiceTargets.Add(line.Substring(arrow + 2).Trim());
                    continue;
                }
                choice = null;
            }

            if (isTag)
            {
                string inner = line.Substring(1, line.Length - 2).Trim();
                int colon = inner.IndexOf(':');
                string key = (colon >= 0 ? inner.Substring(0, colon) : inner).Trim().ToUpper();
                string value = colon >= 0 ? inner.Substring(colon + 1).Trim() : "";

                switch (key)
                {
                    case "NPC":
                    case "PLAYER":
                        speaker = value;
                        isPlayer = key == "PLAYER";
                        portrait = FindPortrait(value);
                        continue;
                    case "CHOICE":
                        choice = new Entry { type = EntryType.Choice };
                        _entries.Add(choice);
                        _hasChoices = true;
                        continue;
                    case "LABEL":
                        _labels[value] = _entries.Count;
                        _entries.Add(new Entry { type = EntryType.Label, text = value });
                        continue;
                    case "GOTO":
                        _entries.Add(new Entry { type = EntryType.Goto, text = value });
                        continue;
                    case "END":
                        _entries.Add(new Entry { type = EntryType.End });
                        continue;
                    case "EVENT":
                        _entries.Add(new Entry { type = EntryType.Event, text = value });
                        continue;
                    case "SET":
                        _entries.Add(new Entry { type = EntryType.Set, text = value });
                        continue;
                    case "TAKE":
                        _entries.Add(new Entry { type = EntryType.Take, text = value });
                        continue;
                    case "GIVE":
                        _entries.Add(new Entry { type = EntryType.Give, text = value });
                        continue;
                    case "QUEST":
                        _entries.Add(new Entry { type = EntryType.Quest, text = value });
                        continue;
                    case "IF":
                    case "IFITEM":
                    {
                        int arrow = value.LastIndexOf("->", StringComparison.Ordinal);
                        if (arrow < 0)
                        {
                            Debug.LogWarning($"[對話] {dialogueFile.name}：[IF:{value}] 要寫成 [IF:記號 -> 標籤]");
                            continue;
                        }
                        var ifEntry = new Entry
                        {
                            type = key == "IFITEM" ? EntryType.IfItem : EntryType.If,
                            text = value.Substring(0, arrow).Trim()
                        };
                        ifEntry.choiceTargets.Add(value.Substring(arrow + 2).Trim());
                        _entries.Add(ifEntry);
                        continue;
                    }
                }
                // 不認得的 [ ] 就當成一般台詞
            }

            _entries.Add(new Entry
            {
                type = EntryType.Line,
                speakerName = speaker,
                text = line,
                isPlayer = isPlayer,
                portrait = portrait
            });
        }

        // 檢查選項指到的標籤都存在
        foreach (var e in _entries)
            if (e.type == EntryType.Choice || e.type == EntryType.If || e.type == EntryType.IfItem)
                foreach (var t in e.choiceTargets)
                    if (!_labels.ContainsKey(t))
                        Debug.LogWarning($"[對話] {dialogueFile.name}：找不到標籤 [LABEL:{t}]");
    }

    private Sprite FindPortrait(string name)
    {
        if (portraits == null) return null;
        foreach (var p in portraits)
            if (p.speakerName == name) return p.portrait;
        return null;
    }

    // ── Interactable 介面 ─────────────────────────────────────

    public void TriggerAction()
    {
        if (_active != null && _active != this)
        {
            Debug.LogWarning($"[對話] 「{name}」沒開始：「{_active.name}」的對話還沒結束");
            return;
        }
        if (dialogueFile == null) Debug.LogWarning($"[對話] 「{name}」沒有設定 Dialogue File");

        // 剛被打開的 NPC（例如同一瞬間 SetActive 又觸發），Start 還沒跑，先把文本讀進來
        if (_entries.Count == 0 && dialogueFile != null) ParseDialogueFile();

        _active = this;

        _index = 0;
        if (_canvas) _canvas.gameObject.SetActive(true);
        if (optionsPanel) optionsPanel.SetActive(false);
        if (resultPanel) resultPanel.SetActive(false);
        if (dialoguePanel) dialoguePanel.SetActive(true);
        Player.CanMove = false;
        Advance();
    }

    // 只會觸發一次（給「進房間自動開始對話」這類用途，避免每次進來都重播）
    private bool _triggeredOnce;
    public void TriggerOnce()
    {
        if (_triggeredOnce) return;
        _triggeredOnce = true;
        TriggerAction();
    }

    // 還沒有這個記號才開始對話（例如：還沒騙過櫃檯小姐，每次經過都會被攔下來）
    public void TriggerUnlessFlag(string flag)
    {
        if (!GameFlags.Has(flag)) TriggerAction();
    }

    // 背包裡有這個道具才開始對話（例如帶著眼鏡走進房間，自動交給阿狸）
    public void TriggerIfHasItem(string itemName)
    {
        if (FindItem(itemName) != null) TriggerAction();
    }

    // 換成另一份對話文本（例如劇情進展後，同一個 NPC 說新的話）
    public void SetDialogueFile(TextAsset file)
    {
        dialogueFile = file;
        ParseDialogueFile();
        Debug.Log($"[對話] 「{name}」換成文本「{(file ? file.name : "無")}」");
    }

    // 標記成「已經播過」，之後 TriggerOnce 就不會再播（例如這段對話已經在別的地方播完了）
    public void MarkAsPlayed() => _triggeredOnce = true;

    // ── 對話推進 ─────────────────────────────────────────────

    private void OnDialogueClicked()
    {
        if (_active != this) return;
        if (optionsPanel && optionsPanel.activeSelf) return;   // 選項出現時要點按鈕
        _index++;
        Advance();
    }

    // 從 _index 開始，一路處理標記，直到停在一句台詞或一組選項
    private void Advance()
    {
        int guard = 0;
        while (_index < _entries.Count && guard++ < 5000)
        {
            var e = _entries[_index];
            switch (e.type)
            {
                case EntryType.Line:
                    if (_skipping) { _index++; continue; }   // 跳過中：台詞直接略過
                    if (dialoguePanel) dialoguePanel.SetActive(true);
                    ShowLine(e);
                    return;

                case EntryType.Choice:
                    ShowChoice(e);
                    return;

                case EntryType.Label:
                    _index++;
                    continue;

                case EntryType.Goto:
                    if (_labels.TryGetValue(e.text, out int target)) _index = target;
                    else { Debug.LogWarning($"[對話] 找不到標籤 {e.text}"); _index++; }
                    continue;

                case EntryType.End:
                    CloseAll();
                    return;

                case EntryType.Event:
                    FireEvent(e.text);
                    _index++;
                    continue;

                case EntryType.Set:
                    GameFlags.Set(e.text);
                    _index++;
                    continue;

                case EntryType.If:
                    if (GameFlags.Has(e.text) && _labels.TryGetValue(e.choiceTargets[0], out int ifTarget))
                        _index = ifTarget;
                    else
                        _index++;
                    continue;

                case EntryType.IfItem:
                    if (FindItem(e.text) != null && _labels.TryGetValue(e.choiceTargets[0], out int itemTarget))
                        _index = itemTarget;
                    else
                        _index++;
                    continue;

                case EntryType.Quest:
                    QuestUI.Set(e.text.Replace("<br>", "\n"));
                    _index++;
                    continue;

                case EntryType.Give:
                {
                    ItemData give = null;
                    if (giveItems != null)
                        foreach (var it in giveItems)
                            if (it != null && (it.itemName == e.text || it.name == e.text)) { give = it; break; }
                    if (give != null && Inventory.Instance != null) Inventory.Instance.Add(give);
                    else Debug.LogWarning($"[對話] 找不到要給的道具「{e.text}」，請把它拖進 Give Items 清單");
                    _index++;
                    continue;
                }

                case EntryType.Take:
                {
                    var item = FindItem(e.text);
                    if (item != null) Inventory.Instance.Remove(item);
                    else Debug.LogWarning($"[對話] 背包裡沒有「{e.text}」，沒辦法拿走");
                    _index++;
                    continue;
                }
            }
        }

        // 文本播完
        if (!_hasChoices && showOptionsAfter && options != null && options.Length > 0)
        {
            if (dialoguePanel) dialoguePanel.SetActive(false);
            ShowInspectorOptions();
        }
        else
        {
            CloseAll();
        }
    }

    private void ShowLine(Entry line)
    {
        if (speakerNameText) speakerNameText.text = line.speakerName;
        if (dialogueText) dialogueText.text = line.text;

        if (line.isPlayer)
        {
            // 玩家在左
            if (leftPortrait)
            {
                leftPortrait.gameObject.SetActive(line.portrait != null);
                if (line.portrait != null) leftPortrait.sprite = line.portrait;
            }
            if (rightPortrait) rightPortrait.gameObject.SetActive(false);
        }
        else
        {
            // NPC 在右
            if (rightPortrait)
            {
                rightPortrait.gameObject.SetActive(line.portrait != null);
                if (line.portrait != null) rightPortrait.sprite = line.portrait;
            }
            if (leftPortrait) leftPortrait.gameObject.SetActive(false);
        }
    }

    // ── 文本裡的選項 [CHOICE] ─────────────────────────────────

    private void ShowChoice(Entry choice)
    {
        // 對話框保留著（顯示選項前的最後一句），選項疊在上面
        SetupButtons(choice.choiceTexts, i =>
        {
            if (optionsPanel) optionsPanel.SetActive(false);
            string target = choice.choiceTargets[i];
            if (_labels.TryGetValue(target, out int idx)) _index = idx;
            else { Debug.LogWarning($"[對話] 找不到標籤 {target}"); _index++; }
            Advance();
        });
        if (optionsPanel) optionsPanel.SetActive(true);
    }

    // ── Inspector 裡的舊式選項（單句結果） ─────────────────────

    private void ShowInspectorOptions()
    {
        var labels = new List<string>();
        foreach (var o in options) labels.Add(o.buttonLabel);

        SetupButtons(labels, OnInspectorOptionSelected);
        if (resultPanel) resultPanel.SetActive(false);
        if (optionsPanel) optionsPanel.SetActive(true);
    }

    private void OnInspectorOptionSelected(int idx)
    {
        if (options == null || idx >= options.Length) return;
        string text = options[idx].resultText;
        if (string.IsNullOrEmpty(text)) { CloseAll(); return; }
        if (optionsPanel) optionsPanel.SetActive(false);
        if (resultText) resultText.text = text;
        if (resultPanel) resultPanel.SetActive(true);
    }

    private void OnResultClicked()
    {
        if (_active != this) return;
        if (resultPanel) resultPanel.SetActive(false);
        ShowInspectorOptions();
    }

    // ── 按鈕 ─────────────────────────────────────────────────

    private void SetupButtons(List<string> labels, Action<int> onSelect)
    {
        if (optionButtons == null) return;

        if (labels.Count > optionButtons.Length)
            Debug.LogWarning($"[對話] 有 {labels.Count} 個選項，但只有 {optionButtons.Length} 顆按鈕");

        for (int i = 0; i < optionButtons.Length; i++)
        {
            var btn = optionButtons[i];
            if (btn == null) continue;

            if (i < labels.Count)
            {
                TMP_Text lbl = (optionLabels != null && i < optionLabels.Length && optionLabels[i] != null)
                    ? optionLabels[i]
                    : btn.GetComponentInChildren<TMP_Text>(true);
                if (lbl) lbl.text = labels[i];

                btn.gameObject.SetActive(true);
                btn.onClick.RemoveAllListeners();
                int idx = i;
                btn.onClick.AddListener(() => onSelect(idx));
            }
            else
            {
                btn.gameObject.SetActive(false);
            }
        }
    }

    // ── 工具 ─────────────────────────────────────────────────

    // 用道具名稱（Item Name，或道具檔的檔名）在背包裡找道具
    private static ItemData FindItem(string itemName)
    {
        if (Inventory.Instance == null) return null;
        foreach (var it in Inventory.Instance.Items)
            if (it != null && (it.itemName == itemName || it.name == itemName)) return it;
        return null;
    }

    private void FireEvent(string eventName)
    {
        if (events != null)
            foreach (var ev in events)
                if (ev != null && ev.eventName == eventName)
                {
                    Debug.Log($"[對話] 觸發事件 {eventName}");
                    ev.onEvent?.Invoke();
                    return;
                }
        Debug.LogWarning($"[對話] 找不到事件「{eventName}」，請在 Inspector 的 Events 裡加一個同名的");
    }

    private void CloseAll()
    {
        if (_active == this) _active = null;
        if (optionsPanel) optionsPanel.SetActive(false);
        if (_canvas) _canvas.gameObject.SetActive(false);
        Player.CanMove = true;
    }

    private void AddClickEvent(GameObject obj, Action callback)
    {
        if (obj == null) return;
        var trigger = obj.GetComponent<EventTrigger>();
        if (trigger == null) trigger = obj.AddComponent<EventTrigger>();
        var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
        entry.callback.AddListener((_) => callback());
        trigger.triggers.Add(entry);
    }
}