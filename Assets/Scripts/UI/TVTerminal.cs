using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using GLTFast;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// HAKONIWA 云上箱庭统一面板（浅色极简风格，运行时构建 uGUI）。
/// 实体电视屏幕负责显示“今日频道”画面；点击电视或 HUD 按钮打开同一套面板：
/// 首页 / 模型 / 动作 / 音乐 / 图库 / 关于 / 设置。
/// 个人单机版：无登录与数据库；音乐 / 环境音 / 动作 / 画质 / 模型选择与姿态等设置
/// 使用 PlayerPrefs 保存在本机，图库照片保存在本机 Photos 文件夹。
/// 小屏（手机竖屏或窄窗口）下会按宽度重新计算布局缩放，并在屏幕尺寸变化时重建界面。
/// </summary>
public class TVTerminal : MonoBehaviour
{
    [Header("资源引用")]
    [SerializeField] private Font uiFont;
    [SerializeField] private Font iconFont;
    [SerializeField] private Sprite glassPillSprite;
    [SerializeField] private Sprite glassCircleSprite;
    [SerializeField] private Sprite glassPanelSprite;
    [SerializeField] private Renderer screenRenderer;
    [SerializeField] private Light tvLight;

    // ------------------------------------------------------------------
    // 常量
    // ------------------------------------------------------------------

    private const int PageHome = 0;
    private const int PageWeather = 1;
    private const int PageModel = 2;
    private const int PageAction = 3;
    private const int PageMusic = 4;
    private const int PageGallery = 5;
    private const int PageAbout = 6;
    private const int PageSettings = 7;
    private const int PageCount = 8;

    private const int GlyphTv = 0xE333;
    private const int GlyphClose = 0xE5CD;
    private const int GlyphHome = 0xE88A;
    private const int GlyphBook = 0xE85D;
    private const int GlyphSun = 0xE430;
    private const int GlyphCloud = 0xE2BD;
    private const int GlyphSnow = 0xEB3B;
    private const int GlyphRain = 0xE798;
    private const int GlyphMusic = 0xE405;
    private const int GlyphPerson = 0xE7FD;
    private const int GlyphProfile = 0xE853;
    private const int GlyphAction = 0xE8B9;
    private const int GlyphCamera = 0xE412;
    private const int GlyphPlay = 0xE037;
    private const int GlyphPause = 0xE034;
    private const int GlyphPrev = 0xE045;
    private const int GlyphNext = 0xE044;
    private const int GlyphVolume = 0xE050;
    private const int GlyphMute = 0xE04F;
    private const int GlyphRefresh = 0xE5D5;
    private const int GlyphFolder = 0xE2C8;
    private const int GlyphEdit = 0xE3C9;
    private const int GlyphDelete = 0xE872;
    private const int GlyphAdd = 0xE145;
    private const int GlyphChevron = 0xE5CC;
    private const int GlyphClock = 0xE8B5;
    private const int GlyphRotate = 0xE41A;
    private const int GlyphZoomIn = 0xE8FF;
    private const int GlyphZoomOut = 0xE900;
    private const int GlyphCheck = 0xE5CA;
    private const int GlyphSettings = 0xE8B8;

    private static readonly string[] NavLabels = { "首页", "天气", "模型", "动作", "音乐", "图库", "关于", "设置" };
    private static readonly int[] NavGlyphs = { GlyphHome, GlyphSun, GlyphPerson, GlyphAction, GlyphMusic, GlyphCamera, GlyphProfile, GlyphSettings };
    private static readonly string[] WeatherDemoLabels = { "晴", "细雨", "雪", "多云", "雾" };

    private const string ModelSelectedPrefKey = "Hakoniwa.Model.Selected";
    private const string RepoUrl = "https://github.com/NoIX-09/Hakoniwa";
    private const string BlogUrl = "https://noix09.com/zh-CN/blog/hakoniwa/";
    private const string WorksUrl = "https://noix09.com/zh-CN/works/hakoniwa/";

    private static readonly WeatherKind[] WeatherCycle =
    {
        WeatherKind.Clear, WeatherKind.Drizzle, WeatherKind.Snow, WeatherKind.Cloudy, WeatherKind.Fog
    };
    private static readonly string[] WeatherNames = { "晴", "细雨", "雪", "多云", "雾" };
    private static readonly string[] QuickPhrases =
    {
        "今天天气很好", "在沙发上发了会儿呆", "听着音乐很放松"
    };
    private static readonly string[] ModelExtensions = { ".glb", ".gltf", ".vrm" };
    private static readonly string[] PreferredModelNames = { "avatar", "player", "character" };

    // ------------------------------------------------------------------
    // 颜色（浅色极简）
    // ------------------------------------------------------------------

    private Color CBg => TVUiKit.Hex("#FBF8F2");
    private Color CCard => new Color(1f, 1f, 1f, 0.001f);
    private Color CCardHi => new Color(1f, 1f, 1f, 0.09f);
    private Color CCardPr => new Color(1f, 1f, 1f, 0.15f);
    private Color CInk => TVUiKit.Hex("#332C25");
    private Color CSub => TVUiKit.Hex("#6F665A");
    private Color CFaint => TVUiKit.Hex("#948878");
    private Color CAccent => TVUiKit.Hex("#C68F66");
    private Color CAccentHi => TVUiKit.Hex("#D39E78");
    private Color CAccentPr => TVUiKit.Hex("#B27C55");
    private Color CAccentDeep => TVUiKit.Hex("#8F5E3F");
    private Color CAccentSoft => new Color(1f, 1f, 1f, 0.001f);
    private Color CAccentSoftHi => new Color(1f, 1f, 1f, 0.08f);
    private Color CAccentSoftPr => new Color(1f, 1f, 1f, 0.14f);
    private Color CDanger => TVUiKit.Hex("#A95B4D");
    private Color CGreen => TVUiKit.Hex("#5F7A5A");
    private Color CLine => new Color(0.20f, 0.16f, 0.12f, 0.10f);
    private Color CWhiteInk => TVUiKit.Hex("#8F5E3F");

    private Font chineseFont;
    private Font glyphFont;
    private Sprite panelSprite;
    private Sprite cardSprite;
    private Sprite pillSprite;
    private Sprite circleSprite;

    // ------------------------------------------------------------------
    // 状态
    // ------------------------------------------------------------------

    private bool isOpen;
    private bool uiBuilt;
    private bool loadingModel;
    private bool capturing;
    private RectTransform screenshotToast;
    private CanvasGroup screenshotToastGroup;
    private Coroutine screenshotToastRoutine;
    private int currentPage = PageHome;
    private GameObject modalCanvasGo;
    private RectTransform panelRect;
    private RawImage backdropRaw;
    private Material glassMaterial;
    private RenderTexture glassRT;
    private Camera glassCamera;
    private Image backdropFrost;
    private float backdropTimer;
    private GameObject photoPreviewRoot;
    private RawImage photoPreviewImage;
    private Text photoPreviewCaption;
    private string previewPhotoPath;
    private Texture2D previewTexture;
    private Image navIndicator;
    private readonly Button[] navButtons = new Button[PageCount];
    private readonly Text[] navLabels = new Text[PageCount];
    private readonly Text[] navIcons = new Text[PageCount];
    private readonly GameObject[] pages = new GameObject[PageCount];

    private CharacterModelSlot modelSlot;
    private CharacterAnimationDriver animationDriver;
    private AudioManager audioManager;
    private bool audioSubscribed;
    private bool autoModelTried;
    private bool autoPlayTried;
    private GameObject hudCanvas;

    private float ambientRefreshTimer;
    private float pageRefreshTimer;

    // 首页
    private Text homeGreeting;
    private Text homeSub;
    private Text homeClock;
    private Text homeDate;
    private Text homeWeatherIcon;
    private Text homeWeather;
    private Text homeWeatherSub;
    private Text homeInfoMusic;
    private Text homeInfoModel;
    private Text homeInfoGallery;
    private bool tvPowerOn = true;

    // 模型
    private Transform modelListContent;
    private Text modelCurrentText;
    private Text modelStatus;
    private readonly List<GameObject> modelRows = new List<GameObject>();
    private readonly List<Image> modelRowImages = new List<Image>();
    private readonly List<Text> modelRowNames = new List<Text>();
    private List<ModelEntry> modelEntries = new List<ModelEntry>();
    private Text modelHeightText;

    private class ModelEntry
    {
        public string displayName;
        public string sourceLabel;
        public string filePath;
        public GameObject prefab;
    }

    // 动作
    private readonly Button[] actionButtons = new Button[7];
    private readonly Text[] actionButtonLabels = new Text[7];
    private readonly Button[] randomButtons = new Button[6];
    private readonly Text[] randomButtonLabels = new Text[6];
    private readonly Button[] triggerButtons = new Button[5];
    private readonly Text[] triggerButtonLabels = new Text[5];

    // 音乐
    private Text musicNowPlaying;
    private Text musicState;
    private Button musicPlayButton;
    private Text musicPlayIcon;
    private Button musicMuteButton;
    private Text musicMuteLabel;
    private Slider musicSlider;
    private Slider ambientSlider;
    private Text musicPlaylistSummary;
    private readonly Button[] playModeButtons = new Button[4];
    private readonly Text[] playModeLabels = new Text[4];
    private bool suppressSlider;
    private Transform musicListContent;
    private readonly List<GameObject> musicRows = new List<GameObject>();
    private readonly List<Image> musicRowImages = new List<Image>();

    // 天气与时间
    private Text weatherCityTitle;
    private Text weatherCoordText;
    private Text weatherConditionText;
    private Text weatherTempText;
    private Text weatherSourceText;
    private Text weatherStatusText;
    private Text weatherTimeText;
    private Text weatherModeDesc;
    private readonly Button[] timeModeButtons = new Button[3];
    private readonly Text[] timeModeLabels = new Text[3];
    private readonly Button[] weatherDemoButtons = new Button[5];
    private readonly Text[] weatherDemoLabels = new Text[5];
    private Button weatherLiveButton;
    private Text weatherLiveLabel;
    private readonly List<Image> cityRowImages = new List<Image>();
    private readonly List<Text> cityRowNames = new List<Text>();

    // 设置
    private readonly Button[,] qualityButtons = new Button[3, 3];
    private readonly Text[,] qualityButtonLabels = new Text[3, 3];
    private readonly Text[] qualityDescriptions = new Text[3];

    // 图库
    private string photosDir;
    private Transform galleryGrid;
    private Text galleryCountText;
    private Text galleryEmptyText;
    private Text galleryStatusText;
    private readonly List<PhotoEntry> galleryPhotos = new List<PhotoEntry>();
    private readonly List<GameObject> galleryCells = new List<GameObject>();

    private class PhotoEntry
    {
        public string filePath;
        public Texture2D texture;
        public DateTime modified;
    }

    // 实体电视屏幕
    private RenderTexture screenRT;
    private Material screenMat;
    private Camera screenCamera;
    private Text screenClock;
    private Text screenDate;
    private Text screenWeather;
    private Text screenNowPlaying;
    private Text screenUser;

    public bool IsOpen => isOpen;

    public void Setup(Font bodyFont, Font glyphFontAsset, Sprite pill, Sprite circle,
                      Sprite panel, Renderer tvScreenRenderer, Light tvPointLight)
    {
        uiFont = bodyFont;
        iconFont = glyphFontAsset;
        glassPillSprite = pill;
        glassCircleSprite = circle;
        glassPanelSprite = panel;
        screenRenderer = tvScreenRenderer;
        tvLight = tvPointLight;
    }

    private int lastScreenWidth;
    private int lastScreenHeight;
    private const float DesignPanelWidth = 1360f;

    private static float ComputeLayoutScale()
    {
        float sw = Mathf.Max(1, Screen.width);
        float sh = Mathf.Max(1, Screen.height);
        float scale = Mathf.Min(sh / 1080f, sw / DesignPanelWidth);
        return Mathf.Clamp(scale, 0.45f, 3f);
    }

    private void ApplyLayoutScale()
    {
        TVUiKit.LayoutScale = ComputeLayoutScale();
        TVUiKit.FontScale = Application.isMobilePlatform ? 1.24f : 1.18f;
        lastScreenWidth = Screen.width;
        lastScreenHeight = Screen.height;
    }

    private void Awake()
    {
        TVUiKit.ResetFontCache();
        ApplyLayoutScale();
        chineseFont = TVUiKit.GetChineseFont(22);
        glyphFont = iconFont != null ? iconFont : chineseFont;
        panelSprite = TVUiKit.RoundedRect("MinimalPanel", 128, 30f);
        cardSprite = TVUiKit.RoundedRect("MinimalCard", 64, 16f);
        pillSprite = TVUiKit.RoundedRect("MinimalPill", 64, 22f);
        circleSprite = TVUiKit.CircleSprite("MinimalCircle", 64);
        photosDir = Path.Combine(Application.persistentDataPath, "Photos");
    }

    private void Start()
    {
        modelSlot = FindFirstObjectByType<CharacterModelSlot>();
        animationDriver = FindFirstObjectByType<CharacterAnimationDriver>();
        audioManager = AudioManager.Instance;
        hudCanvas = GameObject.Find("Canvas");
        SubscribeAudio();
        BuildPhysicalScreen();
        SetupHudQuitButton();
        RefreshAmbientScreen();
        TryAutoLoadModel();
        VisualQualityController.Changed += OnVisualQualityChanged;
    }

    private void OnVisualQualityChanged()
    {
        if (uiBuilt && currentPage == PageSettings) RefreshSettings();
    }

    private void OnDestroy()
    {
        VisualQualityController.Changed -= OnVisualQualityChanged;
        UnsubscribeAudio();
        if (isOpen) GameInput.ModalUiOpen = false;
        ReleaseGalleryTextures();
        if (screenshotToast != null) Destroy(screenshotToast.root.gameObject);
        if (glassCamera != null) Destroy(glassCamera.gameObject);
        if (glassRT != null)
        {
            glassRT.Release();
            Destroy(glassRT);
        }
        if (glassMaterial != null) Destroy(glassMaterial);
        if (previewTexture != null)
        {
            Destroy(previewTexture);
            previewTexture = null;
        }
        if (screenRenderer != null && screenMat != null && screenRenderer.material == screenMat)
        {
            Destroy(screenMat);
        }
        if (screenRT != null)
        {
            if (screenCamera != null) screenCamera.targetTexture = null;
            screenRT.Release();
            Destroy(screenRT);
        }
    }

    // ------------------------------------------------------------------
    // 打开 / 关闭 / 页面切换
    // ------------------------------------------------------------------

    public void Open() { OpenPage(PageHome); }
    public void OpenHome() { OpenPage(PageHome); }
    public void OpenWeather() { OpenPage(PageWeather); }
    public void OpenModels() { OpenPage(PageModel); }
    public void OpenActions() { OpenPage(PageAction); }
    public void OpenMusic() { OpenPage(PageMusic); }
    public void OpenGallery() { OpenPage(PageGallery); }
    public void OpenSettings() { OpenPage(PageSettings); }

    /// <summary>退出游戏（编辑器内则停止播放模式）。</summary>
    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    /// <summary>在 HUD 右上角首页键右侧放置退出按钮，并把原有顶部按钮整体左移让位。</summary>
    private void SetupHudQuitButton()
    {
#if UNITY_WEBGL
        // 网页版无法关闭标签页，不显示退出按钮。
        if (Application.isEditor) return;
        return;
#else
        Transform back = null;
        GameObject hud = hudCanvas != null ? hudCanvas : GameObject.Find("Canvas");
        if (hud != null)
        {
            Transform found = hud.transform.Find("BackButton");
            if (found != null) back = found;
        }
        if (back == null || back.parent == null || back.parent.Find("QuitButton") != null) return;

        string[] shiftNames = { "BackButton", "ViewButton", "ActionButton", "ModelButton", "MusicButton", "GalleryButton" };
        for (int i = 0; i < shiftNames.Length; i++)
        {
            Transform t = back.parent.Find(shiftNames[i]);
            if (t == null) continue;
            RectTransform rt = t as RectTransform;
            if (rt != null) rt.anchoredPosition += new Vector2(-48f, 0f);
        }

        GameObject go = new GameObject("QuitButton", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(back.parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(1f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = new Vector2(-24f, -16f);
        rect.sizeDelta = new Vector2(40f, 40f);

        Image image = go.GetComponent<Image>();
        image.sprite = glassCircleSprite;
        image.type = Image.Type.Simple;
        image.color = Color.white;
        image.raycastTarget = true;

        Shadow shadow = go.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.22f);
        shadow.effectDistance = new Vector2(0f, -4f);

        Button button = go.GetComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.normalColor = new Color(0.94f, 0.94f, 0.94f, 1f);
        colors.highlightedColor = Color.white;
        colors.pressedColor = new Color(0.76f, 0.8f, 0.86f, 1f);
        button.colors = colors;
        button.onClick.AddListener(QuitGame);
        if (AudioManager.Instance != null) AudioManager.Instance.RegisterButtonClick(button);

        GameObject iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Text), typeof(IconGlyph));
        iconGo.transform.SetParent(go.transform, false);
        Text icon = iconGo.GetComponent<Text>();
        icon.font = glyphFont != null ? glyphFont : chineseFont;
        icon.fontSize = 18;
        icon.alignment = TextAnchor.MiddleCenter;
        icon.color = new Color(1f, 1f, 1f, 0.94f);
        icon.text = char.ConvertFromUtf32(0xE8AC);
        icon.raycastTarget = false;
        icon.horizontalOverflow = HorizontalWrapMode.Overflow;
        icon.verticalOverflow = VerticalWrapMode.Overflow;
        RectTransform iconRect = iconGo.GetComponent<RectTransform>();
        iconRect.anchorMin = Vector2.zero;
        iconRect.anchorMax = Vector2.one;
        iconRect.offsetMin = Vector2.zero;
        iconRect.offsetMax = Vector2.zero;
#endif
    }

