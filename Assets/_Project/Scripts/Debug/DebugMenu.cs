using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UIButton = UnityEngine.UI.Button;

/*
 * Developer overlay: "Hide HUD" and "Debug" buttons in the top corner, and a
 * tabbed menu behind the second. Owns the window and the tabs; the panels own
 * their content, and DebugWidgets builds the controls.
 *
 * Built from uGUI at runtime rather than IMGUI. The project uses the new
 * Input System only, and IMGUI receives no input under that setting in the
 * Simulator or on touch screens. uGUI gets it through the scene's EventSystem
 * and InputSystemUIInputModule, and scrolls and drags natively on touch.
 *
 * Kept inside the screen's safe area so a camera cut-out can't cover it, and
 * scaled up on dense phone screens.
 *
 * Only exists in the editor and development builds: in a release build it
 * switches itself off before creating anything.
 */
public class DebugMenu : MonoBehaviour
{
    private const float ReferenceDpi = 160f;
    private const int MinFontSize = 10;
    private const int MaxFontSize = 40;
    private const float RefreshInterval = 0.1f;
    private const int SortingOrder = 1000; // above the game's own UI

    [SerializeField, Required]
    private DebugHud hud;

    [SerializeField, Range(MinFontSize, MaxFontSize)]
    private int fontSize = 18;

    [Tooltip("Minimum row height. Rows grow past this as the font gets bigger.")]
    [SerializeField]
    private float rowHeight = 40f;

    [Tooltip("Extra scale on top of the automatic one for dense phone screens.")]
    [SerializeField, Range(0.5f, 3f)]
    private float uiScale = 1f;

    private DebugPanel[] panels;
    private int active;
    private bool open;
    private float nextRefresh;

    private DebugWidgets ui;
    private CanvasScaler scaler;
    private RectTransform safeRoot;
    private GameObject cornerButtons;
    private RectTransform cornerRect;
    private RectTransform window;
    private RectTransform content;
    private UIButton[] tabs;
    private Rect appliedSafeArea;

    public DebugHud Hud => hud;

    public float UiScale
    {
        get => uiScale;
        set => uiScale = Mathf.Clamp(value, 0.5f, 3f);
    }

    public int FontSize
    {
        get => fontSize;
        set
        {
            int clamped = Mathf.Clamp(value, MinFontSize, MaxFontSize);
            if (clamped == fontSize)
                return;

            fontSize = clamped;
            ui?.SetFontSize(fontSize);
        }
    }

    /// Canvas pixels per UI unit. A phone at ~430dpi would otherwise get a
    /// menu a third the physical size of the one in the editor.
    private float Scale => Mathf.Max(1f, Screen.dpi / ReferenceDpi) * uiScale;

    private float MenuWidth => Mathf.Max(560f, fontSize * 31f);

    private void Awake()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        panels = new DebugPanel[] { new HudPanel(), new PlayersPanel(), new BotsPanel(), new MatchPanel(), new TouchPanel() };
        ui = new DebugWidgets(fontSize, rowHeight);

