using UnityEngine;
using UnityEngine.UI;

// 掛在 UI 最上層（例如「UI」物件）。
// 遊戲開始時，把底下所有「裝飾用」的圖片和文字設成點擊可以穿透，
// 只保留按鈕（Button 等）可以被點，這樣滑鼠就能點到後面場景裡的物件。
public class UIClickThrough : MonoBehaviour
{
    [Tooltip("這些物件（和它們底下的東西）維持可以擋住點擊，例如對話框、物品欄選單")]
    [SerializeField] private GameObject[] keepBlocking;

    private void Awake()
    {
        int count = 0;
        foreach (var g in GetComponentsInChildren<Graphic>(true))
        {
            if (!g.raycastTarget) continue;
            if (g.GetComponentInParent<Selectable>(true) != null) continue;   // 按鈕本身和按鈕上的字、圖
            if (IsKept(g.transform)) continue;

            g.raycastTarget = false;
            count++;
        }
        Debug.Log($"[UI] 「{name}」底下有 {count} 個裝飾圖片／文字改成可以穿透點擊");
    }

    private bool IsKept(Transform t)
    {
        if (keepBlocking == null) return false;
        foreach (var k in keepBlocking)
            if (k != null && t.IsChildOf(k.transform)) return true;
        return false;
    }
}
