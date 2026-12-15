using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>运行时电视界面工具：中文字体、圆角贴图、按钮与文本工厂。</summary>
public static class TVUiKit
{
    private static Font cachedChineseFont;

    /// <summary>
    /// 设计稿按 1920×1080 标注；实际画布用 1280×720 参考分辨率（缩放系数 1），
    /// 所有坐标/尺寸/字号乘以此系数，动态字体按最终像素字号栅格化，避免缩放模糊。
    /// </summary>
    public static float LayoutScale = 2f / 3f;

    /// <summary>界面文字整体放大系数：让 1280×720 下的中文更清晰易读。</summary>
    public static float FontScale = 1.32f;

    public static float ScaleValue(float value)
    {
        return value * LayoutScale;
    }

    public static readonly string[] ChineseFontNames =
    {
        "PingFang SC",
        "Hiragino Sans GB",
        "Microsoft YaHei",
        "Noto Sans CJK SC",
        "Source Han Sans SC",
        "SimHei",
        "Arial Unicode MS"
    };

    public static Font GetChineseFont(int size = 22)
    {
        if (cachedChineseFont != null)
        {
            return cachedChineseFont;
        }

        cachedChineseFont = Font.CreateDynamicFontFromOSFont(ChineseFontNames, size);
        if (cachedChineseFont == null)
        {
            cachedChineseFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }
        return cachedChineseFont;
    }

    public static void ResetFontCache()
    {
        cachedChineseFont = null;
    }

