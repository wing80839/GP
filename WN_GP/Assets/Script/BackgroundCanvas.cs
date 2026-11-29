using UnityEngine;

// 掛在「背景專用」的 Canvas 上（這個 Canvas 要放在 Hierarchy 最上層，不能放在別的 Canvas 底下）。
// 讓這個 Canvas 畫在遊戲場景（房間、走廊）的後面，而不是蓋在前面。
// 你的遊戲會切換好幾台攝影機，這支程式會自動跟著目前開著的那台，
// 也會自動把背景放在那台攝影機看得到的最遠處。
[RequireComponent(typeof(Canvas))]
public class BackgroundCanvas : MonoBehaviour
{
    [Tooltip("排序：數字越小越後面。要比場景物件（通常是 0）小")]
    [SerializeField] private int orderInLayer = -100;

    private Canvas _canvas;
    private Camera _lastCam;

    private void Awake()
    {
        _canvas = GetComponent<Canvas>();

        if (!_canvas.isRootCanvas)
            Debug.LogError($"[背景] 「{name}」放在別的 Canvas 底下了，請把它拖到 Hierarchy 最上層，不然沒辦法畫在場景後面");

        _canvas.renderMode = RenderMode.ScreenSpaceCamera;
        _canvas.sortingOrder = orderInLayer;
    }

    private void LateUpdate()
    {
        Camera cam = ActiveCamera();
        if (cam == null) return;

        if (cam != _lastCam)
        {
            _lastCam = cam;
            _canvas.worldCamera = cam;
        }

        // 放在攝影機看得到的最遠處（比 Far 再近一點點），才會在所有場景物件後面
        float dist = Mathf.Max(cam.nearClipPlane + 0.01f, cam.farClipPlane * 0.98f);
        if (!Mathf.Approximately(_canvas.planeDistance, dist)) _canvas.planeDistance = dist;
    }

    // 目前正在顯示畫面的攝影機
    private static Camera ActiveCamera()
    {
        Camera best = null;
        foreach (var c in Camera.allCameras)
            if (c.isActiveAndEnabled && (best == null || c.depth > best.depth)) best = c;
        return best != null ? best : Camera.main;
    }
}