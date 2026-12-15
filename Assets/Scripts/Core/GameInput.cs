using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;
#endif

/// <summary>
/// 输入适配层：同一套脚本在旧 Input Manager 和新 Input System 下都能用。
/// 桌面端使用键鼠；移动端把单指触摸映射为指针（点击 / 拖动 / 视角），双指捏合缩放。
/// </summary>
public static class GameInput
{
    /// <summary>电视终端等全屏模态界面打开时为 true，屏蔽角色移动、视角与全局快捷键。</summary>
    public static bool ModalUiOpen { get; set; }

    private static Vector2 virtualMove;
    private static int touchFrame = -1;
    private static bool touchPointerActive;
    private static Vector2 touchPointer;
    private static Vector2 touchLook;
    private static bool touchClickDown;
    private static bool touchClickUp;
    private static bool touchHeld;
    private static bool touchHeldPrev;
    private static bool suppressTouchUntilNew;
    private static readonly HashSet<int> blockedTouchIds = new HashSet<int>();
    private static int lastTouchId = -1;

    /// <summary>虚拟摇杆输入（移动端由屏幕摇杆设置），范围 -1..1。</summary>
    public static Vector2 VirtualMove
    {
        get { return virtualMove; }
        set
        {
            virtualMove = new Vector2(Mathf.Clamp(value.x, -1f, 1f), Mathf.Clamp(value.y, -1f, 1f));
            if (virtualMove.sqrMagnitude > 1f) virtualMove.Normalize();
        }
    }

    /// <summary>WASD / 方向键 + 虚拟摇杆，x = 左右，y = 前后。</summary>
    public static Vector2 Move
    {
        get
        {
            Vector2 keyboard = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) keyboard.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) keyboard.x -= 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) keyboard.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) keyboard.y -= 1f;
            }
#else
            keyboard = new Vector2(UnityEngine.Input.GetAxisRaw("Horizontal"),
                                    UnityEngine.Input.GetAxisRaw("Vertical"));
#endif
            Vector2 result = keyboard + virtualMove;
            if (result.sqrMagnitude > 1f) result.Normalize();
            return result;
        }
    }

    /// <summary>鼠标 / 单指拖动本帧位移，单位约等于像素。</summary>
    public static Vector2 LookDelta
    {
        get
        {
            RefreshTouch();
            if (touchPointerActive) return touchLook;
#if ENABLE_INPUT_SYSTEM
            Mouse mouse = Mouse.current;
            return mouse == null ? Vector2.zero : mouse.delta.ReadValue();
#else
            return new Vector2(UnityEngine.Input.GetAxis("Mouse X"),
                               UnityEngine.Input.GetAxis("Mouse Y")) * 10f;
#endif
        }
    }

    /// <summary>鼠标右键是否按住（环绕视角）。</summary>
    public static bool OrbitHeld
    {
        get
        {
#if ENABLE_INPUT_SYSTEM
            Mouse mouse = Mouse.current;
            return mouse != null && mouse.rightButton.isPressed;
#else
            return UnityEngine.Input.GetMouseButton(1);
#endif
        }
    }

    /// <summary>滚轮缩放，归一化到约 -1 ~ 1。</summary>
    public static float Scroll
    {
        get
        {
#if ENABLE_INPUT_SYSTEM
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                return 0f;
            }

            float value = mouse.scroll.ReadValue().y;
            // Windows 下一个滚轮刻度是 120，macOS 触控板通常是小数值。
            if (Mathf.Abs(value) > 10f)
            {
                value /= 120f;
            }

            return Mathf.Clamp(value, -1f, 1f);
#else
            return Mathf.Clamp(UnityEngine.Input.mouseScrollDelta.y, -1f, 1f);
#endif
        }
    }

    /// <summary>左键 / 单指是否在本帧按下（射线交互）。</summary>
    public static bool ClickDown
    {
        get
        {
            RefreshTouch();
            if (touchPointerActive) return touchClickDown;
#if ENABLE_INPUT_SYSTEM
            Mouse mouse = Mouse.current;
            return mouse != null && mouse.leftButton.wasPressedThisFrame;
#else
            return UnityEngine.Input.GetMouseButtonDown(0);
#endif
        }
    }

    /// <summary>左键 / 单指是否在本帧抬起。</summary>
    public static bool ClickUp
    {
        get
        {
            RefreshTouch();
            if (touchPointerActive) return touchClickUp;
#if ENABLE_INPUT_SYSTEM
            Mouse mouse = Mouse.current;
            return mouse != null && mouse.leftButton.wasReleasedThisFrame;
#else
            return UnityEngine.Input.GetMouseButtonUp(0);
#endif
        }
    }

    /// <summary>左键 / 单指是否按住。</summary>
    public static bool LeftHeld
    {
        get
        {
            RefreshTouch();
            if (touchPointerActive) return touchHeld;
#if ENABLE_INPUT_SYSTEM
            Mouse mouse = Mouse.current;
            return mouse != null && mouse.leftButton.isPressed;
#else
            return UnityEngine.Input.GetMouseButton(0);
#endif
        }
    }

    /// <summary>截图快捷键：P 或 F12。</summary>
    public static bool PhotoPressed
    {
        get
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb == null) return false;
            return kb.pKey.wasPressedThisFrame || kb.f12Key.wasPressedThisFrame;