    /// <summary>电视本体功能：开关电视，不再承担面板。</summary>
    public void ToggleTvPower()
    {
        tvPowerOn = !tvPowerOn;
        if (screenRenderer != null) screenRenderer.enabled = tvPowerOn;
        if (tvLight != null) tvLight.enabled = tvPowerOn;
        Debug.Log("[TV] " + (tvPowerOn ? "打开电视" : "关闭电视"));
    }

    public void OpenPage(int page)
    {
        if (capturing) return;
        if (uiBuilt && (Screen.width != lastScreenWidth || Screen.height != lastScreenHeight))
        {
            RebuildOverlayUI();
        }
        if (!uiBuilt) BuildOverlayUI();
        isOpen = true;
        GameInput.ModalUiOpen = true;
        modalCanvasGo.SetActive(true);
        if (glassCamera != null) glassCamera.enabled = true;
        SyncGlassCamera();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        if (audioManager == null)
        {
            audioManager = AudioManager.Instance;
            SubscribeAudio();
        }
        ShowPage(page);
        Debug.Log("[IslandPanel] 打开面板：page=" + page);
    }

    public void Close()
    {
        if (!isOpen) return;
        HidePhotoPreview();
        isOpen = false;
        GameInput.ModalUiOpen = false;
        if (glassCamera != null) glassCamera.enabled = false;
        if (modalCanvasGo != null) modalCanvasGo.SetActive(false);
        FirstPersonController fp = FindFirstObjectByType<FirstPersonController>();
        if (fp != null && fp.enabled)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        Debug.Log("[IslandPanel] 关闭面板");
    }

    private void ShowPage(int page)
    {
        currentPage = Mathf.Clamp(page, 0, PageCount - 1);
        for (int i = 0; i < PageCount; i++)
        {
            if (pages[i] != null) pages[i].SetActive(i == currentPage);
        }
        UpdateNavIndicator();
        RefreshPage(currentPage);
    }

    private void RefreshPage(int page)
    {
        switch (page)
        {
            case PageHome: RefreshHome(); break;
            case PageWeather: RefreshWeatherPage(); break;
            case PageModel: RefreshModelList(); break;
            case PageAction: RefreshActions(); break;
            case PageMusic: RefreshMusic(); break;
            case PageGallery: RefreshGallery(); break;
            case PageAbout: break;
            case PageSettings: RefreshSettings(); break;
        }
    }