    public static Sprite RoundedRect(string name, int size, float radius)
    {
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = name;
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        Color[] pixels = new Color[size * size];
        float r = Mathf.Clamp(radius, 1f, size * 0.5f - 1f);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float px = x + 0.5f;
                float py = y + 0.5f;
                float dx = Mathf.Max(r - px, px - (size - r), 0f);
                float dy = Mathf.Max(r - py, py - (size - r), 0f);
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(r - dist + 0.5f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();
        Sprite sprite = Sprite.Create(texture, new Rect(0, 0, size, size),
            new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
            new Vector4(r + 1f, r + 1f, r + 1f, r + 1f));
        sprite.name = name;
        return sprite;
    }

    public static Sprite CircleSprite(string name, int size = 64)
    {
        return RoundedRect(name, size, size * 0.5f - 1f);
    }

    public static RectTransform Rect(Transform parent, string name,
                                     Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
                                     Vector2 anchoredPos, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = new Vector2(
            Mathf.Round(anchoredPos.x * LayoutScale),
            Mathf.Round(anchoredPos.y * LayoutScale));
        rect.sizeDelta = new Vector2(
            Mathf.Round(size.x * LayoutScale),
            Mathf.Round(size.y * LayoutScale));
        return rect;
    }

    public static Image MakeImage(Transform parent, string name, Sprite sprite, Color color,
                                  Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
                                  Vector2 anchoredPos, Vector2 size, bool raycast = false,
                                  bool sliced = true)
    {
        RectTransform rect = Rect(parent, name, anchorMin, anchorMax, pivot, anchoredPos, size);
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.type = sprite != null && sliced ? Image.Type.Sliced : Image.Type.Simple;
        image.raycastTarget = raycast;
        return image;
    }

    public static RawImage MakeRawImage(Transform parent, string name, Texture texture, Color color,
                                        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
                                        Vector2 anchoredPos, Vector2 size)
    {
        RectTransform rect = Rect(parent, name, anchorMin, anchorMax, pivot, anchoredPos, size);
        RawImage image = rect.gameObject.AddComponent<RawImage>();
        image.texture = texture;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    public static Text MakeText(Transform parent, string name, string content, int fontSize,
                                Color color, TextAnchor anchor, Font font,
                                Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
                                Vector2 anchoredPos, Vector2 size, bool bold = false)
    {
        RectTransform rect = Rect(parent, name, anchorMin, anchorMax, pivot, anchoredPos, size);
        Text text = rect.gameObject.AddComponent<Text>();
        text.font = font != null ? font : GetChineseFont(fontSize);
        text.fontSize = Mathf.Max(8, Mathf.RoundToInt(fontSize * LayoutScale * FontScale));
        text.alignment = anchor;
        text.color = color;
        text.text = content;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        if (bold)
        {
            text.fontStyle = FontStyle.Bold;
        }
        return text;
    }

    public static Text MakeIcon(Transform parent, string name, int codepoint, int fontSize,
                                Color color, Font iconFont,
                                Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
                                Vector2 anchoredPos, Vector2 size)
    {
        Text text = MakeText(parent, name, char.ConvertFromUtf32(codepoint), fontSize, color,
            TextAnchor.MiddleCenter, iconFont != null ? iconFont : GetChineseFont(fontSize),
            anchorMin, anchorMax, pivot, anchoredPos, size);
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        return text;
    }

    public static Button MakeButton(Transform parent, string name, Sprite sprite, Color normalColor,
                                    Color highlightedColor, Color pressedColor,
                                    Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
                                    Vector2 anchoredPos, Vector2 size,
                                    string label, int glyph, Font uiFont, Font iconFont,
                                    int fontSize, Color labelColor, Color iconColor,
                                    Action onClick,
                                    out Text labelText, out Text iconText,
                                    float iconLeft = 16f)
    {
        Image image = MakeImage(parent, name, sprite, Color.white,
            anchorMin, anchorMax, pivot, anchoredPos, size, true, true);

        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.normalColor = normalColor;
        colors.highlightedColor = highlightedColor;
        colors.pressedColor = pressedColor;
        colors.selectedColor = normalColor;
        colors.colorMultiplier = 1f;
        colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.35f);
        colors.fadeDuration = 0.08f;
        button.colors = colors;

        labelText = null;
        iconText = null;

        if (glyph != 0)
        {
            iconText = MakeIcon(image.transform, "Icon", glyph,
                Mathf.RoundToInt(fontSize * 1.12f), iconColor, iconFont,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(iconLeft, 0f), new Vector2(fontSize + 8f, 0f));
        }

        if (!string.IsNullOrEmpty(label))
        {
            labelText = MakeText(image.transform, "Label", label, fontSize, labelColor,
                glyph != 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, uiFont,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            RectTransform lr = labelText.rectTransform;
            lr.offsetMin = new Vector2(glyph != 0
                ? ScaleValue(iconLeft + fontSize * 1.12f * FontScale + 10f)
                : ScaleValue(8f), 0f);
            lr.offsetMax = new Vector2(ScaleValue(-8f), 0f);
            labelText.horizontalOverflow = HorizontalWrapMode.Overflow;
            labelText.verticalOverflow = VerticalWrapMode.Overflow;
        }

        if (onClick != null)
        {
            button.onClick.AddListener(() => onClick());
        }

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.RegisterButtonClick(button);
        }

        return button;
    }

    private static Sprite sliderPillSprite;
    private static Sprite sliderCircleSprite;

    /// <summary>统一的电视音量条：细轨道 + 暖色填充 + 白色圆形滑块，点击区域覆盖整行。</summary>
    public static Slider CreateVolumeSlider(Transform parent, string name,
                                            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
                                            Vector2 anchoredPos, Vector2 size, Color accentColor,
                                            Color? trackColor = null, Color? knobColor = null)
    {
        Color trackCol = trackColor ?? new Color(1f, 1f, 1f, 0.18f);
        Color knobCol = knobColor ?? new Color(1f, 0.98f, 0.94f, 1f);
        if (sliderPillSprite == null)
        {
            sliderPillSprite = RoundedRect("TVSliderPill", 32, 16f);
            sliderCircleSprite = CircleSprite("TVSliderKnob", 64);
        }

        RectTransform root = Rect(parent, name, anchorMin, anchorMax, pivot, anchoredPos, size);
        float height = Mathf.Max(10f, root.sizeDelta.y);
        float trackHeight = Mathf.Max(4f, Mathf.Round(height * 0.30f));
        float handleDiameter = Mathf.Clamp(Mathf.Round(height * 0.88f), 12f, 18f);
        float pad = handleDiameter * 0.5f;

        Image hit = MakeImage(root, "HitArea", null, new Color(0f, 0f, 0f, 0f),
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, true, false);
        hit.rectTransform.offsetMin = Vector2.zero;
        hit.rectTransform.offsetMax = Vector2.zero;

        Image track = MakeImage(root, "Track", sliderPillSprite, trackCol,
            new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, true, false);
        track.type = Image.Type.Simple;
        track.rectTransform.offsetMin = new Vector2(0f, -trackHeight * 0.5f);
        track.rectTransform.offsetMax = new Vector2(0f, trackHeight * 0.5f);

        float yInset = (height - trackHeight) * 0.5f;
        RectTransform fillArea = Rect(root, "Fill Area",
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        fillArea.offsetMin = new Vector2(0f, yInset);
        fillArea.offsetMax = new Vector2(0f, -yInset);

        Image fill = MakeImage(fillArea, "Fill", sliderPillSprite, accentColor,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, false, false);
        fill.type = Image.Type.Simple;
        fill.rectTransform.offsetMin = Vector2.zero;
        fill.rectTransform.offsetMax = Vector2.zero;

        RectTransform handleArea = Rect(root, "Handle Slide Area",
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        handleArea.offsetMin = new Vector2(pad, 0f);
        handleArea.offsetMax = new Vector2(-pad, 0f);

        Image handle = MakeImage(handleArea, "Handle", sliderCircleSprite,
            knobCol, new Vector2(0f, 0f), new Vector2(0f, 1f),
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, true, false);
        handle.type = Image.Type.Simple;
        handle.rectTransform.sizeDelta = new Vector2(handleDiameter, 0f);
        Shadow shadow = handle.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.38f);
        shadow.effectDistance = new Vector2(0f, -1.5f);

        Image dot = MakeImage(handle.transform, "Dot", sliderCircleSprite, accentColor,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, false, false);
        dot.type = Image.Type.Simple;
        float inset = Mathf.Round(handleDiameter * 0.32f);
        dot.rectTransform.offsetMin = new Vector2(inset, inset);
        dot.rectTransform.offsetMax = new Vector2(-inset, -inset);

        Slider slider = root.gameObject.AddComponent<Slider>();
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.interactable = true;
        return slider;
    }

    public static Color Hex(string hex)
    {
        Color color;
        return ColorUtility.TryParseHtmlString(hex, out color) ? color : Color.magenta;
    }

    public static void AddShadow(Graphic graphic, float y = -6f, float alpha = 0.28f)
    {
        if (graphic == null)
        {
            return;
        }
        Shadow shadow = graphic.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, alpha);
        shadow.effectDistance = new Vector2(0f, ScaleValue(y));
    }
}
