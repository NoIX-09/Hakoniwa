using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.EnhancedTouch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;
using EnhancedTouch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using Finger = UnityEngine.InputSystem.EnhancedTouch.Finger;
#endif

/// <summary>
/// 移动端适配：横屏自动旋转、屏幕虚拟摇杆与触屏操作提示。
/// 桌面端不会启用（编辑器可用 PlayerPrefs "Hakoniwa.Mobile.Preview" = 1 预览）。
/// </summary>
public class MobileControlsOverlay : MonoBehaviour
{
    private Canvas canvas;
    private RectTransform joystickBase;
    private RectTransform joystickKnob;
    private GameObject hudRoot;
    private float baseRadius = 74f;

    private int activeFingerId = -1;
    private Vector2 knobOrigin;
    private bool joystickActive;

    public static bool ShouldEnableMobileMode()
    {
        return Application.isMobilePlatform ||
               SystemInfo.deviceType == DeviceType.Handheld ||
               PlayerPrefs.GetInt("Hakoniwa.Mobile.Preview", 0) == 1;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (!ShouldEnableMobileMode()) return;
        if (FindFirstObjectByType<MobileControlsOverlay>() != null) return;

        if (Application.isMobilePlatform || SystemInfo.deviceType == DeviceType.Handheld)
        {
            // 箱庭是横向漫游场景：手机端默认只允许左右横屏自动旋转。
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.AutoRotation;
        }

        GameObject go = new GameObject("MobileControlsOverlay");
        DontDestroyOnLoad(go);
        go.AddComponent<MobileControlsOverlay>();
    }

#if ENABLE_INPUT_SYSTEM
    private void OnEnable()
    {
        EnhancedTouchSupport.Enable();
        EnhancedTouch.onFingerDown += HandleFingerDown;
        EnhancedTouch.onFingerMove += HandleFingerMove;
        EnhancedTouch.onFingerUp += HandleFingerUp;
    }

    private void OnDisable()
    {
        EnhancedTouch.onFingerDown -= HandleFingerDown;
        EnhancedTouch.onFingerMove -= HandleFingerMove;
        EnhancedTouch.onFingerUp -= HandleFingerUp;
        GameInput.VirtualMove = Vector2.zero;
    }
#else
    private void UpdateLegacyTouch()
    {
        if (!joystickActive) return;
        bool found = false;
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch t = Input.GetTouch(i);
            if (t.fingerId != activeFingerId) continue;
            found = true;
            if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
            {
                EndJoystick();
                return;
            }
            UpdateKnob(t.position);
            break;
        }
        if (!found) EndJoystick();
    }
#endif

#if ENABLE_INPUT_SYSTEM
    private void HandleFingerDown(Finger finger)
    {
        if (joystickActive || joystickBase == null) return;
        Vector2 pos = finger.currentTouch.screenPosition;
        if (!RectTransformUtility.RectangleContainsScreenPoint(joystickBase, pos, null)) return;
        joystickActive = true;
        activeFingerId = finger.index;
        UpdateKnob(pos);
    }

    private void HandleFingerMove(Finger finger)
    {
        if (!joystickActive || finger.index != activeFingerId) return;
        UpdateKnob(finger.currentTouch.screenPosition);
    }

    private void HandleFingerUp(Finger finger)
    {
        if (finger.index == activeFingerId) EndJoystick();
    }

    private void UpdateKnob(Vector2 screenPosition)
    {
        if (joystickBase == null || joystickKnob == null) return;
        Vector2 local;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                joystickBase, screenPosition, null, out local))
        {
            return;
        }

        float scale = canvas != null ? canvas.scaleFactor : 1f;
        float radius = baseRadius * scale;
        Vector2 clamped = Vector2.ClampMagnitude(local, radius);
        joystickKnob.anchoredPosition = clamped;
        Vector2 move = clamped / radius;
        GameInput.VirtualMove = new Vector2(move.x, move.y);
    }

    private void EndJoystick()
    {
        joystickActive = false;
        activeFingerId = -1;
        GameInput.VirtualMove = Vector2.zero;
        if (joystickKnob != null) joystickKnob.anchoredPosition = Vector2.zero;
    }