    private void Update()
    {
        if (!autoPlayTried && audioManager == null)
        {
            audioManager = AudioManager.Instance;
            SubscribeAudio();
        }
        if (!autoPlayTried && audioManager != null)
        {
            if (audioManager.Tracks.Count == 0) audioManager.RefreshLibrary();
            if (audioManager.Tracks.Count > 0)
            {
                autoPlayTried = true;
                if (!audioManager.IsPlaying) audioManager.Play();
            }
        }

        if (!autoModelTried && modelSlot == null) modelSlot = FindFirstObjectByType<CharacterModelSlot>();

        ambientRefreshTimer -= Time.unscaledDeltaTime;
        if (ambientRefreshTimer <= 0f)
        {
            ambientRefreshTimer = 0.5f;
            RefreshAmbientScreen();
        }

        if (GameInput.PhotoPressed && !capturing)
        {
            HidePhotoPreview();
            CapturePhoto();
        }

        if (!isOpen) return;

        if (Screen.width != lastScreenWidth || Screen.height != lastScreenHeight)
        {
            RebuildOverlayUI();
            return;
        }

        SyncGlassCamera();
        backdropTimer -= Time.unscaledDeltaTime;
        if (backdropTimer <= 0f)
        {
            backdropTimer = 1.5f;
            UpdateBackdrop(false);
        }

        pageRefreshTimer -= Time.unscaledDeltaTime;
        if (pageRefreshTimer <= 0f)
        {
            pageRefreshTimer = 1f;
            if (currentPage == PageHome) RefreshHome();
            else if (currentPage == PageWeather) RefreshWeatherPage();
            else if (currentPage == PageAction) RefreshActions();
        }

#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            if (photoPreviewRoot != null && photoPreviewRoot.activeSelf)
            {
                HidePhotoPreview();
            }
            else
            {
                Close();
            }
        }
#endif
    }

    // ------------------------------------------------------------------
    // 基础控件（浅色极简）
    // ------------------------------------------------------------------

    private Text Label(Transform parent, string name, string text, int fontSize, Color color,
                       TextAnchor anchor, Vector2 pos, Vector2 size, bool bold = false)
    {
        return TVUiKit.MakeText(parent, name, text, fontSize, color, anchor, chineseFont,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), pos, size, bold);
    }

    private RectTransform Card(Transform parent, string name, Vector2 pos, Vector2 size, Color? color = null)
    {
        RectTransform card = TVUiKit.Rect(parent, name,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), pos, size);
        Image bg = card.gameObject.AddComponent<Image>();
        bg.sprite = cardSprite;
        bg.type = Image.Type.Sliced;
        bg.color = color ?? CCard;
        bg.raycastTarget = false;
        return card;
    }

    private Image Hairline(Transform parent, Vector2 pos, float width)
    {
        return TVUiKit.MakeImage(parent, "Line", null, CLine,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            pos, new Vector2(width, 1f), false, false);
    }

    private Button LightButton(Transform parent, string name, string label, int glyph,
                               Vector2 pos, Vector2 size, Action onClick,
                               out Text labelText, out Text iconText,
                               int fontSize = 15, int style = 0, float iconLeft = 14f)
    {
        Color normal, hi, pr, labelCol, iconCol;
        switch (style)
        {
            case 1: // 强调文字按钮
                normal = new Color(1f, 1f, 1f, 0.001f); hi = new Color(1f, 1f, 1f, 0.09f);
                pr = new Color(1f, 1f, 1f, 0.15f);
                labelCol = CAccentDeep; iconCol = CAccentDeep; break;
            case 2: // 次要文字按钮
                normal = new Color(1f, 1f, 1f, 0.001f); hi = CCardHi; pr = CCardPr;
                labelCol = CSub; iconCol = CSub; break;
            case 3: // 选中
                normal = new Color(1f, 1f, 1f, 0.001f); hi = new Color(1f, 1f, 1f, 0.08f);
                pr = new Color(1f, 1f, 1f, 0.14f);
                labelCol = CAccentDeep; iconCol = CAccentDeep; break;
            case 4: // 危险幽灵
                normal = new Color(1f, 1f, 1f, 0.001f); hi = new Color(0.86f, 0.62f, 0.56f, 0.12f);
                pr = new Color(0.82f, 0.56f, 0.5f, 0.2f);
                labelCol = CDanger; iconCol = CDanger; break;
            case 5: // 分段选中（暖色胶囊底）
                normal = new Color(0.78f, 0.56f, 0.40f, 0.26f); hi = new Color(0.78f, 0.56f, 0.40f, 0.34f);
                pr = new Color(0.78f, 0.56f, 0.40f, 0.42f);
                labelCol = CAccentDeep; iconCol = CAccentDeep; break;
            default: // 卡片按钮
                normal = CCard; hi = CCardHi; pr = CCardPr;
                labelCol = CInk; iconCol = CSub; break;
        }
        return TVUiKit.MakeButton(parent, name, pillSprite, normal, hi, pr,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            pos, size, label, glyph, chineseFont, glyphFont, fontSize,
            labelCol, iconCol, onClick, out labelText, out iconText, iconLeft);
    }

    private void SetButtonStyle(Button button, Text label, Text icon, int style)
    {
        if (button == null) return;
        Color normal, hi, pr, labelCol, iconCol;
        switch (style)
        {
            case 1:
                normal = new Color(1f, 1f, 1f, 0.001f); hi = new Color(1f, 1f, 1f, 0.09f);
                pr = new Color(1f, 1f, 1f, 0.15f);
                labelCol = CAccentDeep; iconCol = CAccentDeep; break;
            case 2:
                normal = new Color(1f, 1f, 1f, 0.001f); hi = CCardHi; pr = CCardPr;
                labelCol = CSub; iconCol = CSub; break;
            case 3:
                normal = new Color(1f, 1f, 1f, 0.001f); hi = new Color(1f, 1f, 1f, 0.08f);
                pr = new Color(1f, 1f, 1f, 0.14f);
                labelCol = CAccentDeep; iconCol = CAccentDeep; break;
            case 4:
                normal = new Color(1f, 1f, 1f, 0.001f); hi = new Color(0.86f, 0.62f, 0.56f, 0.12f);
                pr = new Color(0.82f, 0.56f, 0.5f, 0.2f);
                labelCol = CDanger; iconCol = CDanger; break;
            case 5:
                normal = new Color(0.78f, 0.56f, 0.40f, 0.26f); hi = new Color(0.78f, 0.56f, 0.40f, 0.34f);
                pr = new Color(0.78f, 0.56f, 0.40f, 0.42f);
                labelCol = CAccentDeep; iconCol = CAccentDeep; break;
            default:
                normal = CCard; hi = CCardHi; pr = CCardPr;
                labelCol = CInk; iconCol = CSub; break;
        }
        ColorBlock colors = button.colors;
        colors.normalColor = normal;
        colors.highlightedColor = hi;
        colors.pressedColor = pr;
        colors.selectedColor = normal;
        colors.disabledColor = new Color(0.82f, 0.79f, 0.74f, 0.45f);
        button.colors = colors;
        if (label != null) label.color = labelCol;
        if (icon != null) icon.color = iconCol;
    }

    private RectTransform PageRoot(Transform content, string name)
    {
        RectTransform page = TVUiKit.Rect(content, name,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        page.offsetMin = Vector2.zero;
        page.offsetMax = Vector2.zero;
        return page;
    }

    private void BuildPageHeading(Transform page, string title, string subtitle)
    {
        Label(page, "Title", title, 26, CInk, TextAnchor.MiddleLeft, new Vector2(0f, 0f), new Vector2(420f, 38f), true);
        Label(page, "Subtitle", subtitle, 13, CSub, TextAnchor.MiddleLeft, new Vector2(0f, -42f), new Vector2(760f, 22f));
    }

    private ScrollRect CreateLightScroll(Transform parent, string name, Vector2 pos, Vector2 size,
                                         out Transform content)
    {
        RectTransform root = TVUiKit.Rect(parent, name,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), pos, size);
        ScrollRect scroll = root.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 28f;

        RectTransform viewport = TVUiKit.Rect(root, "Viewport",
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        viewport.offsetMin = Vector2.zero;
        viewport.offsetMax = Vector2.zero;
        Image viewportImage = viewport.gameObject.AddComponent<Image>();
        viewportImage.color = new Color(0f, 0f, 0f, 0.001f);
        viewportImage.raycastTarget = true;
        viewport.gameObject.AddComponent<RectMask2D>();

        RectTransform contentRect = TVUiKit.Rect(viewport, "Content",
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            Vector2.zero, Vector2.zero);
        VerticalLayoutGroup layout = contentRect.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = TVUiKit.ScaleValue(2f);
        int pad = Mathf.RoundToInt(TVUiKit.ScaleValue(4f));
        layout.padding = new RectOffset(pad, pad, pad, pad);
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        ContentSizeFitter fitter = contentRect.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll.viewport = viewport;
        scroll.content = contentRect;
        content = contentRect;
        return scroll;
    }

    // ------------------------------------------------------------------
    // 面板总装
    // ------------------------------------------------------------------

    private void DestroyGlassBackdrop()
    {
        if (glassCamera != null)
        {
            Destroy(glassCamera.gameObject);
            glassCamera = null;
        }
        if (glassRT != null)
        {
            glassRT.Release();
            Destroy(glassRT);
            glassRT = null;
        }
        if (glassMaterial != null)
        {
            Destroy(glassMaterial);
            glassMaterial = null;
        }
    }

    private void RebuildOverlayUI()
    {
        int page = currentPage;
        HidePhotoPreview();
        if (screenshotToast != null)
        {
            Destroy(screenshotToast.root.gameObject);
            screenshotToast = null;
            screenshotToastGroup = null;
            screenshotToastRoutine = null;
        }
        for (int i = 0; i < pages.Length; i++) pages[i] = null;
        for (int i = 0; i < navButtons.Length; i++)
        {
            navButtons[i] = null;
            navLabels[i] = null;
            navIcons[i] = null;
        }
        if (modalCanvasGo != null)
        {
            Destroy(modalCanvasGo);
            modalCanvasGo = null;
        }
        DestroyGlassBackdrop();
        uiBuilt = false;
        ApplyLayoutScale();
        BuildOverlayUI();
        isOpen = true;
        GameInput.ModalUiOpen = true;
        modalCanvasGo.SetActive(true);
        if (glassCamera != null) glassCamera.enabled = true;
        SyncGlassCamera();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        ShowPage(page);
    }

    private void BuildOverlayUI()
    {
        ApplyLayoutScale();
        uiBuilt = true;
        modalCanvasGo = new GameObject("IslandPanelCanvas", typeof(Canvas), typeof(CanvasScaler),
            typeof(GraphicRaycaster));
        Canvas canvas = modalCanvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.pixelPerfect = true;
        canvas.sortingOrder = 60;

        CanvasScaler scaler = modalCanvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        scaler.scaleFactor = 1f;

        Image dim = TVUiKit.MakeImage(modalCanvasGo.transform, "Dim", null,
            new Color(0.11f, 0.09f, 0.07f, 0.30f), Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, true, false);
        dim.rectTransform.offsetMin = Vector2.zero;
        dim.rectTransform.offsetMax = Vector2.zero;

        panelRect = TVUiKit.Rect(modalCanvasGo.transform, "Panel",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 4f), new Vector2(1320f, 760f));

        Image border = panelRect.gameObject.AddComponent<Image>();
        border.sprite = panelSprite;
        border.type = Image.Type.Sliced;
        border.color = new Color(1f, 1f, 1f, 0.16f);
        border.raycastTarget = true;
        Shadow shadow = panelRect.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0.12f, 0.09f, 0.06f, 0.20f);
        shadow.effectDistance = new Vector2(0f, TVUiKit.ScaleValue(-12f));

        float inset = Mathf.Max(1f, TVUiKit.ScaleValue(1.2f));

        // 真实磨砂玻璃：低分辨率场景相机 + 圆角模糊着色器 + 很淡的底色
        CreateGlassBackdrop(inset);
        backdropRaw = TVUiKit.MakeRawImage(panelRect, "Backdrop", glassRT, Color.white,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        backdropRaw.rectTransform.offsetMin = new Vector2(inset, inset);
        backdropRaw.rectTransform.offsetMax = new Vector2(-inset, -inset);
        backdropRaw.material = glassMaterial;

        backdropFrost = TVUiKit.MakeImage(panelRect, "Frost", panelSprite, new Color(1f, 1f, 1f, 0.04f),
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, false, true);
        backdropFrost.rectTransform.offsetMin = new Vector2(inset, inset);
        backdropFrost.rectTransform.offsetMax = new Vector2(-inset, -inset);

        UpdateBackdrop(true);

        // 顶部极简标识与关闭
        Label(panelRect, "Brand", "HAKONIWA", 13, CFaint, TextAnchor.MiddleLeft,
            new Vector2(30f, -24f), new Vector2(200f, 22f), true);

        Button close = TVUiKit.MakeButton(panelRect, "CloseButton", circleSprite,
            new Color(1f, 1f, 1f, 0.001f), CCard, CCardPr,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-22f, -18f), new Vector2(36f, 36f),
            "", GlyphClose, chineseFont, glyphFont, 17, CSub, CSub, Close,
            out _, out _, 0f);
        RectTransform closeIcon = close.transform.Find("Icon") as RectTransform;
        if (closeIcon != null)
        {
            closeIcon.anchorMin = Vector2.zero;
            closeIcon.anchorMax = Vector2.one;
            closeIcon.offsetMin = Vector2.zero;
            closeIcon.offsetMax = Vector2.zero;
            closeIcon.anchoredPosition = Vector2.zero;
            Text t = closeIcon.GetComponent<Text>();
            if (t != null) t.alignment = TextAnchor.MiddleCenter;
        }

        TVUiKit.MakeImage(panelRect, "SideDivider", null, new Color(0.2f, 0.16f, 0.12f, 0.09f),
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(218f, -64f), new Vector2(1f, 680f), false, false);

        BuildSidebar();

        RectTransform content = TVUiKit.Rect(panelRect, "Content",
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(250f, -70f), new Vector2(1038f, 664f));

        pages[PageHome] = BuildHomePage(content);
        pages[PageWeather] = BuildWeatherPage(content);
        pages[PageModel] = BuildModelPage(content);
        pages[PageAction] = BuildActionPage(content);
        pages[PageMusic] = BuildMusicPage(content);
        pages[PageGallery] = BuildGalleryPage(content);
        pages[PageAbout] = BuildAboutPage(content);
        pages[PageSettings] = BuildSettingsPage(content);
        BuildPhotoPreview();

        Label(panelRect, "FooterHint",
            Application.isMobilePlatform ? "点击右上角关闭  ·  点击左侧切换页面" : "Esc 关闭  ·  点击左侧切换页面",
            12, CFaint, TextAnchor.MiddleRight, new Vector2(0f, 0f), new Vector2(0f, 0f));
        // 底部提示使用右下定位
        Text footer = panelRect.Find("FooterHint") != null ? panelRect.Find("FooterHint").GetComponent<Text>() : null;
        if (footer != null)
        {
            RectTransform fr = footer.rectTransform;
            fr.anchorMin = new Vector2(1f, 0f);
            fr.anchorMax = new Vector2(1f, 0f);
            fr.pivot = new Vector2(1f, 0f);
            fr.anchoredPosition = new Vector2(TVUiKit.ScaleValue(-26f), TVUiKit.ScaleValue(18f));
            fr.sizeDelta = new Vector2(TVUiKit.ScaleValue(300f), TVUiKit.ScaleValue(20f));
        }

        modalCanvasGo.SetActive(false);
    }

    // ------------------------------------------------------------------
    // 随时间变化的毛玻璃背景
    // ------------------------------------------------------------------

    private void CreateGlassBackdrop(float inset)
    {
        glassRT = new RenderTexture(320, 180, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        glassRT.name = "FrostedGlassSceneRT";
        glassRT.wrapMode = TextureWrapMode.Clamp;
        glassRT.filterMode = FilterMode.Bilinear;
        glassRT.useMipMap = false;
        glassRT.autoGenerateMips = false;
        glassRT.Create();

        GameObject camGo = new GameObject("FrostedGlassCamera");
        camGo.transform.SetParent(transform, false);
        glassCamera = camGo.AddComponent<Camera>();
        glassCamera.enabled = false;
        glassCamera.targetTexture = glassRT;
        glassCamera.allowHDR = false;
        glassCamera.allowMSAA = false;
        glassCamera.depth = -30;
        glassCamera.cullingMask = ~(1 << 5);
        UniversalAdditionalCameraData camData = camGo.AddComponent<UniversalAdditionalCameraData>();
        camData.renderPostProcessing = false;
        camData.renderShadows = false;
        camData.antialiasing = AntialiasingMode.None;

        Shader shader = Shader.Find("Hakoniwa/FrostedGlass");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        // 构建后材质着色器可能被裁剪，最后退回始终内置的 UI 着色器，保证面板仍能打开。
        if (shader == null) shader = Shader.Find("UI/Default");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        glassMaterial = shader != null ? new Material(shader) : null;
        if (glassMaterial != null)
        {
            glassMaterial.name = "FrostedGlassRuntime";
            if (shader.name != "Hakoniwa/FrostedGlass")
            {
                glassMaterial.color = new Color(0.96f, 0.955f, 0.94f, 1f);
            }
        }

        if (panelRect != null)
        {
            float w = Mathf.Max(1f, (panelRect.sizeDelta.x - inset * 2f));
            float h = Mathf.Max(1f, (panelRect.sizeDelta.y - inset * 2f));
            glassMaterial.SetVector("_Size", new Vector4(w, h, 0f, 0f));
            glassMaterial.SetFloat("_Radius", TVUiKit.ScaleValue(29f));
            glassMaterial.SetFloat("_Brightness", 0.04f);
        }
    }

    private void SyncGlassCamera()
    {
        if (glassCamera == null || !glassCamera.enabled) return;
        Camera main = Camera.main;
        if (main == null) main = FindFirstObjectByType<Camera>();
        if (main == null || main == glassCamera) return;
        glassCamera.transform.position = main.transform.position;
        glassCamera.transform.rotation = main.transform.rotation;
        glassCamera.fieldOfView = main.fieldOfView;
        glassCamera.nearClipPlane = main.nearClipPlane;
        glassCamera.farClipPlane = main.farClipPlane;
        glassCamera.clearFlags = main.clearFlags;
        glassCamera.backgroundColor = main.backgroundColor;
        glassCamera.aspect = 320f / 180f;
    }

    private void UpdateBackdrop(bool force)
    {
        if (glassMaterial == null) return;
        DayNightController dayNight = FindFirstObjectByType<DayNightController>();
        DateTime now = dayNight != null ? dayNight.DisplayDateTime : DateTime.Now;
        float hour = now.Hour + now.Minute / 60f;
        float night = ComputeNightWeight(hour);
        float dusk = Mathf.Exp(-Mathf.Pow((hour - 18.2f) / 2.2f, 2f));

        // 很淡很淡的时间底色：暖白 -> 微粉 -> 冷白
        Color warm = new Color(0.998f, 0.988f, 0.972f, 1f);
        Color cool = new Color(0.954f, 0.966f, 0.992f, 1f);
        Color blush = new Color(0.998f, 0.975f, 0.957f, 1f);
        Color tint = Color.Lerp(warm, cool, night);
        tint = Color.Lerp(tint, blush, dusk * 0.55f);
        float milk = Mathf.Lerp(0.44f, 0.55f, night) + dusk * 0.04f;
        tint.a = Mathf.Clamp01(milk);
        glassMaterial.SetColor("_Color", tint);
        if (backdropFrost != null)
        {
            backdropFrost.color = new Color(1f, 1f, 1f, 0.015f);
        }
    }

    private static float ComputeNightWeight(float hour)
    {
        // 0–5 夜晚 1；5–7 天亮；7–17 白天 0；17–18.5 黄昏渐暗；18.5–20.5 入夜；20.5–24 夜晚 1
        if (hour < 5f) return 1f;
        if (hour < 7f) return Mathf.Lerp(1f, 0.12f, (hour - 5f) / 2f);
        if (hour < 17f) return Mathf.Lerp(0.12f, 0f, Mathf.Clamp01((hour - 7f) / 2f));
        if (hour < 18.5f) return Mathf.Lerp(0f, 0.38f, (hour - 17f) / 1.5f);
        if (hour < 20.5f) return Mathf.Lerp(0.38f, 1f, (hour - 18.5f) / 2f);
        return 1f;
    }

    private struct SkyKey
    {
        public float hour;
        public Color top;
        public Color bottom;
        public Color glow;
    }

    private static readonly SkyKey[] SkyKeys =
    {
        new SkyKey { hour = 0f, top = TVUiKit.Hex("#ECEFF6"), bottom = TVUiKit.Hex("#F4F1F1"), glow = TVUiKit.Hex("#E2E7F2") },
        new SkyKey { hour = 5f, top = TVUiKit.Hex("#ECEFF6"), bottom = TVUiKit.Hex("#F4F1F0"), glow = TVUiKit.Hex("#E4E8F1") },
        new SkyKey { hour = 7f, top = TVUiKit.Hex("#EFF2F7"), bottom = TVUiKit.Hex("#FAF2EB"), glow = TVUiKit.Hex("#FFE9D9") },
        new SkyKey { hour = 12f, top = TVUiKit.Hex("#F1F5F9"), bottom = TVUiKit.Hex("#FBF8F1"), glow = TVUiKit.Hex("#FFF3DC") },
        new SkyKey { hour = 16f, top = TVUiKit.Hex("#F2F5F8"), bottom = TVUiKit.Hex("#FBF5EC"), glow = TVUiKit.Hex("#FFEAD2") },
        new SkyKey { hour = 18.5f, top = TVUiKit.Hex("#F0EEF5"), bottom = TVUiKit.Hex("#FAEFE8"), glow = TVUiKit.Hex("#FADBCE") },
        new SkyKey { hour = 20.5f, top = TVUiKit.Hex("#EDEFF5"), bottom = TVUiKit.Hex("#F4F1F4"), glow = TVUiKit.Hex("#E5E8F2") },
        new SkyKey { hour = 24f, top = TVUiKit.Hex("#ECEFF6"), bottom = TVUiKit.Hex("#F4F1F1"), glow = TVUiKit.Hex("#E2E7F2") }
    };

    private static void SampleSky(float hour, out Color top, out Color bottom, out Color glow)
    {
        hour = Mathf.Repeat(hour, 24f);
        for (int i = 0; i < SkyKeys.Length - 1; i++)
        {
            SkyKey a = SkyKeys[i];
            SkyKey b = SkyKeys[i + 1];
            if (hour >= a.hour && hour <= b.hour)
            {
                float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a.hour, b.hour, hour));
                top = Color.Lerp(a.top, b.top, t);
                bottom = Color.Lerp(a.bottom, b.bottom, t);
                glow = Color.Lerp(a.glow, b.glow, t);
                return;
            }
        }
        top = SkyKeys[0].top;
        bottom = SkyKeys[0].bottom;
        glow = SkyKeys[0].glow;
    }

    private static void DrawBackdropTexture(Texture2D texture, float hour, float night)
    {
        int w = texture.width;
        int h = texture.height;
        Color top, bottom, glow;
        SampleSky(hour, out top, out bottom, out glow);
        Color[] pixels = new Color[w * h];
        float glowStrength = Mathf.Exp(-Mathf.Pow((hour - 18f) / 3.5f, 2f));

        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h;
            Color baseColor = Color.Lerp(bottom, top, Mathf.SmoothStep(0.08f, 0.95f, v));
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w;
                Color c = baseColor;

                // 很淡的一团背景光色
                float dx = (u - 0.5f) * 1.8f;
                float dy = (v - 0.36f) * 2.8f;
                float halo = Mathf.Exp(-(dx * dx + dy * dy) * 2.4f);
                c = Color.Lerp(c, glow, halo * (0.20f + glowStrength * 0.22f));

                // 磨砂玻璃的柔和云雾与细颗粒
                float cloud = Mathf.Sin(u * 7.2f + v * 4.6f + 1.1f) * Mathf.Cos(u * 3.3f - v * 5.7f + 0.5f);
                float cloudMask = Mathf.Clamp01((cloud - 0.30f) * 1.2f) * Mathf.Clamp01((v - 0.22f) * 1.8f);
                c = Color.Lerp(c, new Color(1f, 0.995f, 0.985f, 1f), cloudMask * 0.22f);

                float grain = (Hash2(u * 173.3f, v * 291.7f) - 0.5f) * 0.016f;
                c.r = Mathf.Clamp01(c.r + grain);
                c.g = Mathf.Clamp01(c.g + grain);
                c.b = Mathf.Clamp01(c.b + grain);

                // 圆角
                float radius = 22f;
                float px = x + 0.5f;
                float py = y + 0.5f;
                float cdx = Mathf.Max(radius - px, px - (w - radius), 0f);
                float cdy = Mathf.Max(radius - py, py - (h - radius), 0f);
                float inside = Mathf.Clamp01(radius - Mathf.Sqrt(cdx * cdx + cdy * cdy) + 0.5f);
                c.a = inside;
                pixels[y * w + x] = c;
            }
        }

        texture.SetPixels(pixels);
        texture.Apply(false);
    }

    private static void BlendPixel(Color[] pixels, int w, int h, int x, int y, Color src, float alpha)
    {
        if (x < 0 || y < 0 || x >= w || y >= h || alpha <= 0f) return;
        int i = y * w + x;
        Color dst = pixels[i];
        pixels[i] = new Color(
            Mathf.Lerp(dst.r, src.r, Mathf.Clamp01(alpha)),
            Mathf.Lerp(dst.g, src.g, Mathf.Clamp01(alpha)),
            Mathf.Lerp(dst.b, src.b, Mathf.Clamp01(alpha)),
            dst.a);
    }

    private static float Hash2(float x, float y)
    {
        float v = Mathf.Sin(x * 12.9898f + y * 78.233f) * 43758.5453f;
        return v - Mathf.Floor(v);
    }

    private static Texture2D BuildSoftBlobTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = ((x + 0.5f) / size * 2f - 1f);
                float ny = ((y + 0.5f) / size * 2f - 1f);
                float d = Mathf.Clamp01(1f - Mathf.Sqrt(nx * nx + ny * ny));
                float a = d * d * (3f - 2f * d);
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    private void BuildSidebar()
    {
        navIndicator = TVUiKit.MakeImage(panelRect, "NavIndicator", null, CAccentDeep,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
            new Vector2(22f, -108f), new Vector2(3f, 18f), false, false);

        float y = -88f;
        for (int i = 0; i < PageCount; i++)
        {
            int page = i;
            Button button = LightButton(panelRect, "Nav" + i, NavLabels[i], NavGlyphs[i],
                new Vector2(34f, y), new Vector2(164f, 40f),
                () => ShowPage(page), out Text label, out Text icon, 16, 2, 12f);
            navButtons[i] = button;
            navLabels[i] = label;
            navIcons[i] = icon;
            y -= 46f;
        }
        UpdateNavIndicator();
    }

    private void UpdateNavIndicator()
    {
        if (navIndicator == null) return;
        navIndicator.rectTransform.anchoredPosition = new Vector2(
            TVUiKit.ScaleValue(22f), TVUiKit.ScaleValue(-88f - currentPage * 46f - 20f));
        for (int i = 0; i < PageCount; i++)
        {
            SetButtonStyle(navButtons[i], navLabels[i], navIcons[i], i == currentPage ? 3 : 2);
            if (navLabels[i] != null)
            {
                navLabels[i].fontStyle = i == currentPage ? FontStyle.Bold : FontStyle.Normal;
            }
        }
    }

    // ------------------------------------------------------------------
    // 首页
    // ------------------------------------------------------------------

    private GameObject BuildHomePage(Transform content)
    {
        RectTransform page = PageRoot(content, "HomePage");

        homeGreeting = Label(page, "Greeting", "下午好，欢迎回到 HAKONIWA 云上箱庭", 28, CInk,
            TextAnchor.MiddleLeft, new Vector2(0f, 0f), new Vector2(700f, 40f), true);
        homeSub = Label(page, "Sub", "", 13, CSub, TextAnchor.MiddleLeft,
            new Vector2(2f, -40f), new Vector2(760f, 22f));

        RectTransform hero = Card(page, "HeroCard", new Vector2(0f, -82f), new Vector2(606f, 254f));
        homeClock = Label(hero, "Clock", "19:33", 82, CInk, TextAnchor.MiddleLeft,
            new Vector2(30f, -18f), new Vector2(380f, 98f), true);
        homeDate = Label(hero, "Date", "", 15, CSub, TextAnchor.MiddleLeft,
            new Vector2(34f, -116f), new Vector2(520f, 22f));
        Hairline(hero, new Vector2(32f, -156f), 542f);
        homeWeatherIcon = TVUiKit.MakeIcon(hero, "WeatherIcon", GlyphSun, 28, CAccentDeep,
            glyphFont, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(32f, -178f), new Vector2(34f, 34f));
        homeWeather = Label(hero, "Weather", "晴  22°C", 22, CInk, TextAnchor.MiddleLeft,
            new Vector2(76f, -176f), new Vector2(240f, 32f), true);
        homeWeatherSub = Label(hero, "WeatherSub", "", 12, CFaint, TextAnchor.MiddleLeft,
            new Vector2(304f, -182f), new Vector2(260f, 24f));

        // 右侧信息
        AddHomeInfo(page, "正在播放", -82f, out homeInfoMusic);
        AddHomeInfo(page, "当前模型", -140f, out homeInfoModel);
        AddHomeInfo(page, "图库", -198f, out homeInfoGallery);

        Label(page, "QuickTitle", "快捷入口", 12, CFaint, TextAnchor.MiddleLeft,
            new Vector2(2f, -358f), new Vector2(200f, 20f));

        LightButton(page, "QuickModel", "打开模型", GlyphPerson,
            new Vector2(0f, -384f), new Vector2(168f, 42f),
            () => ShowPage(PageModel),
            out _, out _, 14, 0, 16f);
        LightButton(page, "QuickPhoto", "拍一张照片", GlyphCamera,
            new Vector2(180f, -384f), new Vector2(168f, 42f),
            () => { ShowPage(PageGallery); CapturePhoto(); },
            out _, out _, 14, 0, 16f);
        LightButton(page, "QuickMusic", "打开音乐", GlyphMusic,
            new Vector2(360f, -384f), new Vector2(168f, 42f),
            () => ShowPage(PageMusic),
            out _, out _, 14, 0, 16f);

        Label(page, "HomeHint", "电视屏幕持续播放今日频道；所有页面都在这块面板里。", 13, CFaint,
            TextAnchor.MiddleLeft, new Vector2(2f, -458f), new Vector2(760f, 22f));

        return page.gameObject;
    }

    private void AddHomeInfo(Transform parent, string label, float y, out Text value)
    {
        float x = 634f;
        Label(parent, label + "Key", label, 13, CSub, TextAnchor.MiddleLeft,
            new Vector2(x, y + 14f), new Vector2(110f, 24f));
        value = Label(parent, label + "Value", "", 16, CInk, TextAnchor.MiddleLeft,
            new Vector2(x + 96f, y + 14f), new Vector2(308f, 24f));
        value.horizontalOverflow = HorizontalWrapMode.Overflow;
        Hairline(parent, new Vector2(x, y - 22f), 404f);
    }

    private void RefreshHome()
    {
        if (homeGreeting == null) return;
        DayNightController dayNight = FindFirstObjectByType<DayNightController>();
        DateTime now = dayNight != null ? dayNight.DisplayDateTime : DateTime.Now;
        homeGreeting.text = GreetingForHour(now.Hour) + "，欢迎回到 HAKONIWA 云上箱庭";
        homeSub.text = now.ToString("yyyy年M月d日 · dddd", new System.Globalization.CultureInfo("zh-CN"));
        homeClock.text = now.ToString("HH:mm");
        homeDate.text = now.ToString("M月d日 · dddd", new System.Globalization.CultureInfo("zh-CN"));

        WeatherKind kind;
        int temp;
        GetWeatherSnapshot(out kind, out temp);
        homeWeatherIcon.text = char.ConvertFromUtf32(WeatherGlyphCodepoint(kind));
        homeWeather.text = WeatherToken(kind) + "  " + temp + "°C";

        WeatherService service = FindFirstObjectByType<WeatherService>();
        RainController rain = FindFirstObjectByType<RainController>();
        if (rain != null && rain.IsManualOverride) homeWeatherSub.text = "手动演示天气";
        else if (service != null && service.HasData)
            homeWeatherSub.text = service.CityName + " · " + (service.IsLive ? "实时 · " : "缓存 · ") + service.SourceLabel;
        else homeWeatherSub.text = "默认天气";

        AudioManager audio = audioManager != null ? audioManager : AudioManager.Instance;
        if (audio != null && audio.CurrentTrack != null)
        {
            homeInfoMusic.text = (audio.IsPlaying ? "" : "已暂停 · ") + audio.CurrentTrack.displayName;
        }
        else homeInfoMusic.text = "暂无曲目";
        if (modelSlot == null) modelSlot = FindFirstObjectByType<CharacterModelSlot>();
        homeInfoModel.text = modelSlot != null && modelSlot.HasUserModel ? modelSlot.CurrentName : "无模型";
        homeInfoGallery.text = CountPhotos() + " 张";
    }

    // ------------------------------------------------------------------
    // 天气与时间
    // ------------------------------------------------------------------

    private GameObject BuildWeatherPage(Transform content)
    {
        RectTransform page = PageRoot(content, "WeatherPage");
        BuildPageHeading(page, "天气与时间", "选择城市获取实时天气；也可以切换时间与手动演示天气。");

        RectTransform cityCard = Card(page, "CityCard", new Vector2(0f, -84f), new Vector2(378f, 540f));
        Label(cityCard, "CityHeader", "城市", 12, CFaint, TextAnchor.MiddleLeft,
            new Vector2(18f, -14f), new Vector2(200f, 20f));
        Transform cityContent;
        CreateLightScroll(cityCard, "CityScroll", new Vector2(8f, -40f), new Vector2(362f, 492f), out cityContent);
        cityRowImages.Clear();
        cityRowNames.Clear();
        for (int i = 0; i < WeatherService.Cities.Length; i++)
        {
            int index = i;
            GameObject row = new GameObject("CityRow", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            row.transform.SetParent(cityContent, false);
            LayoutElement le = row.GetComponent<LayoutElement>();
            le.preferredHeight = TVUiKit.ScaleValue(44f);
            le.minHeight = TVUiKit.ScaleValue(44f);

            Image image = row.GetComponent<Image>();
            image.sprite = cardSprite;
            image.type = Image.Type.Sliced;
            image.color = new Color(1f, 1f, 1f, 0.001f);
            image.raycastTarget = true;

            Button button = row.GetComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 1f, 1f, 0.09f);
            colors.pressedColor = new Color(1f, 1f, 1f, 0.15f);
            colors.selectedColor = Color.white;
            button.colors = colors;
            button.onClick.AddListener(() => SelectWeatherCity(index));
            if (AudioManager.Instance != null) AudioManager.Instance.RegisterButtonClick(button);

            Label(row.transform, "Name", WeatherService.Cities[i].name, 15, CInk, TextAnchor.MiddleLeft,
                new Vector2(16f, -11f), new Vector2(220f, 22f));
            Text coordLabel = Label(row.transform, "Coord",
                WeatherService.Cities[i].latitude.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "°  " +
                WeatherService.Cities[i].longitude.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "°",
                11, CFaint, TextAnchor.MiddleRight, new Vector2(196f, -13f), new Vector2(142f, 18f));
            coordLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            cityRowImages.Add(image);
            cityRowNames.Add(row.transform.Find("Name").GetComponent<Text>());
        }

        RectTransform nowCard = Card(page, "NowWeatherCard", new Vector2(404f, -84f), new Vector2(504f, 232f));
        Label(nowCard, "NowHeader", "当前天气", 12, CFaint, TextAnchor.MiddleLeft,
            new Vector2(20f, -14f), new Vector2(200f, 20f));
        weatherCityTitle = Label(nowCard, "CityTitle", "上海", 24, CInk, TextAnchor.MiddleLeft,
            new Vector2(20f, -38f), new Vector2(260f, 34f), true);
        weatherCoordText = Label(nowCard, "CoordText", "", 11, CFaint, TextAnchor.MiddleLeft,
            new Vector2(20f, -76f), new Vector2(340f, 18f));
        weatherCoordText.horizontalOverflow = HorizontalWrapMode.Overflow;
        LightButton(nowCard, "WeatherRefresh", "刷新", GlyphRefresh,
            new Vector2(376f, -28f), new Vector2(108f, 38f), RefreshWeatherNow,
            out _, out _, 14, 0, 16f);
        Hairline(nowCard, new Vector2(20f, -102f), 464f);
        weatherTempText = Label(nowCard, "Temp", "--°C", 38, CInk, TextAnchor.MiddleLeft,
            new Vector2(20f, -112f), new Vector2(190f, 52f), true);
        weatherTempText.horizontalOverflow = HorizontalWrapMode.Overflow;
        weatherConditionText = Label(nowCard, "Condition", "晴", 18, CInk, TextAnchor.MiddleLeft,
            new Vector2(210f, -128f), new Vector2(270f, 28f), true);
        weatherConditionText.horizontalOverflow = HorizontalWrapMode.Overflow;
        weatherSourceText = Label(nowCard, "Source", "", 12, CSub, TextAnchor.MiddleLeft,
            new Vector2(20f, -168f), new Vector2(460f, 20f));
        weatherStatusText = Label(nowCard, "Status", "", 12, CFaint, TextAnchor.MiddleLeft,
            new Vector2(20f, -194f), new Vector2(460f, 20f));

        RectTransform timeCard = Card(page, "TimeCard", new Vector2(404f, -332f), new Vector2(504f, 150f));
        Label(timeCard, "TimeHeader", "时间", 12, CFaint, TextAnchor.MiddleLeft,
            new Vector2(20f, -12f), new Vector2(120f, 20f));
        weatherTimeText = Label(timeCard, "TimeValue", "--:--", 28, CInk, TextAnchor.MiddleLeft,
            new Vector2(20f, -34f), new Vector2(150f, 36f), true);
        weatherModeDesc = Label(timeCard, "TimeDesc", "", 12, CSub, TextAnchor.UpperLeft,
            new Vector2(174f, -34f), new Vector2(310f, 48f));
        for (int i = 0; i < 3; i++)
        {
            int mode = i;
            timeModeButtons[i] = LightButton(timeCard, "TimeMode" + i,
                i == 0 ? "自动" : (i == 1 ? "黄昏" : "夜"), 0,
                new Vector2(20f + i * 118f, -94f), new Vector2(106f, 38f),
                () => SetTimeModeFromPage(mode),
                out timeModeLabels[i], out _, 14, 0, 0f);
        }

        RectTransform demoCard = Card(page, "WeatherDemoCard", new Vector2(404f, -498f), new Vector2(504f, 126f));
        Label(demoCard, "DemoHeader", "天气演示", 12, CFaint, TextAnchor.MiddleLeft,
            new Vector2(20f, -10f), new Vector2(200f, 20f));
        for (int i = 0; i < WeatherCycle.Length; i++)
        {
            int index = i;
            weatherDemoButtons[i] = LightButton(demoCard, "WeatherDemo" + i, WeatherDemoLabels[i], 0,
                new Vector2(20f + i * 92f, -36f), new Vector2(84f, 34f),
                () => SelectWeatherDemo(index),
                out weatherDemoLabels[i], out _, 13, 0, 0f);
        }
        weatherLiveButton = LightButton(demoCard, "WeatherLive", "跟随实时", GlyphRefresh,
            new Vector2(20f, -82f), new Vector2(140f, 32f), FollowLiveWeather,
            out weatherLiveLabel, out _, 13, 0, 16f);
        Label(demoCard, "DemoHint", "手动演示仅改变当前画面，不影响实时数据。", 11, CFaint,
            TextAnchor.MiddleLeft, new Vector2(174f, -88f), new Vector2(310f, 20f));

        return page.gameObject;
    }

    private WeatherService FindWeatherService()
    {
        WeatherService service = WeatherService.Instance;
        if (service == null) service = FindFirstObjectByType<WeatherService>();
        return service;
    }

    private void SelectWeatherCity(int index)
    {
        WeatherService service = FindWeatherService();
        if (service != null) service.SetCity(index);
        RefreshWeatherPage();
    }

    private void RefreshWeatherNow()
    {
        WeatherService service = FindWeatherService();
        if (service != null) service.RefreshNow();
        RefreshWeatherPage();
    }

    private void SetTimeModeFromPage(int mode)
    {
        DayNightController dayNight = FindFirstObjectByType<DayNightController>();
        if (dayNight != null) dayNight.SetTimeMode((DayNightController.TimeMode)Mathf.Clamp(mode, 0, 2));
        RefreshWeatherPage();
    }

    private void SelectWeatherDemo(int index)
    {
        RainController rain = FindFirstObjectByType<RainController>();
        if (rain != null && index >= 0 && index < WeatherCycle.Length)
        {
            rain.SetWeather(WeatherCycle[index]);
        }
        RefreshWeatherPage();
    }

    private void FollowLiveWeather()
    {
        RainController rain = FindFirstObjectByType<RainController>();
        if (rain != null)
        {
            rain.ClearManualOverride();
            WeatherService service = FindWeatherService();
            if (service != null && !service.HasData) service.RefreshNow();
        }
        RefreshWeatherPage();
    }

    private void RefreshWeatherPage()
    {
        if (weatherCityTitle == null) return;
        WeatherService service = FindWeatherService();
        DayNightController dayNight = FindFirstObjectByType<DayNightController>();
        RainController rain = FindFirstObjectByType<RainController>();

        int selectedCity = service != null ? service.CityIndex : 0;
        for (int i = 0; i < cityRowImages.Count; i++)
        {
            bool selected = i == selectedCity;
            if (cityRowImages[i] != null)
            {
                cityRowImages[i].color = selected
                    ? new Color(0.78f, 0.56f, 0.40f, 0.20f)
                    : new Color(1f, 1f, 1f, 0.001f);
            }
            if (i < cityRowNames.Count && cityRowNames[i] != null)
            {
                cityRowNames[i].color = selected ? CAccentDeep : CInk;
                cityRowNames[i].fontStyle = selected ? FontStyle.Bold : FontStyle.Normal;
            }
        }

        bool manual = rain != null && rain.IsManualOverride;
        if (service != null)
        {
            weatherCityTitle.text = service.CityName;
            weatherCoordText.text = "纬度 " + service.Latitude.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) +
                " · 经度 " + service.Longitude.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            WeatherKind kind = manual ? rain.Weather : (service.HasData ? service.MappedWeather : WeatherKind.Clear);
            weatherTempText.text = service.HasData ? service.TemperatureCelsius + "°C" : "--°C";
            weatherConditionText.text = WeatherToken(kind) + (manual ? " · 手动演示" : "");
            weatherSourceText.text = service.HasData && !string.IsNullOrEmpty(service.Timezone)
                ? "数据来源：" + service.SourceLabel + "  ·  时区 " + service.Timezone
                : "数据来源：Open-Meteo / MET Norway";
            if (service.IsFetching) weatherStatusText.text = "正在获取实时天气…";
            else if (service.IsLive) weatherStatusText.text = "实时天气已更新";
            else if (service.HasData) weatherStatusText.text = "当前显示本机缓存";
            else weatherStatusText.text = "暂未获取到天气，点击“刷新”重试";
        }

        if (dayNight != null)
        {
            weatherTimeText.text = dayNight.DisplayDateTime.ToString("HH:mm");
            int mode = (int)dayNight.Mode;
            for (int i = 0; i < timeModeButtons.Length; i++)
            {
                SetButtonStyle(timeModeButtons[i], timeModeLabels[i], null, i == mode ? 5 : 2);
            }
            if (dayNight.Mode == DayNightController.TimeMode.Auto)
                weatherModeDesc.text = "自动：跟随本机时间在黄昏与星夜之间过渡";
            else if (dayNight.Mode == DayNightController.TimeMode.Bright)
                weatherModeDesc.text = "黄昏：固定在傍晚 18:30 的晚霞时刻";
            else
                weatherModeDesc.text = "夜晚：固定在 22:30 的星夜时刻";
        }

        for (int i = 0; i < weatherDemoButtons.Length && i < WeatherCycle.Length; i++)
        {
            bool active = manual && rain != null && rain.Weather == WeatherCycle[i];
            SetButtonStyle(weatherDemoButtons[i], weatherDemoLabels[i], null, active ? 5 : 2);
        }
        SetButtonStyle(weatherLiveButton, weatherLiveLabel, null, manual ? 2 : 5);
    }

    // ------------------------------------------------------------------
    // 模型
    // ------------------------------------------------------------------

    private GameObject BuildModelPage(Transform content)
    {
        RectTransform page = PageRoot(content, "ModelPage");
        BuildPageHeading(page, "模型", "替换本机角色模型 · 支持 .glb / .gltf / .vrm");

        RectTransform listCard = Card(page, "ModelListCard", new Vector2(0f, -78f), new Vector2(404f, 510f));
        Transform modelScrollContent;
        CreateLightScroll(listCard, "ModelScroll", new Vector2(6f, -6f), new Vector2(392f, 498f),
            out modelScrollContent);
        modelListContent = modelScrollContent;

        RectTransform detail = TVUiKit.Rect(page, "ModelDetail",
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(432f, -78f), new Vector2(606f, 510f));

        Label(detail, "CurrentLabel", "当前模型", 12, CFaint, TextAnchor.MiddleLeft,
            new Vector2(0f, 0f), new Vector2(200f, 20f));
        modelCurrentText = Label(detail, "CurrentName", "无模型", 26, CInk, TextAnchor.MiddleLeft,
            new Vector2(0f, -24f), new Vector2(560f, 40f), true);
        modelHeightText = Label(detail, "Height", "", 13, CSub, TextAnchor.MiddleLeft,
            new Vector2(2f, -68f), new Vector2(420f, 22f));

        Hairline(detail, new Vector2(0f, -104f), 560f);

        LightButton(detail, "RotateButton", "旋转 90°", GlyphRotate,
            new Vector2(0f, -128f), new Vector2(150f, 42f),
            () => { if (modelSlot != null && modelSlot.HasUserModel) { modelSlot.RotateBy(90f); RefreshModelStatus(); } else SetModelStatus("当前没有模型"); },
            out _, out _, 14, 0, 16f);
        LightButton(detail, "ScaleUp", "放大", GlyphZoomIn,
            new Vector2(162f, -128f), new Vector2(120f, 42f),
            () => { if (modelSlot != null && modelSlot.HasUserModel) { modelSlot.ScaleBy(1.1f); RefreshModelStatus(); } else SetModelStatus("当前没有模型"); },
            out _, out _, 14, 0, 16f);
        LightButton(detail, "ScaleDown", "缩小", GlyphZoomOut,
            new Vector2(294f, -128f), new Vector2(120f, 42f),
            () => { if (modelSlot != null && modelSlot.HasUserModel) { modelSlot.ScaleBy(0.9f); RefreshModelStatus(); } else SetModelStatus("当前没有模型"); },
            out _, out _, 14, 0, 16f);
        LightButton(detail, "ResetButton", "重置", GlyphRefresh,
            new Vector2(426f, -128f), new Vector2(134f, 42f),
            ResetModel, out _, out _, 14, 0, 16f);

        LightButton(detail, "FolderButton", "打开模型文件夹", GlyphFolder,
            new Vector2(0f, -188f), new Vector2(210f, 42f),
            OpenModelFolder, out _, out _, 14, 0, 16f);
        LightButton(detail, "RefreshButton", "刷新列表", GlyphRefresh,
            new Vector2(224f, -188f), new Vector2(160f, 42f),
            RefreshModelList, out _, out _, 14, 0, 16f);

        modelStatus = Label(detail, "Status", "", 13, CFaint, TextAnchor.UpperLeft,
            new Vector2(2f, -258f), new Vector2(580f, 70f));

        Label(detail, "ModelHint",
            "模型文件不随仓库分发。把模型放进“模型文件夹”后点刷新，\n或者放在 StreamingAssets/Models / Resources/Models 中。",
            12, CFaint, TextAnchor.UpperLeft, new Vector2(2f, -352f), new Vector2(580f, 70f));

        return page.gameObject;
    }

    private void TryAutoLoadModel()
    {
        if (autoModelTried || modelSlot == null) return;
        autoModelTried = true;
        List<ModelEntry> entries = CollectModelEntries();
        if (entries.Count == 0) return;

        ModelEntry chosen = null;
        if (PlayerPrefs.HasKey(ModelSelectedPrefKey))
        {
            string saved = PlayerPrefs.GetString(ModelSelectedPrefKey, string.Empty);
            if (string.IsNullOrEmpty(saved)) return;
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].displayName == saved || entries[i].filePath == saved)
                {
                    chosen = entries[i];
                    break;
                }
            }
        }
        for (int p = 0; p < PreferredModelNames.Length && chosen == null; p++)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].displayName.IndexOf(PreferredModelNames[p], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    chosen = entries[i];
                    break;
                }
            }
        }
        if (chosen == null && entries.Count == 1) chosen = entries[0];
        if (chosen == null && Application.platform == RuntimePlatform.WebGLPlayer)
        {
            StartCoroutine(TryAutoLoadWebModelRoutine());
            return;
        }
        if (chosen == null) return;
        Debug.Log("[IslandPanel] 自动载入角色模型：" + chosen.displayName);
        LoadModelEntry(chosen);
    }

    /// <summary>WebGL 无法扫描本地目录，尝试从部署目录 StreamingAssets/Models/PlayerAvatar.glb 载入。</summary>
    private IEnumerator TryAutoLoadWebModelRoutine()
    {
        if (modelSlot == null) yield break;
        string baseUrl = Application.streamingAssetsPath.TrimEnd('/');
        string url = baseUrl + "/Models/PlayerAvatar.glb";
        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            yield return request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success || request.downloadHandler == null)
            {
                yield break;
            }
            byte[] data = request.downloadHandler.data;
            if (data == null || data.Length < 12)
            {
                yield break;
            }

            Debug.Log("[IslandPanel] 自动载入 Web 角色模型：PlayerAvatar");
            loadingModel = true;
            GltfImport gltf = new GltfImport();
            var loadTask = gltf.Load(data);
            while (!loadTask.IsCompleted) yield return null;
            bool loaded = loadTask.IsCompleted && !loadTask.IsFaulted && loadTask.Result;
            if (!loaded)
            {
                gltf.Dispose();
                loadingModel = false;
                yield break;
            }

            GameObject modelRoot = new GameObject("PlayerAvatar");
            var instTask = gltf.InstantiateMainSceneAsync(modelRoot.transform);
            while (!instTask.IsCompleted) yield return null;
            bool instantiated = instTask.IsCompleted && !instTask.IsFaulted && instTask.Result;
            if (!instantiated)
            {
                Destroy(modelRoot);
                gltf.Dispose();
                loadingModel = false;
                yield break;
            }

            modelSlot.SetUserModel(modelRoot, gltf);
            loadingModel = false;
            RefreshModelStatus();
        }
    }

    private List<ModelEntry> CollectModelEntries()
    {
        List<ModelEntry> entries = new List<ModelEntry>();
        GameObject[] prefabs = Resources.LoadAll<GameObject>("Models");
        for (int i = 0; i < prefabs.Length; i++)
        {
            if (prefabs[i] == null) continue;
            entries.Add(new ModelEntry
            {
                displayName = prefabs[i].name,
                sourceLabel = "内置资源",
                prefab = prefabs[i]
            });
        }

        HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        List<string> folders = new List<string>
        {
            Path.Combine(Application.persistentDataPath, "Models"),
            Path.Combine(Application.streamingAssetsPath, "Models"),
            Path.Combine(Application.dataPath, "..", "Models")
        };
        foreach (string folder in folders)
        {
            if (!Directory.Exists(folder)) continue;
            string[] files;
            try { files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories); }
            catch { continue; }
            for (int i = 0; i < files.Length; i++)
            {
                string ext = Path.GetExtension(files[i]);
                bool ok = false;
                for (int e = 0; e < ModelExtensions.Length; e++)
                    if (string.Equals(ext, ModelExtensions[e], StringComparison.OrdinalIgnoreCase)) ok = true;
                if (!ok) continue;
                string full;
                try { full = Path.GetFullPath(files[i]); } catch { full = files[i]; }
                if (!seen.Add(full)) continue;
                entries.Add(new ModelEntry
                {
                    displayName = Path.GetFileNameWithoutExtension(files[i]),
                    sourceLabel = ext.TrimStart('.').ToUpperInvariant() + " 文件",
                    filePath = full
                });
            }
        }
        entries.Sort((a, b) => string.Compare(a.displayName, b.displayName, StringComparison.CurrentCultureIgnoreCase));
        return entries;
    }

    private void RefreshModelList()
    {
        if (modelListContent == null) return;
        for (int i = 0; i < modelRows.Count; i++)
            if (modelRows[i] != null) Destroy(modelRows[i]);
        modelRows.Clear();
        modelRowImages.Clear();
        modelRowNames.Clear();

        modelEntries = CollectModelEntries();
        if (modelEntries.Count == 0)
        {
            GameObject row = new GameObject("Empty", typeof(RectTransform), typeof(LayoutElement));
            row.transform.SetParent(modelListContent, false);
            row.GetComponent<LayoutElement>().preferredHeight = TVUiKit.ScaleValue(110f);
            Text t = TVUiKit.MakeText(row.transform, "Text", "还没有模型\n把模型放进本机模型文件夹", 14, CFaint,
                TextAnchor.MiddleCenter, chineseFont, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            t.rectTransform.offsetMin = Vector2.zero;
            t.rectTransform.offsetMax = Vector2.zero;
            modelRows.Add(row);
            SetModelStatus("没有找到模型文件。");
            return;
        }

        for (int i = 0; i < modelEntries.Count; i++)
        {
            ModelEntry entry = modelEntries[i];
            GameObject row = new GameObject("ModelRow", typeof(RectTransform), typeof(Image),
                typeof(Button), typeof(LayoutElement));
            row.transform.SetParent(modelListContent, false);
            LayoutElement le = row.GetComponent<LayoutElement>();
            le.preferredHeight = TVUiKit.ScaleValue(62f);
            le.minHeight = TVUiKit.ScaleValue(62f);

            Image image = row.GetComponent<Image>();
            image.sprite = cardSprite;
            image.type = Image.Type.Sliced;
            image.color = new Color(1f, 1f, 1f, 0.001f);
            image.raycastTarget = true;

            Button button = row.GetComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 1f, 1f, 0.09f);
            colors.pressedColor = new Color(1f, 1f, 1f, 0.15f);
            colors.selectedColor = Color.white;
            button.colors = colors;
            button.onClick.AddListener(() => LoadModelEntry(entry));
            if (AudioManager.Instance != null) AudioManager.Instance.RegisterButtonClick(button);

            TVUiKit.MakeIcon(row.transform, "Icon", GlyphPerson, 17, CSub, glyphFont,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(12f, 0f), new Vector2(22f, 0f));
            Text rowName = Label(row.transform, "Name", entry.displayName, 15, CInk, TextAnchor.MiddleLeft,
                new Vector2(42f, -8f), new Vector2(310f, 22f));
            Label(row.transform, "Source", entry.sourceLabel, 11, CFaint, TextAnchor.MiddleLeft,
                new Vector2(42f, -31f), new Vector2(310f, 16f));

            modelRows.Add(row);
            modelRowImages.Add(image);
            modelRowNames.Add(rowName);
        }
        RefreshModelStatus();
    }

    private void LoadModelEntry(ModelEntry entry)
    {
        if (loadingModel || entry == null || modelSlot == null) return;
        if (entry.prefab != null)
        {
            GameObject instance = Instantiate(entry.prefab);
            instance.name = entry.displayName;
            modelSlot.SetUserModel(instance);
            SaveSelectedModel(entry);
            SetModelStatus("已载入：" + modelSlot.CurrentName);
            RefreshModelStatus();
            return;
        }
        if (!string.IsNullOrEmpty(entry.filePath))
        {
            StartCoroutine(LoadModelFileRoutine(entry));
        }
    }

    private IEnumerator LoadModelFileRoutine(ModelEntry entry)
    {
        loadingModel = true;
        SetModelStatus("正在载入 " + entry.displayName + " …");
        GltfImport gltf = new GltfImport();
        var loadTask = gltf.Load(new Uri(entry.filePath).AbsoluteUri);
        while (!loadTask.IsCompleted) yield return null;
        bool loaded = loadTask.IsCompleted && !loadTask.IsFaulted && loadTask.Result;
        if (!loaded)
        {
            gltf.Dispose();
            loadingModel = false;
            SetModelStatus("读取失败，请确认模型文件完整。");
            yield break;
        }

        GameObject modelRoot = new GameObject(entry.displayName);
        var instTask = gltf.InstantiateMainSceneAsync(modelRoot.transform);
        while (!instTask.IsCompleted) yield return null;
        bool instantiated = instTask.IsCompleted && !instTask.IsFaulted && instTask.Result;
        if (!instantiated)
        {
            Destroy(modelRoot);
            gltf.Dispose();
            loadingModel = false;
            SetModelStatus("模型解析失败，可以先把 VRM 转为 GLB。");
            yield break;
        }

        modelSlot.SetUserModel(modelRoot, gltf);
        SaveSelectedModel(entry);
        loadingModel = false;
        SetModelStatus("已载入：" + modelSlot.CurrentName);
        RefreshModelStatus();
    }

    private void SaveSelectedModel(ModelEntry entry)
    {
        if (entry == null) return;
        PlayerPrefs.SetString(ModelSelectedPrefKey,
            string.IsNullOrEmpty(entry.filePath) ? entry.displayName : entry.filePath);
        PlayerPrefs.Save();
    }

    private void RefreshModelStatus()
    {
        if (modelCurrentText == null) return;
        if (modelSlot != null && modelSlot.HasUserModel)
        {
            modelCurrentText.text = modelSlot.CurrentName;
            modelHeightText.text = "身高 " + modelSlot.CurrentHeight.ToString("0.00") + " m";
        }
        else
        {
            modelCurrentText.text = "无模型";
            modelHeightText.text = "当前角色为空，等待选择模型";
        }
        // 高亮当前行
        for (int i = 0; i < modelRowImages.Count && i < modelEntries.Count; i++)
        {
            bool isCurrent = modelSlot != null && modelSlot.HasUserModel &&
                             modelSlot.CurrentName == modelEntries[i].displayName;
            modelRowImages[i].color = isCurrent
                ? new Color(1f, 1f, 1f, 0.001f)
                : new Color(1f, 1f, 1f, 0.001f);
        }
    }

    private void SetModelStatus(string message)
    {
        if (modelStatus != null) modelStatus.text = message;
    }

    private void ResetModel()
    {
        if (modelSlot != null) modelSlot.ResetModel();
        PlayerPrefs.SetString(ModelSelectedPrefKey, string.Empty);
        PlayerPrefs.Save();
        SetModelStatus("已清空模型");
        RefreshModelStatus();
    }

    private void OpenModelFolder()
    {
        string folder = Path.Combine(Application.persistentDataPath, "Models");
        Directory.CreateDirectory(folder);
        Application.OpenURL(new Uri(folder).AbsoluteUri);
        SetModelStatus("已打开模型文件夹，放入模型后点刷新。");
    }

    // ------------------------------------------------------------------
    // 动作
    // ------------------------------------------------------------------

    private GameObject BuildActionPage(Transform content)
    {
        RectTransform page = PageRoot(content, "ActionPage");
        BuildPageHeading(page, "动作", "动作列表、待机随机动作与场景触发点动作。");

        Label(page, "ActionHeader", "动作列表", 12, CFaint, TextAnchor.MiddleLeft,
            new Vector2(2f, -84f), new Vector2(200f, 20f));
        for (int i = 0; i < ActionSettings.ActionKeys.Length; i++)
        {
            int index = i;
            int col = i % 4;
            int row = i / 4;
            actionButtons[i] = LightButton(page, "Action" + i, ActionSettings.ActionLabels[i], 0,
                new Vector2(col * 172f, -112f - row * 54f), new Vector2(158f, 42f),
                () =>
                {
                    if (animationDriver != null)
                    {
                        animationDriver.PlayAction(ActionSettings.ActionKeys[index]);
                    }
                }, out actionButtonLabels[i], out _, 14, 0, 0f);
        }

        Label(page, "RandomHeader", "待机随机动作", 12, CFaint, TextAnchor.MiddleLeft,
            new Vector2(2f, -236f), new Vector2(220f, 20f));
        for (int i = 0; i < ActionSettings.RandomKeys.Length; i++)
        {
            int index = i;
            int col = i % 3;
            int row = i / 3;
            randomButtons[i] = LightButton(page, "Random" + i, ActionSettings.ActionLabels[index], 0,
                new Vector2(col * 190f, -264f - row * 46f), new Vector2(176f, 38f),
                () =>
                {
                    string key = ActionSettings.RandomKeys[index];
                    ActionSettings.SetRandomEnabled(key, !ActionSettings.IsRandomEnabled(key));
                    RefreshActions();
                }, out randomButtonLabels[i], out _, 14, 0, 0f);
        }

        Label(page, "TriggerHeader", "触发点动作", 12, CFaint, TextAnchor.MiddleLeft,
            new Vector2(2f, -378f), new Vector2(220f, 20f));
        for (int i = 0; i < ActionSettings.TriggerIds.Length; i++)
        {
            int index = i;
            float y = -408f - i * 42f;
            Label(page, "TriggerName" + i, ActionSettings.TriggerLabels[i], 15, CInk, TextAnchor.MiddleLeft,
                new Vector2(2f, y), new Vector2(240f, 30f));
            triggerButtons[i] = LightButton(page, "Trigger" + i, "无", GlyphChevron,
                new Vector2(340f, y), new Vector2(190f, 34f),
                () => CycleTrigger(index), out triggerButtonLabels[i], out _, 14, 0, 16f);
            Hairline(page, new Vector2(0f, y - 8f), 530f);
        }

        return page.gameObject;
    }

    private void RefreshActions()
    {
        if (animationDriver == null) animationDriver = FindFirstObjectByType<CharacterAnimationDriver>();
        if (animationDriver == null) return;

        for (int i = 0; i < actionButtons.Length && i < ActionSettings.ActionKeys.Length; i++)
        {
            if (actionButtons[i] == null) continue;
            bool available = animationDriver.HasAction(ActionSettings.ActionKeys[i]);
            actionButtons[i].interactable = available;
        }
        for (int i = 0; i < randomButtons.Length && i < ActionSettings.RandomKeys.Length; i++)
        {
            string key = ActionSettings.RandomKeys[i];
            bool enabled = ActionSettings.IsRandomEnabled(key);
            SetButtonStyle(randomButtons[i], randomButtonLabels[i], null, enabled ? 3 : 0);
            if (randomButtonLabels[i] != null)
            {
                randomButtonLabels[i].text = ActionSettings.ActionLabel(key) + " · " + (enabled ? "开" : "关");
            }
            randomButtons[i].interactable = animationDriver.HasAction(key);
        }
        for (int i = 0; i < triggerButtons.Length && i < ActionSettings.TriggerIds.Length; i++)
        {
            string action = ActionSettings.GetTriggerAction(ActionSettings.TriggerIds[i],
                ActionSettings.DefaultTriggerAction(ActionSettings.TriggerIds[i]));
            if (triggerButtonLabels[i] != null) triggerButtonLabels[i].text = ActionSettings.ActionLabel(action);
        }
    }

    private void CycleTrigger(int index)
    {
        if (index < 0 || index >= ActionSettings.TriggerIds.Length) return;
        string id = ActionSettings.TriggerIds[index];
        string current = ActionSettings.GetTriggerAction(id, ActionSettings.DefaultTriggerAction(id));
        int currentIndex = ActionSettings.IndexOfAction(current);
        int nextIndex = currentIndex + 1;
        string next = nextIndex < 0 || nextIndex >= ActionSettings.ActionKeys.Length
            ? string.Empty : ActionSettings.ActionKeys[nextIndex];
        ActionSettings.SetTriggerAction(id, next);
        RefreshActions();
    }

    // ------------------------------------------------------------------
    // 音乐
    // ------------------------------------------------------------------

    private GameObject BuildMusicPage(Transform content)
    {
        RectTransform page = PageRoot(content, "MusicPage");
        BuildPageHeading(page, "音乐", "5 首内置程序化曲目与本地音乐文件；音乐不随仓库分发。");

        Label(page, "NowLabel", "正在播放", 12, CFaint, TextAnchor.MiddleLeft,
            new Vector2(2f, -84f), new Vector2(200f, 20f));
        musicNowPlaying = Label(page, "NowPlaying", "暂无曲目", 24, CInk, TextAnchor.UpperLeft,
            new Vector2(0f, -108f), new Vector2(370f, 64f), true);
        musicState = Label(page, "State", "", 13, CSub, TextAnchor.MiddleLeft,
            new Vector2(2f, -178f), new Vector2(370f, 22f));

        Button prev = LightButton(page, "PrevButton", "", GlyphPrev,
            new Vector2(0f, -214f), new Vector2(44f, 44f), RadioPrevious, out _, out _, 18, 0, 0f);
        CenterIcon(prev);
        musicPlayButton = LightButton(page, "PlayButton", "", GlyphPlay,
            new Vector2(58f, -208f), new Vector2(56f, 56f), RadioTogglePlay, out _, out musicPlayIcon, 22, 1, 0f);
        CenterIcon(musicPlayButton);
        Button next = LightButton(page, "NextButton", "", GlyphNext,
            new Vector2(128f, -214f), new Vector2(44f, 44f), RadioNext, out _, out _, 18, 0, 0f);
        CenterIcon(next);

        Label(page, "VolumeLabel", "音量", 12, CFaint, TextAnchor.MiddleLeft,
            new Vector2(2f, -292f), new Vector2(80f, 20f));
        musicSlider = TVUiKit.CreateVolumeSlider(page, "VolumeSlider",
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, -316f), new Vector2(340f, 24f), CAccent,
            new Color(0.2f, 0.16f, 0.12f, 0.14f), Color.white);
        musicSlider.onValueChanged.AddListener(OnMusicVolumeChanged);

        musicMuteButton = LightButton(page, "MuteButton", "静音", GlyphVolume,
            new Vector2(0f, -356f), new Vector2(112f, 38f), RadioToggleMute, out musicMuteLabel, out _, 14, 0, 16f);
        LightButton(page, "FolderButton", "文件夹", GlyphFolder,
            new Vector2(124f, -356f), new Vector2(118f, 38f), RadioOpenFolder, out _, out _, 14, 0, 16f);
        LightButton(page, "RefreshButton", "刷新", GlyphRefresh,
            new Vector2(254f, -356f), new Vector2(96f, 38f), RadioRefresh, out _, out _, 14, 0, 16f);

        Label(page, "AmbientLabel", "环境音", 12, CFaint, TextAnchor.MiddleLeft,
            new Vector2(2f, -406f), new Vector2(80f, 20f));
        ambientSlider = TVUiKit.CreateVolumeSlider(page, "AmbientSlider",
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, -430f), new Vector2(340f, 24f), CAccent,
            new Color(0.2f, 0.16f, 0.12f, 0.14f), Color.white);
        ambientSlider.onValueChanged.AddListener(OnAmbientVolumeChanged);

        Label(page, "PlayModeLabel", "播放模式", 12, CFaint, TextAnchor.MiddleLeft,
            new Vector2(2f, -470f), new Vector2(120f, 20f));
        for (int i = 0; i < 4; i++)
        {
            int mode = i;
            playModeButtons[i] = LightButton(page, "PlayMode" + i, AudioManager.PlayModeLabels[i], 0,
                new Vector2(i * 86f, -494f), new Vector2(80f, 34f),
                () => RadioSetPlayMode(mode), out playModeLabels[i], out _, 13, 2, 0f);
        }
        Label(page, "MusicHint",
            "音量控制 BGM 与提示音，环境音单独调节。\n支持 mp3 / ogg / wav，放入本机 Music 文件夹后点“刷新”。",
            11, CFaint, TextAnchor.UpperLeft, new Vector2(2f, -538f), new Vector2(390f, 44f));

        RectTransform listCard = Card(page, "PlaylistCard", new Vector2(420f, -78f), new Vector2(618f, 510f));
        Label(listCard, "ListTitle", "播放列表", 12, CFaint, TextAnchor.MiddleLeft,
            new Vector2(18f, -14f), new Vector2(80f, 20f));
        musicPlaylistSummary = Label(listCard, "ListSummary", "", 11, CFaint, TextAnchor.MiddleLeft,
            new Vector2(92f, -14f), new Vector2(320f, 20f));
        LightButton(listCard, "PlaylistAll", "全选", 0, new Vector2(424f, -6f), new Vector2(72f, 30f),
            () => RadioSetAllTracks(true), out _, out _, 11, 2, 0f);
        LightButton(listCard, "PlaylistNone", "全不选", 0, new Vector2(504f, -6f), new Vector2(78f, 30f),
            () => RadioSetAllTracks(false), out _, out _, 11, 2, 0f);
        Transform musicContent;
        CreateLightScroll(listCard, "MusicScroll", new Vector2(6f, -40f), new Vector2(606f, 464f),
            out musicContent);
        musicListContent = musicContent;

        return page.gameObject;
    }

    private void CenterIcon(Button button)
    {
        if (button == null) return;
        Transform icon = button.transform.Find("Icon");
        if (icon == null) return;
        RectTransform r = icon.GetComponent<RectTransform>();
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
        r.anchoredPosition = Vector2.zero;
        Text t = icon.GetComponent<Text>();
        if (t != null) t.alignment = TextAnchor.MiddleCenter;
    }

    private void SubscribeAudio()
    {
        if (audioSubscribed || audioManager == null) return;
        audioManager.PlaylistChanged += RefreshMusic;
        audioManager.TrackChanged += RefreshMusic;
        audioManager.PlayStateChanged += RefreshMusic;
        audioManager.VolumeChanged += RefreshMusic;
        audioSubscribed = true;
    }

    private void UnsubscribeAudio()
    {
        if (!audioSubscribed || audioManager == null) return;
        audioManager.PlaylistChanged -= RefreshMusic;
        audioManager.TrackChanged -= RefreshMusic;
        audioManager.PlayStateChanged -= RefreshMusic;
        audioManager.VolumeChanged -= RefreshMusic;
        audioSubscribed = false;
    }

    private void RefreshMusic()
    {
        if (musicNowPlaying == null) return;
        if (audioManager == null)
        {
            audioManager = AudioManager.Instance;
            SubscribeAudio();
        }
        if (audioManager == null) return;

        AudioManager.TrackInfo track = audioManager.CurrentTrack;
        musicNowPlaying.text = track != null ? track.displayName : "暂无曲目";
        if (audioManager.Tracks.Count == 0)
            musicState.text = "点击刷新扫描本地音乐文件夹";
        else if (audioManager.EnabledTrackCount == 0)
            musicState.text = "播放列表为空，请勾选要播放的曲目";
        else if (track == null)
            musicState.text = "点击播放开始收听";
        else
            musicState.text = (audioManager.IsPlaying ? "正在播放" : "已暂停") + " · " +
                (audioManager.CurrentIndex + 1) + " / " + audioManager.Tracks.Count +
                (track.builtIn ? " · 运行时生成" : " · 本地文件");
        for (int i = 0; i < playModeButtons.Length; i++)
        {
            SetButtonStyle(playModeButtons[i], playModeLabels[i], null,
                i == audioManager.CurrentPlayMode ? 5 : 2);
        }
        if (musicPlaylistSummary != null)
        {
            musicPlaylistSummary.text = "启用 " + audioManager.EnabledTrackCount + " / " +
                audioManager.Tracks.Count + " · 点击曲目播放";
        }
        if (musicPlayIcon != null)
            musicPlayIcon.text = char.ConvertFromUtf32(audioManager.IsPlaying ? GlyphPause : GlyphPlay);
        if (musicMuteLabel != null)
        {
            musicMuteLabel.text = audioManager.IsMuted ? "已静音" : "静音";
            Transform icon = musicMuteButton.transform.Find("Icon");
            if (icon != null)
            {
                Text t = icon.GetComponent<Text>();
                if (t != null) t.text = char.ConvertFromUtf32(audioManager.IsMuted ? GlyphMute : GlyphVolume);
            }
        }
        if (musicSlider != null)
        {
            suppressSlider = true;
            musicSlider.SetValueWithoutNotify(audioManager.Volume);
            suppressSlider = false;
        }
        if (ambientSlider != null)
        {
            suppressSlider = true;
            ambientSlider.SetValueWithoutNotify(audioManager.AmbientVolume);
            suppressSlider = false;
        }
        RefreshMusicRows();
    }

    private static string ShortenTrackName(string name, int maxChars)
    {
        if (string.IsNullOrEmpty(name) || name.Length <= maxChars) return name;
        return name.Substring(0, Mathf.Max(1, maxChars - 1)) + "…";
    }

    private Button MakeRowButton(Transform parent, string name, Vector2 pos, Vector2 size,
                                 string label, int fontSize, Color labelColor, Color bgColor,
                                 bool useGlyphFont, Action onClick)
    {
        Image image = TVUiKit.MakeImage(parent, name, pillSprite, Color.white,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            pos, size, true, true);
        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.normalColor = bgColor;
        colors.highlightedColor = new Color(bgColor.r + 0.05f, bgColor.g + 0.05f, bgColor.b + 0.05f,
            Mathf.Min(1f, bgColor.a + 0.08f));
        colors.pressedColor = new Color(bgColor.r + 0.05f, bgColor.g + 0.05f, bgColor.b + 0.05f,
            Mathf.Min(1f, bgColor.a + 0.14f));
        colors.selectedColor = bgColor;
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.08f;
        button.colors = colors;

        Text text = TVUiKit.MakeText(image.transform, "Label", label, fontSize, labelColor,
            TextAnchor.MiddleCenter, useGlyphFont ? glyphFont : chineseFont,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        text.rectTransform.offsetMin = Vector2.zero;
        text.rectTransform.offsetMax = Vector2.zero;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        if (useGlyphFont) text.gameObject.AddComponent<IconGlyph>();
        if (onClick != null) button.onClick.AddListener(() => onClick());
        if (AudioManager.Instance != null) AudioManager.Instance.RegisterButtonClick(button);
        return button;
    }

    private void RefreshMusicRows()
    {
        if (musicListContent == null || audioManager == null) return;
        for (int i = 0; i < musicRows.Count; i++)
            if (musicRows[i] != null) Destroy(musicRows[i]);
        musicRows.Clear();
        musicRowImages.Clear();

        IReadOnlyList<AudioManager.TrackInfo> tracks = audioManager.Tracks;
        for (int i = 0; i < tracks.Count; i++)
        {
            int index = i;
            AudioManager.TrackInfo track = tracks[i];
            GameObject row = new GameObject("TrackRow", typeof(RectTransform), typeof(Image),
                typeof(Button), typeof(LayoutElement));
            row.transform.SetParent(musicListContent, false);
            LayoutElement le = row.GetComponent<LayoutElement>();
            le.preferredHeight = TVUiKit.ScaleValue(52f);
            le.minHeight = TVUiKit.ScaleValue(52f);

            Image image = row.GetComponent<Image>();
            image.sprite = cardSprite;
            image.type = Image.Type.Sliced;
            bool isCurrent = i == audioManager.CurrentIndex;
            Color rowTint = isCurrent
                ? new Color(0.78f, 0.56f, 0.40f, 0.14f)
                : new Color(1f, 1f, 1f, 0.001f);
            image.color = rowTint;
            image.raycastTarget = true;

            Button button = row.GetComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 1f, 1f, 0.08f);
            colors.pressedColor = new Color(1f, 1f, 1f, 0.14f);
            colors.selectedColor = Color.white;
            button.colors = colors;
            button.onClick.AddListener(() => RadioPlayIndex(index));
            if (AudioManager.Instance != null) AudioManager.Instance.RegisterButtonClick(button);

            bool enabled = track.enabled;
            Color nameColor = !enabled ? CFaint : (isCurrent ? CAccentDeep : CInk);
            Color accentBg = enabled
                ? new Color(0.78f, 0.56f, 0.40f, 0.22f)
                : new Color(0.5f, 0.45f, 0.4f, 0.08f);
            MakeRowButton(row.transform, "Toggle", new Vector2(6f, -10f), new Vector2(32f, 32f),
                enabled ? char.ConvertFromUtf32(GlyphCheck) : char.ConvertFromUtf32(GlyphClose),
                13, enabled ? CAccentDeep : CFaint, accentBg, true,
                () => RadioToggleTrack(index));

            TVUiKit.MakeIcon(row.transform, "Icon", isCurrent ? GlyphMusic : GlyphChevron, 14,
                isCurrent ? CAccentDeep : CSub, glyphFont,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(46f, 0f), new Vector2(18f, 0f));
            Text nameLabel = Label(row.transform, "Name", ShortenTrackName(track.displayName, 22), 14,
                nameColor, TextAnchor.MiddleLeft, new Vector2(72f, -13f), new Vector2(360f, 26f));
            nameLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            Label(row.transform, "Tag", track.builtIn ? "内置" : "本地", 10, CFaint,
                TextAnchor.MiddleRight, new Vector2(430f, -17f), new Vector2(58f, 18f));

            MakeRowButton(row.transform, "Up", new Vector2(496f, -10f), new Vector2(32f, 32f),
                "↑", 14, i > 0 ? CSub : CFaint, new Color(1f, 1f, 1f, 0.04f), false,
                () => RadioMoveTrack(index, -1));
            MakeRowButton(row.transform, "Down", new Vector2(532f, -10f), new Vector2(32f, 32f),
                "↓", 14, i < tracks.Count - 1 ? CSub : CFaint, new Color(1f, 1f, 1f, 0.04f), false,
                () => RadioMoveTrack(index, 1));

            musicRows.Add(row);
            musicRowImages.Add(image);
        }
    }

    private void RadioSetPlayMode(int mode)
    {
        if (audioManager == null) audioManager = AudioManager.Instance;
        if (audioManager != null) audioManager.SetPlayMode(mode);
        RefreshMusic();
    }

    private void RadioToggleTrack(int index)
    {
        if (audioManager == null) audioManager = AudioManager.Instance;
        if (audioManager != null) audioManager.ToggleTrackEnabled(index);
        RefreshMusic();
    }

    private void RadioMoveTrack(int index, int delta)
    {
        if (audioManager == null) audioManager = AudioManager.Instance;
        if (audioManager != null) audioManager.MoveTrack(index, delta);
        RefreshMusic();
    }

    private void RadioSetAllTracks(bool enabled)
    {
        if (audioManager == null) audioManager = AudioManager.Instance;
        if (audioManager != null) audioManager.SetAllTracksEnabled(enabled);
        if (enabled && audioManager != null && !audioManager.IsPlaying)
        {
            audioManager.Play();
        }
        RefreshMusic();
    }

    private void RadioTogglePlay()
    {
        if (audioManager == null) audioManager = AudioManager.Instance;
        if (audioManager == null) return;
        if (audioManager.Tracks.Count == 0) audioManager.RefreshLibrary();
        audioManager.TogglePlay();
        RefreshMusic();
    }

    private void RadioPrevious()
    {
        if (audioManager == null) audioManager = AudioManager.Instance;
        if (audioManager != null) audioManager.Previous();
    }

    private void RadioNext()
    {
        if (audioManager == null) audioManager = AudioManager.Instance;
        if (audioManager != null) audioManager.Next();
    }

    private void RadioPlayIndex(int index)
    {
        if (audioManager == null) audioManager = AudioManager.Instance;
        if (audioManager == null) return;
        if (index < 0 || index >= audioManager.Tracks.Count) return;
        if (!audioManager.Tracks[index].enabled)
        {
            ShowToast("该曲目未勾选，先勾选再加入播放");
            RefreshMusic();
            return;
        }
        audioManager.PlayIndex(index);
    }

    private void RadioToggleMute()
    {
        if (audioManager == null) audioManager = AudioManager.Instance;
        if (audioManager == null) return;
        audioManager.ToggleMute();
        RefreshMusic();
    }

    private void OnMusicVolumeChanged(float value)
    {
        if (suppressSlider) return;
        if (audioManager == null) audioManager = AudioManager.Instance;
        if (audioManager == null) return;
        audioManager.SetVolume(value);
        RefreshMusic();
    }

    private void OnAmbientVolumeChanged(float value)
    {
        if (suppressSlider) return;
        if (audioManager == null) audioManager = AudioManager.Instance;
        if (audioManager == null) return;
        audioManager.SetAmbientVolume(value);
        RefreshMusic();
    }

    private void RadioOpenFolder()
    {
        if (audioManager == null) audioManager = AudioManager.Instance;
        if (audioManager != null) audioManager.OpenMusicFolder();
    }

    private void RadioRefresh()
    {
        if (audioManager == null) audioManager = AudioManager.Instance;
        if (audioManager != null) audioManager.RefreshLibrary();
        RefreshMusic();
    }

    // ------------------------------------------------------------------
    // 关于
    // ------------------------------------------------------------------

    // ------------------------------------------------------------------
    // 设置（画面档位）
    // ------------------------------------------------------------------

    private static readonly string[] QualityTitles = { "光效", "阴影", "粒子效果" };

    private GameObject BuildSettingsPage(Transform content)
    {
        RectTransform page = PageRoot(content, "SettingsPage");
        BuildPageHeading(page, "设置", "光效、阴影与粒子分档调节；所有改动自动保存到本机。");

        for (int channel = 0; channel < 3; channel++)
        {
            int c = channel;
            RectTransform card = Card(page, "QualityCard" + channel,
                new Vector2(0f, -92f - channel * 148f), new Vector2(1000f, 124f));
            Label(card, "Title", QualityTitles[channel], 18, CInk, TextAnchor.MiddleLeft,
                new Vector2(24f, -18f), new Vector2(280f, 30f), true);
            qualityDescriptions[channel] = Label(card, "Desc", "", 13, CSub, TextAnchor.UpperLeft,
                new Vector2(24f, -54f), new Vector2(560f, 50f));

            for (int level = 0; level < 3; level++)
            {
                int l = level;
                Vector2 pos = new Vector2(672f + level * 102f, -18f);
                qualityButtons[channel, level] = LightButton(card, "Level" + channel + "_" + level,
                    VisualQualityController.LevelLabels[level], 0, pos, new Vector2(92f, 40f),
                    () =>
                    {
                        VisualQualityController.SetLevel((VisualQualityController.QualityChannel)c, l);
                        RefreshSettings();
                    },
                    out qualityButtonLabels[channel, level], out _, 15, 0, 0f);
            }

            Hairline(card, new Vector2(24f, -104f), 952f);
        }

        Label(page, "SettingsHint",
            "高画质会占用更多性能；手机端默认使用更轻的档位。\n也可以直接按 V 切换视角辅助构图，或按 T 查看不同时间的光效。",
            12, CFaint, TextAnchor.UpperLeft, new Vector2(2f, -548f), new Vector2(640f, 56f));

        LightButton(page, "ResetQualityButton", "恢复默认", GlyphRefresh,
            new Vector2(870f, -558f), new Vector2(130f, 40f),
            () =>
            {
                VisualQualityController.ResetToDefaults();
                RefreshSettings();
            }, out _, out _, 14, 0, 16f);

        return page.gameObject;
    }

    private void RefreshSettings()
    {
        if (qualityButtons[0, 0] == null) return;
        for (int channel = 0; channel < 3; channel++)
        {
            int current = VisualQualityController.GetLevel((VisualQualityController.QualityChannel)channel);
            for (int level = 0; level < 3; level++)
            {
                SetButtonStyle(qualityButtons[channel, level], qualityButtonLabels[channel, level],
                    null, level == current ? 5 : 2);
            }
            if (qualityDescriptions[channel] != null)
            {
                qualityDescriptions[channel].text =
                    VisualQualityController.LevelDescriptions[current];
            }
        }
    }

    private GameObject BuildAboutPage(Transform content)
    {
        RectTransform page = PageRoot(content, "AboutPage");
        BuildPageHeading(page, "关于", "HAKONIWA 云上箱庭");

        Label(page, "IntroLabel", "项目简介", 12, CFaint, TextAnchor.MiddleLeft,
            new Vector2(2f, -92f), new Vector2(300f, 20f));
        Text intro = Label(page, "IntroText",
            "HAKONIWA 云上箱庭是一间可以住进去的云上小屋。\n" +
            "木地板、暖灯、唱片机、窗边轻轻摇晃的玻璃风铃，和傍晚铺满云海的晚霞，都安放在同一片云上。\n" +
            "你可以在这里散步、坐下发呆、换自己的模型、听歌，或者按下 P 留下一张照片。",
            16, CInk, TextAnchor.UpperLeft, new Vector2(0f, -122f), new Vector2(960f, 96f));
        intro.lineSpacing = 1.25f;

        Hairline(page, new Vector2(0f, -242f), 980f);

        Label(page, "FeatureLabel", "在云上箱庭里", 12, CFaint, TextAnchor.MiddleLeft,
            new Vector2(2f, -262f), new Vector2(300f, 20f));
        Text features = Label(page, "FeatureText",
            "光影与天气  ·  黄昏晚霞与星夜两阶段天空，支持城市切换、真实天气时间联动与晴 / 细雨 / 雪 / 多云 / 雾演示\n" +
            "生活与小动作  ·  电视面板、唱片机、落地灯、坐垫与桌上热茶小笼包；可替换本地模型与动作\n" +
            "收藏与声音  ·  图库、截图快捷键、5 首内置程序化 BGM、本地音乐文件夹与实时环境声\n" +
            "画面与设备  ·  光效 / 阴影 / 粒子三档可调并自动保存；手机端支持横屏触控、虚拟摇杆与自适配面板",
            14, CSub, TextAnchor.UpperLeft, new Vector2(0f, -292f), new Vector2(980f, 96f));
        features.lineSpacing = 1.3f;

        Hairline(page, new Vector2(0f, -400f), 980f);

        Label(page, "LinksLabel", "相关链接", 12, CFaint, TextAnchor.MiddleLeft,
            new Vector2(2f, -420f), new Vector2(300f, 20f));

        LightButton(page, "GitHubLink", "GitHub 仓库", GlyphChevron,
            new Vector2(0f, -452f), new Vector2(190f, 38f),
            () => Application.OpenURL(RepoUrl), out _, out _, 15, 1, 12f);
        LightButton(page, "BlogLink", "博客文章", GlyphChevron,
            new Vector2(206f, -452f), new Vector2(190f, 38f),
            () => Application.OpenURL(BlogUrl), out _, out _, 15, 1, 12f);
        LightButton(page, "WorksLink", "作品页", GlyphChevron,
            new Vector2(412f, -452f), new Vector2(190f, 38f),
            () => Application.OpenURL(WorksUrl), out _, out _, 15, 1, 12f);

        Hairline(page, new Vector2(0f, -554f), 980f);
        Label(page, "Credits",
            "素材：Poly Haven · Kenney · Grab3D · 3DAssets · Yoiyami · Sketchfab（CC0 / CC-BY 4.0）\n" +
            "Unity 6 · URP · glTFast  ·  角色模型由你本地提供，不随仓库分发",
            12, CFaint, TextAnchor.UpperLeft, new Vector2(0f, -574f), new Vector2(960f, 52f));

        return page.gameObject;
    }

    // ------------------------------------------------------------------
    // 图库
    // ------------------------------------------------------------------

    private GameObject BuildGalleryPage(Transform content)
    {
        RectTransform page = PageRoot(content, "GalleryPage");
        Label(page, "Title", "图库", 26, CInk, TextAnchor.MiddleLeft,
            new Vector2(0f, 0f), new Vector2(300f, 38f), true);
        galleryCountText = Label(page, "Count", "", 13, CSub, TextAnchor.MiddleLeft,
            new Vector2(0f, -42f), new Vector2(520f, 22f));

        // 右上角操作
        LightButton(page, "CaptureButton", "拍一张", GlyphCamera,
            new Vector2(884f, -2f), new Vector2(150f, 42f), CapturePhoto,
            out _, out _, 15, 1, 18f);
        LightButton(page, "GalleryFolder", "打开文件夹", GlyphFolder,
            new Vector2(736f, -2f), new Vector2(136f, 42f), OpenPhotoFolder,
            out _, out _, 14, 2, 16f);

        // 网格
        RectTransform root = TVUiKit.Rect(page, "GalleryScroll",
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, -78f), new Vector2(1038f, 498f));
        ScrollRect scroll = root.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 28f;

        RectTransform viewport = TVUiKit.Rect(root, "Viewport",
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        viewport.offsetMin = Vector2.zero;
        viewport.offsetMax = Vector2.zero;
        Image viewportImage = viewport.gameObject.AddComponent<Image>();
        viewportImage.color = new Color(0f, 0f, 0f, 0.001f);
        viewportImage.raycastTarget = true;
        viewport.gameObject.AddComponent<RectMask2D>();

        RectTransform gridRect = TVUiKit.Rect(viewport, "Grid",
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            Vector2.zero, new Vector2(0f, 0f));
        GridLayoutGroup grid = gridRect.gameObject.AddComponent<GridLayoutGroup>();
        float cellW = TVUiKit.ScaleValue(238f);
        float cellH = TVUiKit.ScaleValue(140f);
        grid.cellSize = new Vector2(cellW, cellH);
        grid.spacing = new Vector2(TVUiKit.ScaleValue(16f), TVUiKit.ScaleValue(16f));
        grid.padding = new RectOffset(Mathf.RoundToInt(TVUiKit.ScaleValue(4f)),
            Mathf.RoundToInt(TVUiKit.ScaleValue(4f)),
            Mathf.RoundToInt(TVUiKit.ScaleValue(4f)),
            Mathf.RoundToInt(TVUiKit.ScaleValue(4f)));
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 4;
        grid.childAlignment = TextAnchor.UpperLeft;
        ContentSizeFitter fitter = gridRect.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll.viewport = viewport;
        scroll.content = gridRect;
        galleryGrid = gridRect;

        galleryEmptyText = Label(page, "EmptyText", "还没有照片\n点右上角“拍一张”，把此刻的云上箱庭留下来。",
            15, CFaint, TextAnchor.MiddleCenter, new Vector2(0f, -250f), new Vector2(1038f, 70f));

        galleryStatusText = Label(page, "Status", "", 12, CFaint, TextAnchor.MiddleLeft,
            new Vector2(2f, -592f), new Vector2(900f, 20f));

        return page.gameObject;
    }

    private void BuildPhotoPreview()
    {
        photoPreviewRoot = TVUiKit.Rect(panelRect, "PhotoPreview",
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero).gameObject;
        RectTransform pr = photoPreviewRoot.GetComponent<RectTransform>();
        pr.offsetMin = Vector2.zero;
        pr.offsetMax = Vector2.zero;
        Image bg = photoPreviewRoot.AddComponent<Image>();
        bg.sprite = panelSprite;
        bg.type = Image.Type.Sliced;
        bg.color = new Color(0.96f, 0.958f, 0.95f, 0.90f);
        bg.raycastTarget = true;

        Label(photoPreviewRoot.transform, "PreviewBrand", "HAKONIWA  ·  图库", 13, CFaint,
            TextAnchor.MiddleLeft, new Vector2(34f, -28f), new Vector2(300f, 22f), true);

        Button close = TVUiKit.MakeButton(photoPreviewRoot.transform, "PreviewClose", circleSprite,
            new Color(1f, 1f, 1f, 0.001f), CCard, CCardPr,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-22f, -20f), new Vector2(36f, 36f),
            "", GlyphClose, chineseFont, glyphFont, 17, CSub, CSub, HidePhotoPreview,
            out _, out _, 0f);

        photoPreviewImage = TVUiKit.MakeRawImage(photoPreviewRoot.transform, "PreviewImage", null, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 12f), new Vector2(940f, 528f));

        photoPreviewCaption = Label(photoPreviewRoot.transform, "Caption", "", 14, CSub,
            TextAnchor.MiddleCenter, new Vector2(0f, 0f), new Vector2(760f, 24f));
        RectTransform cr = photoPreviewCaption.rectTransform;
        cr.anchorMin = new Vector2(0.5f, 0f);
        cr.anchorMax = new Vector2(0.5f, 0f);
        cr.pivot = new Vector2(0.5f, 0.5f);
        cr.anchoredPosition = new Vector2(0f, TVUiKit.ScaleValue(48f));

        Button del = LightButton(photoPreviewRoot.transform, "PreviewDelete", "删除照片", GlyphDelete,
            new Vector2(1090f, 26f), new Vector2(150f, 40f), DeletePreviewPhoto,
            out _, out _, 14, 4, 16f);
        // 将删除按钮改为底部定位
        RectTransform dr = del.GetComponent<RectTransform>();
        dr.anchorMin = new Vector2(1f, 0f);
        dr.anchorMax = new Vector2(1f, 0f);
        dr.pivot = new Vector2(1f, 0f);
        dr.anchoredPosition = new Vector2(TVUiKit.ScaleValue(-30f), TVUiKit.ScaleValue(36f));

        photoPreviewRoot.SetActive(false);
    }

    private void RefreshGallery()
    {
        if (galleryGrid == null) return;
        ReleaseGalleryTextures();
        for (int i = 0; i < galleryCells.Count; i++)
            if (galleryCells[i] != null) Destroy(galleryCells[i]);
        galleryCells.Clear();
        galleryPhotos.Clear();

        try
        {
            Directory.CreateDirectory(photosDir);
            string[] files = Directory.GetFiles(photosDir, "*.png");
            List<string> list = new List<string>(files);
            list.Sort((a, b) => File.GetLastWriteTime(b).CompareTo(File.GetLastWriteTime(a)));
            for (int i = 0; i < list.Count; i++)
            {
                byte[] bytes;
                try { bytes = File.ReadAllBytes(list[i]); }
                catch { continue; }
                Texture2D tex = new Texture2D(2, 2, TextureFormat.RGB24, false);
                if (!tex.LoadImage(bytes))
                {
                    Destroy(tex);
                    continue;
                }
                tex.name = Path.GetFileName(list[i]);
                galleryPhotos.Add(new PhotoEntry
                {
                    filePath = list[i],
                    texture = tex,
                    modified = File.GetLastWriteTime(list[i])
                });
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[IslandPanel] 读取图库失败：" + e.Message);
        }

        galleryCountText.text = galleryPhotos.Count == 0
            ? "把云上箱庭的此刻，留在本机。"
            : "共 " + galleryPhotos.Count + " 张 · 保存在本机 Photos 文件夹";
        bool empty = galleryPhotos.Count == 0;
        if (galleryEmptyText != null) galleryEmptyText.gameObject.SetActive(empty);

        for (int i = 0; i < galleryPhotos.Count; i++)
        {
            PhotoEntry photo = galleryPhotos[i];
            string path = photo.filePath;
            GameObject cell = new GameObject("PhotoCell", typeof(RectTransform), typeof(Image), typeof(Button));
            cell.transform.SetParent(galleryGrid, false);
            Image bg = cell.GetComponent<Image>();
            bg.sprite = cardSprite;
            bg.type = Image.Type.Sliced;
            bg.color = CCard;
            bg.raycastTarget = true;
            Button button = cell.GetComponent<Button>();
            button.targetGraphic = bg;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 1f, 1f, 0.10f);
            colors.pressedColor = new Color(1f, 1f, 1f, 0.16f);
            colors.selectedColor = Color.white;
            button.colors = colors;
            button.onClick.AddListener(() => ShowPhotoPreview(path));
            if (AudioManager.Instance != null) AudioManager.Instance.RegisterButtonClick(button);

            RawImage raw = TVUiKit.MakeRawImage(cell.transform, "Thumb", photo.texture, Color.white,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            float pad = TVUiKit.ScaleValue(5f);
            raw.rectTransform.offsetMin = new Vector2(pad, pad);
            raw.rectTransform.offsetMax = new Vector2(-pad, -pad);

            galleryCells.Add(cell);
        }
    }

    private void ReleaseGalleryTextures()
    {
        for (int i = 0; i < galleryPhotos.Count; i++)
        {
            if (galleryPhotos[i].texture != null) Destroy(galleryPhotos[i].texture);
            galleryPhotos[i].texture = null;
        }
    }

    private void ShowPhotoPreview(string path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
        try
        {
            byte[] bytes = File.ReadAllBytes(path);
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGB24, false);
            if (!tex.LoadImage(bytes))
            {
                Destroy(tex);
                return;
            }
            if (previewTexture != null) Destroy(previewTexture);
            previewTexture = tex;
            previewPhotoPath = path;
            photoPreviewImage.texture = tex;
            DateTime dt = File.GetLastWriteTime(path);
            photoPreviewCaption.text = "HAKONIWA  ·  " + dt.ToString("yyyy年M月d日 HH:mm");
            photoPreviewRoot.SetActive(true);
            photoPreviewRoot.transform.SetAsLastSibling();
        }
        catch (Exception e)
        {
            Debug.LogWarning("[IslandPanel] 预览照片失败：" + e.Message);
        }
    }

    private void HidePhotoPreview()
    {
        if (photoPreviewRoot != null) photoPreviewRoot.SetActive(false);
        if (photoPreviewImage != null) photoPreviewImage.texture = null;
        if (previewTexture != null)
        {
            Destroy(previewTexture);
            previewTexture = null;
        }
        previewPhotoPath = string.Empty;
    }

    private void DeletePreviewPhoto()
    {
        if (string.IsNullOrEmpty(previewPhotoPath)) return;
        try
        {
            if (File.Exists(previewPhotoPath)) File.Delete(previewPhotoPath);
            galleryStatusText.text = "已删除照片";
        }
        catch (Exception e)
        {
            galleryStatusText.text = "删除失败";
            Debug.LogWarning("[IslandPanel] 删除照片失败：" + e.Message);
        }
        previewPhotoPath = string.Empty;
        HidePhotoPreview();
        RefreshGallery();
    }

    private int CountPhotos()
    {
        try
        {
            if (!Directory.Exists(photosDir)) return 0;
            return Directory.GetFiles(photosDir, "*.png").Length;
        }
        catch
        {
            return 0;
        }
    }

    private void OpenPhotoFolder()
    {
        try
        {
            Directory.CreateDirectory(photosDir);
            Application.OpenURL(new Uri(photosDir).AbsoluteUri);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[IslandPanel] 打开照片文件夹失败：" + e.Message);
        }
    }

    /// <summary>给场景交互脚本复用的轻提示。</summary>
    public void ShowToast(string message)
    {
        ShowScreenshotToast(message);
    }

    private void ShowScreenshotToast(string message)
    {
        if (screenshotToast == null)
        {
            GameObject canvasGo = new GameObject("ScreenshotToastCanvas", typeof(Canvas), typeof(CanvasScaler));
            Canvas c = canvasGo.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 80;
            c.pixelPerfect = true;
            CanvasScaler sc = canvasGo.GetComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            sc.scaleFactor = 1f;

            RectTransform root = TVUiKit.Rect(canvasGo.transform, "Toast",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 86f), new Vector2(320f, 30f));
            screenshotToast = root;
            screenshotToastGroup = root.gameObject.AddComponent<CanvasGroup>();
            float scale = TVUiKit.LayoutScale > 0f ? TVUiKit.LayoutScale : 2f / 3f;
            Text t = TVUiKit.MakeText(root, "Text", "", Mathf.RoundToInt(15f * 1.1f), Color.white,
                TextAnchor.MiddleCenter, chineseFont, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            Shadow sh = t.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.6f);
            sh.effectDistance = new Vector2(0f, -1.5f);
            t.name = "Text";
        }
        if (screenshotToast != null) screenshotToast.gameObject.SetActive(true);
        Text label = screenshotToast.Find("Text").GetComponent<Text>();
        if (label != null) label.text = message;
        if (screenshotToastGroup != null) screenshotToastGroup.alpha = 1f;
        if (screenshotToastRoutine != null) StopCoroutine(screenshotToastRoutine);
        screenshotToastRoutine = StartCoroutine(HideToastRoutine());
    }

    private IEnumerator HideToastRoutine()
    {
        yield return new WaitForSecondsRealtime(1.25f);
        float t = 0f;
        while (t < 0.35f)
        {
            t += Time.unscaledDeltaTime;
            if (screenshotToastGroup != null)
                screenshotToastGroup.alpha = Mathf.Clamp01(1f - t / 0.35f);
            yield return null;
        }
        if (screenshotToast != null) screenshotToast.gameObject.SetActive(false);
        screenshotToastRoutine = null;
    }

    public void CapturePhoto()
    {
        if (!capturing) StartCoroutine(CapturePhotoRoutine());
    }

    private IEnumerator CapturePhotoRoutine()
    {
        capturing = true;
        HidePhotoPreview();
        if (galleryStatusText != null) galleryStatusText.text = "正在拍摄…";
        bool hudWasActive = hudCanvas != null && hudCanvas.activeSelf;
        bool panelWasActive = modalCanvasGo != null && modalCanvasGo.activeSelf;
        if (hudCanvas != null) hudCanvas.SetActive(false);
        if (modalCanvasGo != null) modalCanvasGo.SetActive(false);
        yield return new WaitForEndOfFrame();
        yield return new WaitForEndOfFrame();

        Texture2D shot = null;
        try
        {
            shot = ScreenCapture.CaptureScreenshotAsTexture();
        }
        catch (Exception e)
        {
            Debug.LogWarning("[IslandPanel] 拍照失败：" + e.Message);
        }
        yield return null;

        if (hudCanvas != null && hudWasActive) hudCanvas.SetActive(true);
        if (modalCanvasGo != null && panelWasActive) modalCanvasGo.SetActive(true);

        if (shot != null)
        {
            try
            {
                Directory.CreateDirectory(photosDir);
                string file = Path.Combine(photosDir, "Hakoniwa_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".png");
                File.WriteAllBytes(file, shot.EncodeToPNG());
                if (galleryStatusText != null) galleryStatusText.text = "已保存到本机图库";
                ShowScreenshotToast("已保存到图库");
                if (AudioManager.Instance != null) AudioManager.Instance.PlaySfx(null);
                Debug.Log("[IslandPanel] 照片已保存：" + file);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[IslandPanel] 保存照片失败：" + e.Message);
                if (galleryStatusText != null) galleryStatusText.text = "保存照片失败";
            }
            Destroy(shot);
        }
        else if (galleryStatusText != null)
        {
            galleryStatusText.text = "拍照失败";
        }

        capturing = false;
        if (isOpen && currentPage == PageGallery) RefreshGallery();
    }

    // ------------------------------------------------------------------
    // 实体电视屏幕（与面板风格独立的电视画面）
    // ------------------------------------------------------------------

    private void BuildPhysicalScreen()
    {
        if (screenRenderer == null) return;
        screenRT = new RenderTexture(640, 360, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        screenRT.name = "HakoniwaTVScreen";
        screenRT.useMipMap = false;
        screenRT.autoGenerateMips = false;
        screenRT.filterMode = FilterMode.Bilinear;
        screenRT.wrapMode = TextureWrapMode.Clamp;
        screenRT.Create();

        GameObject camGo = new GameObject("TVScreenCamera");
        camGo.transform.SetParent(transform, false);
        camGo.transform.position = new Vector3(0f, -500f, 0f);
        camGo.transform.rotation = Quaternion.identity;
        screenCamera = camGo.AddComponent<Camera>();
        screenCamera.clearFlags = CameraClearFlags.SolidColor;
        screenCamera.backgroundColor = TVUiKit.Hex("#0E1728");
        screenCamera.cullingMask = ~0;
        screenCamera.depth = -20;
        screenCamera.targetTexture = screenRT;
        screenCamera.allowHDR = false;
        screenCamera.allowMSAA = false;
        screenCamera.nearClipPlane = 0.1f;
        screenCamera.farClipPlane = 10f;

        UniversalAdditionalCameraData camData = camGo.AddComponent<UniversalAdditionalCameraData>();
        camData.renderPostProcessing = false;
        camData.renderShadows = false;
        camData.antialiasing = AntialiasingMode.None;

        GameObject canvasGo = new GameObject("TVScreenCanvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(camGo.transform, false);
        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.pixelPerfect = true;
        canvas.worldCamera = screenCamera;
        canvas.planeDistance = 1f;
        canvas.sortingOrder = 0;
        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(640f, 360f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.layer = 0;

        Transform root = canvasGo.transform;
        TVUiKit.LayoutScale = 1f;
        TVUiKit.FontScale = 1f;

        Texture2D wallpaper = BuildScreenWallpaper(320, 180);
        RawImage bgRaw = TVUiKit.MakeRawImage(root, "Wallpaper", wallpaper, Color.white,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        bgRaw.rectTransform.offsetMin = Vector2.zero;
        bgRaw.rectTransform.offsetMax = Vector2.zero;

        TVUiKit.MakeIcon(root, "BrandIcon", GlyphTv, 14, new Color(1f, 0.9f, 0.78f, 0.95f),
            glyphFont, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(20f, -15f), new Vector2(20f, 20f));
        TVUiKit.MakeText(root, "Brand", "HAKONIWA TV", 12, new Color(1f, 1f, 1f, 0.96f), TextAnchor.MiddleLeft,
            chineseFont, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(42f, -14f), new Vector2(180f, 22f), true);
        TVUiKit.MakeText(root, "ChannelBadge", "CH 01 · 今日", 10, new Color(1f, 1f, 1f, 0.62f),
            TextAnchor.MiddleRight, chineseFont, new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(1f, 1f), new Vector2(-20f, -15f), new Vector2(180f, 20f));

        screenClock = TVUiKit.MakeText(root, "Clock", "20:03", 58, new Color(1f, 1f, 1f, 0.96f),
            TextAnchor.MiddleLeft, chineseFont, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f), new Vector2(34f, 24f), new Vector2(300f, 78f), true);
        screenDate = TVUiKit.MakeText(root, "Date", "", 13, new Color(1f, 1f, 1f, 0.72f),
            TextAnchor.MiddleLeft, chineseFont, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f), new Vector2(38f, -22f), new Vector2(320f, 22f));
        screenUser = TVUiKit.MakeText(root, "User", "", 12, TVUiKit.Hex("#F2C9A0"), TextAnchor.MiddleLeft,
            chineseFont, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(38f, -44f), new Vector2(300f, 22f));

        RectTransform side = TVUiKit.Rect(root, "Side",
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-24f, 22f), new Vector2(230f, 132f));
        Image sideBg = side.gameObject.AddComponent<Image>();
        sideBg.sprite = TVUiKit.RoundedRect("TVScreenCard", 64, 16f);
        sideBg.type = Image.Type.Sliced;
        sideBg.color = new Color(0f, 0f, 0f, 0.20f);
        sideBg.raycastTarget = false;

        screenWeather = TVUiKit.MakeText(side, "Weather", "晴  22°C", 19, new Color(1f, 1f, 1f, 0.96f),
            TextAnchor.MiddleLeft, chineseFont, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0f, 1f), new Vector2(16f, -12f), new Vector2(200f, 28f), true);
        TVUiKit.MakeText(side, "WeatherHint", "真实天气 · 实时同步", 10,
            new Color(1f, 1f, 1f, 0.5f), TextAnchor.MiddleLeft, chineseFont,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            new Vector2(16f, -40f), new Vector2(200f, 18f));
        TVUiKit.MakeIcon(side, "MusicIcon", GlyphMusic, 14, new Color(1f, 0.9f, 0.78f, 0.9f),
            glyphFont, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(16f, -68f), new Vector2(18f, 18f));
        screenNowPlaying = TVUiKit.MakeText(side, "NowPlaying", "正在播放", 12, new Color(1f, 1f, 1f, 0.78f),
            TextAnchor.MiddleLeft, chineseFont, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0f, 1f), new Vector2(40f, -67f), new Vector2(190f, 20f));

        Image tickerBg = TVUiKit.MakeImage(root, "TickerBg", null, new Color(0.02f, 0.03f, 0.06f, 0.62f),
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
            Vector2.zero, new Vector2(0f, 30f), false, false);
        tickerBg.rectTransform.offsetMin = new Vector2(0f, 0f);
        tickerBg.rectTransform.offsetMax = new Vector2(0f, 30f);
        TVUiKit.MakeIcon(tickerBg.transform, "TickerIcon", GlyphChevron, 12,
            new Color(1f, 0.88f, 0.72f, 0.9f), glyphFont,
            new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
            new Vector2(18f, 0f), new Vector2(18f, 0f));
        TVUiKit.MakeText(tickerBg.transform, "TickerText", "点击电视打开面板  ·  首页 / 模型 / 动作 / 音乐 / 图库 / 设置",
            11, new Color(1f, 1f, 1f, 0.74f), TextAnchor.MiddleLeft, chineseFont,
            new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f),
            new Vector2(40f, 0f), new Vector2(-20f, 0f));

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Texture");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader != null)
        {
            screenMat = new Material(shader);
            screenMat.name = "HakoniwaTVScreenRuntime";
            if (screenMat.HasProperty("_BaseMap")) screenMat.SetTexture("_BaseMap", screenRT);
            if (screenMat.HasProperty("_MainTex")) screenMat.SetTexture("_MainTex", screenRT);
            if (screenMat.HasProperty("_BaseColor")) screenMat.SetColor("_BaseColor", Color.white);
            if (screenMat.HasProperty("_Color")) screenMat.SetColor("_Color", Color.white);
            if (screenMat.HasProperty("_Cull")) screenMat.SetFloat("_Cull", 0f);
            if (screenMat.HasProperty("_Surface")) screenMat.SetFloat("_Surface", 0f);
            screenRenderer.material = screenMat;
        }

        ApplyLayoutScale();
    }

    private static Texture2D BuildScreenWallpaper(int width, int height)
    {
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        Color top = TVUiKit.Hex("#101B2E");
        Color mid = TVUiKit.Hex("#1E2A43");
        Color bottom = TVUiKit.Hex("#4A3440");
        Color[] pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            float v = (y + 0.5f) / height;
            Color baseColor = v > 0.5f
                ? Color.Lerp(mid, top, Mathf.InverseLerp(0.5f, 1f, v))
                : Color.Lerp(bottom, mid, Mathf.InverseLerp(0f, 0.5f, v));
            for (int x = 0; x < width; x++)
            {
                float u = (x + 0.5f) / width;
                Color c = baseColor;
                float glow = Mathf.Exp(-(Mathf.Pow((u - 0.18f) * 2.6f, 2f) + Mathf.Pow((v - 0.52f) * 2.2f, 2f)));
                c = Color.Lerp(c, TVUiKit.Hex("#FFC995"), glow * 0.16f);
                float star = Mathf.Sin(u * 121.3f) * Mathf.Cos(v * 231.7f) * 43758.5453f;
                star -= Mathf.Floor(star);
                if (v > 0.45f && star > 0.996f)
                    c = Color.Lerp(c, new Color(1f, 0.96f, 0.88f, 1f), 0.7f);
                c.a = 1f;
                pixels[y * width + x] = c;
            }
        }
        texture.SetPixels(pixels);
        texture.Apply();
        return texture;
    }

    private void RefreshAmbientScreen()
    {
        if (screenClock == null) return;
        DayNightController dayNight = FindFirstObjectByType<DayNightController>();
        DateTime now = dayNight != null ? dayNight.DisplayDateTime : DateTime.Now;
        screenClock.text = now.ToString("HH:mm");
        screenDate.text = now.ToString("M 月 d 日 · dddd", new System.Globalization.CultureInfo("zh-CN"));
        WeatherKind kind;
        int temp;
        GetWeatherSnapshot(out kind, out temp);
        screenWeather.text = WeatherToken(kind) + "  " + temp + "°C";
        screenUser.text = GreetingForHour(now.Hour) + " · 欢迎回到云上箱庭";
        AudioManager audio = audioManager != null ? audioManager : AudioManager.Instance;
        if (audio != null && audio.CurrentTrack != null)
            screenNowPlaying.text = (audio.IsPlaying ? "♪  " : "暂停 · ") + audio.CurrentTrack.displayName;
        else
            screenNowPlaying.text = "内置八音盒待机";
    }

    // ------------------------------------------------------------------
    // 工具
    // ------------------------------------------------------------------

    private void GetWeatherSnapshot(out WeatherKind kind, out int temp)
    {
        WeatherService service = FindFirstObjectByType<WeatherService>();
        RainController rain = FindFirstObjectByType<RainController>();
        if (rain != null && rain.IsManualOverride) kind = rain.Weather;
        else if (service != null && service.HasData) kind = service.MappedWeather;
        else if (rain != null) kind = rain.Weather;
        else kind = WeatherKind.Clear;
        if (service != null) temp = service.HasData ? service.TemperatureCelsius : DefaultTemperature(kind);
        else temp = DefaultTemperature(kind);
    }

    private static int DefaultTemperature(WeatherKind kind)
    {
        switch (kind)
        {
            case WeatherKind.Snow: return 0;
            case WeatherKind.Drizzle: return 18;
            case WeatherKind.Cloudy: return 20;
            case WeatherKind.Fog: return 16;
            default: return 22;
        }
    }

    private static string WeatherToken(WeatherKind kind)
    {
        switch (kind)
        {
            case WeatherKind.Drizzle: return "细雨";
            case WeatherKind.Snow: return "雪";
            case WeatherKind.Cloudy: return "多云";
            case WeatherKind.Fog: return "雾";
            default: return "晴";
        }
    }

    private static string WeatherNameFromString(string value)
    {
        WeatherKind kind;
        if (Enum.TryParse(value, true, out kind)) return WeatherToken(kind);
        return string.IsNullOrEmpty(value) ? "晴" : value;
    }

    private static int WeatherGlyphCodepoint(WeatherKind kind)
    {
        switch (kind)
        {
            case WeatherKind.Drizzle: return GlyphRain;
            case WeatherKind.Snow: return GlyphSnow;
            case WeatherKind.Cloudy: return GlyphCloud;
            case WeatherKind.Fog: return GlyphCloud;
            default: return GlyphSun;
        }
    }

    private static string GreetingForHour(int hour)
    {
        if (hour < 5) return "夜深了";
        if (hour < 11) return "早上好";
        if (hour < 14) return "午安";
        if (hour < 18) return "下午好";
        return "晚上好";
    }
}
