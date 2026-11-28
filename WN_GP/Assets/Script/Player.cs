using UnityEngine;

public class Player : MonoBehaviour
{
    [Header("移動")]
    [Tooltip("取消勾選 = 小狼不會用鍵盤走路（點擊解謎遊戲用）")]
    public bool canWalk = true;
    public float speed;
    public bool restrictToFourDirections = true;

    // 外部可控制是否停止移動（對話、劇情、選單開啟時用）
    // 其他程式（對話、鏡頭、物品欄…）都靠這個判斷「現在是不是在對話中」，請保留
    public static bool CanMove = true;

    private Animator _animator;
    private Vector2 _moveDir;

    // 每次按 Play 重新開始時，確保一開始是可以操作的
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() => CanMove = true;

    void Start()
    {
        _animator = GetComponentInChildren<Animator>();
    }

    void Update()
    {
        HandleMovement();
    }

    void HandleMovement()
    {
        // 不能移動（對話中），或設定成不走路 → 動畫歸零
        if (!CanMove || !canWalk)
        {
            SetAnim(0f, 0f);
            return;
        }

        _moveDir.x = Input.GetAxisRaw("Horizontal");
        _moveDir.y = Input.GetAxisRaw("Vertical");

        Vector2 moveForMotion = _moveDir;
        if (restrictToFourDirections && _moveDir.magnitude >= 0.1f)
        {
            if (Mathf.Abs(_moveDir.y) >= Mathf.Abs(_moveDir.x))
                moveForMotion = new Vector2(0f, _moveDir.y);
            else
                moveForMotion = new Vector2(_moveDir.x, 0f);
        }

        Vector2 moveNormalized = moveForMotion.magnitude > 1f ? moveForMotion.normalized : moveForMotion;
        Vector3 direction = new Vector3(moveNormalized.x, moveNormalized.y, 0f);
        transform.Translate(direction * speed * Time.deltaTime);

        if (_moveDir.magnitude < 0.1f)
            SetAnim(0f, 0f);
        else if (Mathf.Abs(_moveDir.y) >= Mathf.Abs(_moveDir.x))
            SetAnim(0f, _moveDir.y);
        else
            SetAnim(_moveDir.x, 0f);
    }

    // 有 Animator 才設定動畫，沒有就略過（不會再報錯）
    private void SetAnim(float x, float y)
    {
        if (_animator == null) return;
        _animator.SetFloat("DirX", x);
        _animator.SetFloat("DirY", y);
    }
}