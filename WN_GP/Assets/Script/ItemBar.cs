using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 物品欄（簡單版）：點「物品欄_1」打開選單，選單裡列出拿到的道具。
// 對物件選「使用」時，選單會自動打開，點道具就使用。
// 按鈕的 On Click 不用自己設定，程式會接好。
public class ItemBar : MonoBehaviour
{
    public static ItemBar Instance { get; private set; }

    [Header("按鈕")]
    [Tooltip("打開選單的按鈕（物品欄_1）")]
    [SerializeField] private Button openButton;
    [Tooltip("關閉按鈕（選單_群組 底下的 Button）")]
    [SerializeField] private Button closeButton;
    [Tooltip("灰色遮罩（要有 Button 元件，點了也會關閉。可留空）")]
    [SerializeField] private Button maskButton;

    [Header("選單")]
    [Tooltip("要開關的選單（選單）")]
    [SerializeField] private GameObject menu;
    [Tooltip("道具格子要排在哪裡（選單裡放一個空物件，加 Grid Layout Group）")]
    [SerializeField] private Transform slotContainer;
    [Tooltip("道具格子 Prefab（掛 InventorySlotUI）")]
    [SerializeField] private InventorySlotUI slotPrefab;
    [Tooltip("沒有 Slot Prefab 時，程式自己做的格子大小")]
    [SerializeField] private Vector2 autoSlotSize = new Vector2(100f, 100f);
    [Tooltip("自己做的格子上，道具名稱用的字型（要支援中文；留空 = 用說明文字的字型）")]
    [SerializeField] private TMP_FontAsset labelFont;
    [Tooltip("點道具時顯示說明（可留空）")]
    [SerializeField] private TMP_Text descriptionText;

    private Action<ItemData> _onPicked;   // 有值 = 正在選道具來使用
    private Action _onCancel;
    private readonly List<GameObject> _slots = new List<GameObject>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() => Instance = null;

    private void Awake()
    {
        Instance = this;
        if (openButton) openButton.onClick.AddListener(Open);
        if (closeButton) closeButton.onClick.AddListener(Close);
        if (maskButton) maskButton.onClick.AddListener(Close);
        if (menu) menu.SetActive(false);
    }

    private void Start()
    {
        if (Inventory.Instance != null) Inventory.Instance.OnChanged += Refresh;
        else Debug.LogError("[物品欄] 場景裡找不到 Inventory（GameManager 上要掛 Inventory）");
    }

    private void OnDestroy()
    {
        if (Inventory.Instance != null) Inventory.Instance.OnChanged -= Refresh;
    }

    // ── 開關 ─────────────────────────────────────────────────

    public void Open()
    {
        if (_onPicked == null && !Player.CanMove) return;   // 對話中不能自己打開
        if (descriptionText) descriptionText.text = "";
        if (menu) menu.SetActive(true);
        Refresh();
    }

    public void Close()
    {
        if (menu) menu.SetActive(false);

        // 選道具時關掉 = 取消
        if (_onPicked != null)
        {
            var cb = _onCancel;
            _onPicked = null;
            _onCancel = null;
            cb?.Invoke();
        }
    }

    public bool IsOpen => menu != null && menu.activeSelf;

    // ── 對物件「使用」時（ObjectInteraction 會呼叫） ──────────

    public void OpenForSelection(string prompt, Action<ItemData> picked, Action cancelled = null)
    {
        _onPicked = picked;
        _onCancel = cancelled;
        if (descriptionText) descriptionText.text = prompt;
        if (menu) menu.SetActive(true);
        Refresh();
    }

    // ── 道具格子 ─────────────────────────────────────────────

    private void Refresh()
    {
        if (!IsOpen) return;
        if (slotContainer == null) { Debug.LogError("[物品欄] ItemBar 的 Slot Container 沒有設定（要拖入選單裡放格子的物件）"); return; }
        if (Inventory.Instance == null) { Debug.LogError("[物品欄] 場景裡找不到 Inventory"); return; }

        Debug.Log($"[物品欄] 顯示 {Inventory.Instance.Items.Count} 個道具到「{slotContainer.name}」");

        foreach (var s in _slots) if (s) Destroy(s);
        _slots.Clear();

        foreach (var item in Inventory.Instance.Items)
        {
            if (slotPrefab != null)
            {
                var slot = Instantiate(slotPrefab, slotContainer);
                slot.Setup(item, OnSlotClicked);
                _slots.Add(slot.gameObject);
            }
            else
            {
                _slots.Add(MakeSlot(item));   // 沒有 Prefab → 程式自己做一個格子
            }
        }
    }

    // 不用 Prefab，直接做一個格子：底圖 + 道具圖示 + 道具名稱
    private GameObject MakeSlot(ItemData item)
    {
        var go = new GameObject($"道具_{item.itemName}", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(slotContainer, false);
        ((RectTransform)go.transform).sizeDelta = autoSlotSize;

        var bg = go.GetComponent<Image>();
        bg.color = new Color(1f, 1f, 1f, 0.6f);            // 半透明白底

        go.GetComponent<Button>().onClick.AddListener(() => OnSlotClicked(item));

        // 圖示
        if (item.icon != null)
        {
            var iconGo = new GameObject("圖示", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(go.transform, false);
            var rt = (RectTransform)iconGo.transform;
            rt.anchorMin = new Vector2(0f, 0.25f);
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(6f, 0f);
            rt.offsetMax = new Vector2(-6f, -6f);
            var img = iconGo.GetComponent<Image>();
            img.sprite = item.icon;
            img.preserveAspect = true;
            img.raycastTarget = false;
        }

        // 名稱
        var textGo = new GameObject("名稱", typeof(RectTransform), typeof(TextMeshProUGUI));
        textGo.transform.SetParent(go.transform, false);
        var trt = (RectTransform)textGo.transform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = new Vector2(1f, item.icon != null ? 0.25f : 1f);
        trt.offsetMin = new Vector2(2f, 2f);
        trt.offsetMax = new Vector2(-2f, -2f);
        var tmp = textGo.GetComponent<TextMeshProUGUI>();
        var font = labelFont != null ? labelFont : (descriptionText != null ? descriptionText.font : null);
        if (font != null) tmp.font = font;
        tmp.text = item.itemName;
        tmp.color = Color.black;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 10;
        tmp.fontSizeMax = 24;
        tmp.raycastTarget = false;

        return go;
    }

    private void OnSlotClicked(ItemData item)
    {
        if (_onPicked != null)   // 選道具來使用：點了就用
        {
            var cb = _onPicked;
            _onPicked = null;
            _onCancel = null;
            if (menu) menu.SetActive(false);
            cb(item);
            return;
        }

        // 平常：顯示說明
        if (descriptionText)
            descriptionText.text = string.IsNullOrEmpty(item.description)
                ? item.itemName
                : $"{item.itemName}：{item.description}";
    }
}