#else
            return UnityEngine.Input.GetKeyDown(KeyCode.P) || UnityEngine.Input.GetKeyDown(KeyCode.F12);
#endif
        }
    }

    /// <summary>V 键按下：切换第一/第三人称。</summary>
    public static bool ViewTogglePressed
    {
        get
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            return kb != null && kb.vKey.wasPressedThisFrame;
#else
            return UnityEngine.Input.GetKeyDown(KeyCode.V);
#endif
        }
    }

    private static float lastPinchDistance;
    private static bool hadPinch;
    private static float lastPinchDelta;
    private static int lastPinchFrame = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        virtualMove = Vector2.zero;
        touchFrame = -1;
        touchPointerActive = false;
        touchHeld = false;
        touchHeldPrev = false;
        suppressTouchUntilNew = false;
        blockedTouchIds.Clear();
        lastTouchId = -1;
#if ENABLE_INPUT_SYSTEM
        EnhancedTouchSupport.Enable();
#endif
    }

    // ------------------------------------------------------------------
    // 触摸 → 指针映射
    // ------------------------------------------------------------------

    private static void RefreshTouch()
    {
        if (Time.frameCount == touchFrame) return;
        touchFrame = Time.frameCount;

        touchPointerActive = false;
        touchLook = Vector2.zero;
        touchClickDown = false;
        touchClickUp = false;
        bool heldNow = false;

#if ENABLE_INPUT_SYSTEM
        if (!EnhancedTouchSupport.enabled) EnhancedTouchSupport.Enable();
        var touches = UnityEngine.InputSystem.EnhancedTouch.Touch.activeTouches;
        int count = touches.Count;

        if (count == 0)
        {
            // 某些设备抬起的手指不会在 activeTouches 里停留一帧，这里补一个抬起事件。
            if (touchHeldPrev && !suppressTouchUntilNew)
            {
                touchClickUp = true;
                touchPointerActive = true;
            }
            touchHeldPrev = false;
            suppressTouchUntilNew = false;
            blockedTouchIds.Clear();
            lastTouchId = -1;
            touchHeld = false;
            return;
        }

        // 清理已经离开的触点记录；记录哪些手指落在 UI 上（按钮 / 摇杆），其余手指才驱动世界指针。
        if (blockedTouchIds.Count > 0)
        {
            blockedTouchIds.RemoveWhere(id =>
            {
                for (int k = 0; k < count; k++)
                {
                    if (touches[k].touchId == id) return false;
                }
                return true;
            });
        }
        for (int i = 0; i < count; i++)
        {
            var t = touches[i];
            if (t.phase == TouchPhase.Began)
            {
                if (IsOverUiAt(t.screenPosition)) blockedTouchIds.Add(t.touchId);
                else blockedTouchIds.Remove(t.touchId);
            }
        }

        int freeCount = 0;
        var freeTouch = touches[0];
        for (int i = 0; i < count; i++)
        {
            var t = touches[i];
            if (blockedTouchIds.Contains(t.touchId)) continue;
            if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
            {
                // 已抬起的手指不参与当前指针位置，但保留抬起事件。
                freeCount++;
                if (freeCount == 1) freeTouch = t;
                continue;
            }
            freeCount++;
            if (freeCount == 1) freeTouch = t;
        }

        if (freeCount >= 2)
        {
            // 双指捏合：不产生世界点击 / 拖动 / 视角，等手指全部离开后再恢复。
            suppressTouchUntilNew = true;
            touchHeldPrev = false;
            touchHeld = false;
            touchPointer = freeTouch.screenPosition;
            lastTouchId = freeTouch.touchId;
            return;
        }

        if (freeCount == 0)
        {
            if (touchHeldPrev && !suppressTouchUntilNew)
            {
                touchClickUp = true;
                touchPointerActive = true;
            }
            touchHeldPrev = false;
            touchHeld = false;
            touchPointerActive = touchPointerActive || touchClickUp;
            return;
        }

        var touch = freeTouch;
        touchPointer = touch.screenPosition;
        lastTouchId = touch.touchId;

        if (suppressTouchUntilNew)
        {
            touchHeld = false;
            touchHeldPrev = false;
            return;
        }

        touchPointerActive = true;
        switch (touch.phase)
        {
            case TouchPhase.Began:
                touchClickDown = true;
                heldNow = true;
                break;
            case TouchPhase.Moved:
                heldNow = true;
                touchLook = touch.delta;
                break;
            case TouchPhase.Stationary:
                heldNow = true;
                break;
            case TouchPhase.Ended:
                touchClickUp = true;
                break;
            case TouchPhase.Canceled:
                break;
        }
        touchHeld = heldNow;
        touchHeldPrev = heldNow;
#else
        int count = UnityEngine.Input.touchCount;
        if (count == 0)
        {
            if (touchHeldPrev && !suppressTouchUntilNew)
            {
                touchClickUp = true;
                touchPointerActive = true;
            }
            touchHeldPrev = false;
            suppressTouchUntilNew = false;
            touchHeld = false;
            return;
        }
        if (count >= 2)
        {
            suppressTouchUntilNew = true;
            touchHeldPrev = false;
            touchHeld = false;
            touchPointer = UnityEngine.Input.GetTouch(0).position;
            return;
        }
        UnityEngine.Touch touch = UnityEngine.Input.GetTouch(0);
        touchPointer = touch.position;
        if (suppressTouchUntilNew)
        {
            touchHeld = false;
            touchHeldPrev = false;
            return;
        }
        touchPointerActive = true;
        switch (touch.phase)
        {
            case UnityEngine.TouchPhase.Began:
                touchClickDown = true; heldNow = true; break;
            case UnityEngine.TouchPhase.Moved:
                heldNow = true; touchLook = touch.deltaPosition; break;
            case UnityEngine.TouchPhase.Stationary:
                heldNow = true; break;
            case UnityEngine.TouchPhase.Ended:
                touchClickUp = true; break;
        }
        touchHeld = heldNow;
        touchHeldPrev = heldNow;
#endif
    }

    /// <summary>当前指针位置是否落在 UI 上（支持鼠标与触摸）。</summary>
    public static bool IsPointerOverUI()
    {
        return IsOverUiAt(PointerPosition);
    }

    private static readonly List<RaycastResult> uiRaycastResults = new List<RaycastResult>();

    private static bool IsOverUiAt(Vector2 screenPosition)
    {
        EventSystem es = EventSystem.current;
        if (es == null) return false;
        PointerEventData data = new PointerEventData(es);
        data.position = screenPosition;
        uiRaycastResults.Clear();
        es.RaycastAll(data, uiRaycastResults);
        return uiRaycastResults.Count > 0;
    }

    /// <summary>双指捏合距离变化（像素）：两指张开为正，捏紧为负。</summary>
    public static float PinchDelta
    {
        get
        {
            if (Time.frameCount == lastPinchFrame)
            {
                return lastPinchDelta;
            }

            lastPinchFrame = Time.frameCount;
            float delta = 0f;

#if ENABLE_INPUT_SYSTEM
            if (!EnhancedTouchSupport.enabled)
            {
                EnhancedTouchSupport.Enable();
            }
            var touches = UnityEngine.InputSystem.EnhancedTouch.Touch.activeTouches;
            if (touches.Count >= 2)
            {
                float distance = Vector2.Distance(
                    touches[0].screenPosition, touches[1].screenPosition);
                if (hadPinch)
                {
                    delta = distance - lastPinchDistance;
                }
                lastPinchDistance = distance;
                hadPinch = true;
            }
            else
            {
                hadPinch = false;
            }
#else
            if (UnityEngine.Input.touchCount >= 2)
            {
                float distance = Vector2.Distance(
                    UnityEngine.Input.GetTouch(0).position,
                    UnityEngine.Input.GetTouch(1).position);
                if (hadPinch)
                {
                    delta = distance - lastPinchDistance;
                }
                lastPinchDistance = distance;
                hadPinch = true;
            }
            else
            {
                hadPinch = false;
            }
#endif
            lastPinchDelta = delta;
            return delta;
        }
    }

    /// <summary>T 键按下：切换昼夜演示时间。</summary>
    public static bool TimeTogglePressed
    {
        get
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            return kb != null && kb.tKey.wasPressedThisFrame;
#else
            return UnityEngine.Input.GetKeyDown(KeyCode.T);
#endif
        }
    }

    /// <summary>Y 键按下：切换晴 / 雨。</summary>
    public static bool WeatherTogglePressed
    {
        get
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            return kb != null && kb.yKey.wasPressedThisFrame;
#else
            return UnityEngine.Input.GetKeyDown(KeyCode.Y);
#endif
        }
    }

    /// <summary>指针屏幕坐标（左下角为原点）：触摸时返回手指位置。</summary>
    public static Vector2 PointerPosition
    {
        get
        {
            RefreshTouch();
            if (touchPointerActive) return touchPointer;
#if ENABLE_INPUT_SYSTEM
            Mouse mouse = Mouse.current;
            return mouse == null ? Vector2.zero : mouse.position.ReadValue();
#else
            return UnityEngine.Input.mousePosition;
#endif
        }
    }
}
