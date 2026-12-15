using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 鼠标射线交互：从相机向鼠标位置发射射线，命中 Interactable 时显示提示，
/// 左键点击调用 Interact()。墙和地面放在 Ignore Raycast 层，不会挡射线。
/// </summary>
public class PlayerInteractor : MonoBehaviour
{
    [Header("射线")]
    [Tooltip("发射射线的相机，留空则使用 Camera.main。")]
    [SerializeField] private Camera rayCamera;

    [Tooltip("射线最远距离（米）。")]
    [SerializeField] private float maxDistance = 25f;

    [Tooltip("射线检测的层。默认排除 Ignore Raycast（Layer 2），墙/门窗/玩家都在这一层。")]
    [SerializeField] private LayerMask rayMask = ~(1 << 2);

    [Tooltip("是否忽略 Trigger 碰撞体。")]
    [SerializeField] private bool ignoreTriggers = true;

    [Header("提示 UI")]
    [Tooltip("提示面板，鼠标悬停到可交互物体时显示。")]
    [SerializeField] private GameObject promptPanel;

    [Tooltip("提示文字组件。")]
    [SerializeField] private Text promptText;

    [Tooltip("提示格式，{0} 会替换成 Interactable 的 prompt。")]
    [SerializeField] private string promptFormat = "Click: {0}";

    [Header("高亮")]
    [Tooltip("射线命中时提示文字的颜色。")]
    [SerializeField] private Color promptColor = new Color(1f, 0.92f, 0.75f);

    [Header("点击判定")]
    [Tooltip("鼠标按下到抬起的位移超过这个像素值就当作拖动，不触发交互。")]
    [Range(0f, 40f)]
    [SerializeField] private float clickDragThreshold = 8f;

    [Tooltip("第一人称下从屏幕中心发射射线；第三人称从鼠标位置发射。")]
    [SerializeField] private bool rayFromScreenCenter = false;

    private Interactable current;
    private bool pointerDown;
    private Vector2 pointerDownPosition;

    private void Awake()
    {
        if (rayCamera == null)
        {
            rayCamera = Camera.main;
        }

        HidePrompt();
    }

    /// <summary>编辑器构建脚本用。</summary>
    public void Setup(Camera cam, Text text, GameObject panel)
    {
        rayCamera = cam;
        promptText = text;
        promptPanel = panel;
    }

    /// <summary>编辑器构建脚本用：设置射线层，例如 Default + Interactable（门窗）。</summary>
    public void SetRayMask(LayerMask mask)
    {
        rayMask = mask;
    }

    /// <summary>切换第一/第三人称时更新射线相机。</summary>
    public void SetRayCamera(Camera cam)
    {
        rayCamera = cam;
    }

    /// <summary>第一人称用屏幕中心，第三人称用鼠标位置。</summary>
    public void SetScreenCenter(bool value)
    {
        rayFromScreenCenter = value;
    }

    /// <summary>编辑器构建脚本用：是否忽略 Trigger 碰撞体。交互热区做成 Trigger 时设为 false。</summary>
    public void SetIgnoreTriggers(bool value)
    {
        ignoreTriggers = value;
    }

    /// <summary>编辑器构建脚本用：设置提示格式，例如 "点击：{0}"。</summary>
    public void SetPromptFormat(string format)
    {
        promptFormat = format;
    }

    private void Update()
    {
        if (GameInput.ModalUiOpen)
        {
            if (current != null)
            {
                current = null;
            }
            HidePrompt();
            pointerDown = false;
            return;
        }

        if (rayCamera == null)
        {
            rayCamera = Camera.main;
        }

        if (rayCamera == null)
        {
            return;
        }

        bool pointerOverUI = GameInput.IsPointerOverUI();

        Interactable hovered = null;

        if (!pointerOverUI)
        {
            Vector2 pointer = rayFromScreenCenter
                ? new Vector2(Screen.width * 0.5f, Screen.height * 0.5f)
                : GameInput.PointerPosition;

            Ray ray = rayCamera.ScreenPointToRay(pointer);
            QueryTriggerInteraction query = ignoreTriggers
                ? QueryTriggerInteraction.Ignore
                : QueryTriggerInteraction.Collide;

            // 用 RaycastAll 找最近的 Interactable，避免家具/模型的实体碰撞体挡住热区
            RaycastHit[] hits = Physics.RaycastAll(ray, maxDistance, rayMask, query);
            float nearest = float.MaxValue;
            for (int i = 0; i < hits.Length; i++)
            {
                Interactable candidate = hits[i].collider.GetComponentInParent<Interactable>();
                if (candidate == null || !candidate.CanInteract) continue;
                if (hits[i].distance < nearest)
                {
                    nearest = hits[i].distance;
                    hovered = candidate;
                }
            }
        }

        if (hovered != current)
        {
            current = hovered;
            UpdatePrompt();
        }

        if (GameInput.ClickDown)
        {
            pointerDown = true;
            pointerDownPosition = GameInput.PointerPosition;
        }

        if (GameInput.ClickUp && pointerDown)
        {
            pointerDown = false;
            Vector2 pointer = GameInput.PointerPosition;
            bool wasDrag = (pointer - pointerDownPosition).magnitude > clickDragThreshold;

            if (!wasDrag && !pointerOverUI && current != null)
            {
                current.Interact();
                UpdatePrompt();
            }
        }
    }

    private void UpdatePrompt()
    {
        if (current == null)
        {
            HidePrompt();
            return;
        }

        if (promptPanel != null)
        {
            promptPanel.SetActive(true);
        }

        if (promptText != null)
        {
            promptText.text = string.Format(promptFormat, current.Prompt);
            promptText.color = promptColor;
        }
    }

    private void HidePrompt()
    {
        if (promptPanel != null)
        {
            promptPanel.SetActive(false);
        }
    }
}