#endif

    private void Start()
    {
        BuildOverlay();
    }

    private void BuildOverlay()
    {
        GameObject canvasGo = new GameObject("MobileHudCanvas", typeof(Canvas), typeof(CanvasScaler),
            typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);
        canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;

        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        scaler.scaleFactor = Mathf.Clamp(Screen.height / 800f, 0.8f, 2.6f);

        hudRoot = new GameObject("MobileHud", typeof(RectTransform));
        hudRoot.transform.SetParent(canvasGo.transform, false);
        RectTransform rootRect = hudRoot.GetComponent<RectTransform>();
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;

        // 触屏操作提示（替换左下角的键盘说明）
        GameObject controls = GameObject.Find("Controls");
        if (controls != null)
        {
            Text t = controls.GetComponent<Text>();
            if (t != null)
            {
                t.text = "左侧摇杆 / 点击地面移动 · 拖动旋转视角 · 双指缩放 · 点击物体交互";
                t.fontSize = 16;
            }
        }
        Text signature = null;
        GameObject sigGo = GameObject.Find("Signature");
        if (sigGo != null) signature = sigGo.GetComponent<Text>();
        if (signature != null) signature.fontSize = 14;

        // 把提示文字整体上移，避开摇杆区域
        if (controls != null)
        {
            RectTransform cr = controls.GetComponent<RectTransform>();
            if (cr != null) cr.anchoredPosition = new Vector2(cr.anchoredPosition.x, 18f);
        }

        // 左下角虚拟摇杆
        float radius = baseRadius;
        GameObject baseGo = new GameObject("MoveJoystick", typeof(RectTransform), typeof(Image));
        baseGo.transform.SetParent(hudRoot.transform, false);
        joystickBase = baseGo.GetComponent<RectTransform>();
        joystickBase.anchorMin = new Vector2(0f, 0f);
        joystickBase.anchorMax = new Vector2(0f, 0f);
        joystickBase.pivot = new Vector2(0.5f, 0.5f);
        joystickBase.anchoredPosition = new Vector2(96f, 96f);
        joystickBase.sizeDelta = new Vector2(radius * 2f, radius * 2f);
        Image baseImage = baseGo.GetComponent<Image>();
        baseImage.sprite = TVUiKit.CircleSprite("MobileJoystickBase", 128);
        baseImage.type = Image.Type.Simple;
        baseImage.color = new Color(1f, 1f, 1f, 0.20f);
        baseImage.raycastTarget = true;

        Image baseRing = new GameObject("Ring", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        baseRing.transform.SetParent(joystickBase, false);
        baseRing.sprite = TVUiKit.CircleSprite("MobileJoystickRing", 128);
        baseRing.type = Image.Type.Simple;
        baseRing.color = new Color(1f, 1f, 1f, 0.35f);
        baseRing.raycastTarget = false;
        RectTransform ringRect = baseRing.rectTransform;
        ringRect.anchorMin = Vector2.zero;
        ringRect.anchorMax = Vector2.one;
        ringRect.offsetMin = Vector2.zero;
        ringRect.offsetMax = Vector2.zero;

        Image inner = new GameObject("Inner", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        inner.transform.SetParent(joystickBase, false);
        inner.sprite = TVUiKit.CircleSprite("MobileJoystickInner", 128);
        inner.type = Image.Type.Simple;
        inner.color = new Color(1f, 1f, 1f, 0.0f);
        inner.raycastTarget = false;
        RectTransform innerRect = inner.rectTransform;
        innerRect.anchorMin = Vector2.zero;
        innerRect.anchorMax = Vector2.one;
        innerRect.offsetMin = new Vector2(10f, 10f);
        innerRect.offsetMax = new Vector2(-10f, -10f);

        Image knob = new GameObject("Knob", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        knob.transform.SetParent(joystickBase, false);
        knob.sprite = TVUiKit.CircleSprite("MobileJoystickKnob", 128);
        knob.type = Image.Type.Simple;
        knob.color = new Color(1f, 0.97f, 0.92f, 0.72f);
        knob.raycastTarget = false;
        joystickKnob = knob.rectTransform;
        joystickKnob.anchorMin = new Vector2(0.5f, 0.5f);
        joystickKnob.anchorMax = new Vector2(0.5f, 0.5f);
        joystickKnob.pivot = new Vector2(0.5f, 0.5f);
        joystickKnob.sizeDelta = new Vector2(radius * 0.78f, radius * 0.78f);
        joystickKnob.anchoredPosition = Vector2.zero;
    }

    private void Update()
    {
        if (hudRoot == null) return;
        bool show = !GameInput.ModalUiOpen;
        if (hudRoot.activeSelf != show) hudRoot.SetActive(show);
        if (!show && joystickActive)
        {
#if ENABLE_INPUT_SYSTEM
            EndJoystick();
#else
            joystickActive = false;
            activeFingerId = -1;
            GameInput.VirtualMove = Vector2.zero;
#endif
        }

        if (Screen.width != lastWidth || Screen.height != lastHeight)
        {
            lastWidth = Screen.width;
            lastHeight = Screen.height;
            if (canvas != null)
            {
                CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
                if (scaler != null) scaler.scaleFactor = Mathf.Clamp(Screen.height / 800f, 0.8f, 2.6f);
            }
        }
#if !ENABLE_INPUT_SYSTEM
        UpdateLegacyTouch();
#endif
    }

    private int lastWidth;
    private int lastHeight;
}