        BuildCanvas();
        BuildCornerButtons();
        BuildWindow();
        SetOpen(false);
#else
        enabled = false;
#endif
    }

    private void Start()
    {
        if (FindAnyObjectByType<EventSystem>() == null)
            Debug.LogError($"{name}: no EventSystem in the scene, so the debug menu can't be tapped.", this);
    }

    private void Update()
    {
        ApplySafeArea();
        scaler.scaleFactor = Scale;
        KeepHudClear();

        if (Time.unscaledTime < nextRefresh)
            return;
        nextRefresh = Time.unscaledTime + RefreshInterval;

        if (open)
        {
            if (ui.RebuildRequested || panels[active].NeedsRebuild)
                RebuildPanel();

            window.sizeDelta = new Vector2(Mathf.Min(safeRoot.rect.width * 0.9f, MenuWidth), -20f);

            for (int i = 0; i < tabs.Length; i++)
                tabs[i].interactable = i != active;
        }

        ui.Refresh(open);
    }

    // ---- open, close, tabs ----

    private void SetOpen(bool value)
    {
        open = value;
        window.gameObject.SetActive(value);
        cornerButtons.SetActive(!value);

        if (value)
            RebuildPanel();

        nextRefresh = 0f;
    }

    private void SelectTab(int index)
    {
        active = index;
        panels[index].Open(this);
        RebuildPanel();
        content.anchoredPosition = Vector2.zero; // back to the top
    }

    private void RebuildPanel()
    {
        ui.BeginPanel(content);
        panels[active].Build(this, ui);
    }

    /// The HUD is IMGUI, which Unity draws over every uGUI canvas whatever its
    /// sorting order. So it has to keep clear of the corner buttons itself,
    /// and stay hidden while the menu is open, or it covers both.
    private void KeepHudClear()
    {
        if (hud == null)
            return;

        hud.Suppressed = open;

        float safeTop = Screen.height - Screen.safeArea.yMax;
        hud.ReservedTopRight = open ? 0f : safeTop + (cornerRect.rect.height + 20f) * scaler.scaleFactor;
    }

    private void ToggleHud()
    {
        if (hud != null)
            hud.Show = !hud.Show;
    }

    // ---- construction ----

    private void BuildCanvas()
    {
        GameObject go = new GameObject("Debug Menu Canvas", typeof(RectTransform));
        go.transform.SetParent(transform, false);

        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;

        scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        scaler.scaleFactor = Scale;

        go.AddComponent<GraphicRaycaster>();

        safeRoot = NewRect("Safe Area", go.transform);
        safeRoot.anchorMin = Vector2.zero;
        safeRoot.anchorMax = Vector2.one;
        ApplySafeArea();
    }

    private void BuildCornerButtons()
    {
        RectTransform corner = NewRect("Corner Buttons", safeRoot);
        corner.anchorMin = corner.anchorMax = corner.pivot = Vector2.one;
        corner.anchoredPosition = new Vector2(-10f, -10f);

        HorizontalLayoutGroup row = corner.gameObject.AddComponent<HorizontalLayoutGroup>();
        row.spacing = 10f;
        row.childControlWidth = true;
        row.childControlHeight = true;
        row.childForceExpandWidth = false;
        row.childForceExpandHeight = false;

        ContentSizeFitter fit = corner.gameObject.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        ui.BeginChrome(corner);
        ui.Button(() => hud != null && hud.Show ? "Hide HUD" : "Show HUD", ToggleHud, 6f);
        ui.Button("Debug", () => SetOpen(true), 6f);

        cornerButtons = corner.gameObject;
        cornerRect = corner;
    }

    private void BuildWindow()
    {
        window = NewRect("Window", safeRoot);
        window.anchorMin = new Vector2(0.5f, 0f);
        window.anchorMax = new Vector2(0.5f, 1f);
        window.pivot = new Vector2(0.5f, 0.5f);
        window.sizeDelta = new Vector2(MenuWidth, -20f);

        // Also stops taps on the menu falling through to the look area behind it.
        Image background = window.gameObject.AddComponent<Image>();
        background.color = new Color(0.08f, 0.09f, 0.11f, 0.94f);

        VerticalLayoutGroup column = window.gameObject.AddComponent<VerticalLayoutGroup>();
        column.padding = new RectOffset(10, 10, 10, 10);
        column.spacing = 8f;
        column.childControlWidth = true;
        column.childControlHeight = true;
        column.childForceExpandWidth = true;
        column.childForceExpandHeight = false;

        ui.BeginChrome(window);
        ui.BeginRow();

        tabs = new UIButton[panels.Length];
        for (int i = 0; i < panels.Length; i++)
        {
            int index = i;
            tabs[i] = ui.Button(panels[i].Title, () => SelectTab(index));
        }

        ui.Button("Close", () => SetOpen(false), 5f);
        ui.EndRow();

        BuildScrollView(window);
    }

    private void BuildScrollView(RectTransform parent)
    {
        RectTransform scrollRoot = NewRect("Scroll", parent);
        LayoutElement scrollLayout = scrollRoot.gameObject.AddComponent<LayoutElement>();
        scrollLayout.flexibleHeight = 1f;

        // Invisible but hit by raycasts, so a drag in the gaps between controls still scrolls.
        Image catcher = scrollRoot.gameObject.AddComponent<Image>();
        catcher.color = Color.clear;

        ScrollRect scroll = scrollRoot.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;

        RectTransform viewport = NewRect("Viewport", scrollRoot);
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.gameObject.AddComponent<RectMask2D>();

        content = NewRect("Content", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);

        VerticalLayoutGroup list = content.gameObject.AddComponent<VerticalLayoutGroup>();
        list.spacing = 6f;
        list.childControlWidth = true;
        list.childControlHeight = true;
        list.childForceExpandWidth = true;
        list.childForceExpandHeight = false;

        ContentSizeFitter fit = content.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll.viewport = viewport;
        scroll.content = content;
    }

    /// Screen.safeArea is in pixels; anchors are fractions of the screen.
    private void ApplySafeArea()
    {
        Rect area = Screen.safeArea;
        if (area == appliedSafeArea || Screen.width == 0 || Screen.height == 0)
            return;

        appliedSafeArea = area;
        safeRoot.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
        safeRoot.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
        safeRoot.offsetMin = Vector2.zero;
        safeRoot.offsetMax = Vector2.zero;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)go.transform;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }
}
