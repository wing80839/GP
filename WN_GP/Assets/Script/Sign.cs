using UnityEngine;
using UnityEngine.EventSystems;

// 用滑鼠點這個物件時，觸發它身上的 Interactable（ObjectInteraction、NPCDialogue…）。
// 物件需要有 Collider2D。
[RequireComponent(typeof(Collider2D))]
public class Sign : MonoBehaviour
{
    private Interactable[] _targets;

    private void Awake()
    {
        // 身上有好幾個 Interactable 時全部都叫（不會只叫到第一個）
        _targets = GetComponents<Interactable>();
    }

    private void OnMouseDown()
    {
        // 點在 UI 上（對話框、選單按鈕）就不觸發，避免穿透
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

        foreach (var t in _targets)
            t?.TriggerAction();
    }
}