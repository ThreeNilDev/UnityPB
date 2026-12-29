using TMPro;
using UnityEngine;
using UnityEngine.UI;

/*
 * The front screen: play offline, play online, quit.
 *
 * It builds its own UI in Awake rather than being laid out by MenuBuilder,
 * for the reason NetLobbyUI and BuyMenu already give: the layout is a fact
 * about this component, the scene is generated and thrown away, and there is
 * nothing to gain from making it inspectable.
 *
 * It knows nothing about Fusion and must not: this file compiles and runs in
 * the no-Fusion configuration, where there is no networking at all. What it
 * asks instead is whether the online scene is in Build Settings, which is
 * false exactly when the networking is switched off -- NetworkArenaBuilder is
 * itself behind UNITYPB_FUSION, so the scene is never built and never added.
 * The button is then present but dead, with the reason under it, rather than
 * missing: a missing button looks like a build that forgot something, and a
 * dead one that says why is the difference between a bug and an answer.
 */
public class MainMenu : MonoBehaviour
{
    [Tooltip("Optional. Falls back to the TMP default, so a scene that forgets to set it still draws.")]
    [SerializeField] private TMP_FontAsset font;

    [SerializeField] private Color backdropColour = new Color(0.06f, 0.07f, 0.09f, 1f);
    [SerializeField] private Color buttonColour = new Color(0.20f, 0.23f, 0.27f, 1f);
    [SerializeField] private Color accentColour = new Color(0.98f, 0.76f, 0.26f, 1f);
    [SerializeField] private Color textColour = new Color(0.88f, 0.90f, 0.93f, 1f);

    private void Awake()
    {
        // uGUI needs an EventSystem with InputSystemUIInputModule, and the
        // old Input Manager throws outright with activeInputHandler: 1.
        // Known risk 6; Core already has the one-liner for it.
        UIInputBootstrap.EnsureEventSystem();

        // Arriving here from a game that had the cursor captured, the lock
        // survives the scene change. SceneFlow releases it on the way out
        // too; this is the belt to that braces, because a menu you cannot
        // point at is a menu you cannot use.
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        Build();
    }

    private void Build()
    {
        var canvasObject = new GameObject("Menu Canvas", typeof(RectTransform));
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasObject.AddComponent<GraphicRaycaster>();

        RectTransform root = canvasObject.GetComponent<RectTransform>();

        // Opaque and full-screen. The camera clears to the same colour, so
        // this is really there to catch stray clicks rather than to be seen.
        RectTransform backdrop = Panel(root, "Backdrop", backdropColour, raycast: true);
        Stretch(backdrop, Vector2.zero, Vector2.zero);

        TextMeshProUGUI title = Label(root, "Title", 92f, TextAlignmentOptions.Center);
        title.color = accentColour;
        title.SetText("UNITYPB");
        Anchor(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(900f, 110f), new Vector2(0f, 250f));

        // Centred rather than down one side, because the same layout has to
        // read on a phone held either way up and a centred column is the one
        // arrangement that does not need a second set of anchors.
        float y = 110f;
        const float step = 92f;

        Button offline = MakeButton(root, "Play Offline", "PLAY OFFLINE", accentColour, Color.black);
        Place(offline, y);
        offline.onClick.AddListener(() => SceneFlow.LoadOffline());
        Caption(root, "Offline Caption", "free roam, bots, cover, the range", y - 48f);
        y -= step;

        Button online = MakeButton(root, "Play Online", "PLAY ONLINE", buttonColour, textColour);
        Place(online, y);
        online.onClick.AddListener(() => SceneFlow.LoadOnline());

        bool onlineReady = SceneFlow.CanLoad(SceneFlow.Online);
        online.interactable = onlineReady;
        Caption(root, "Online Caption",
            onlineReady
                ? "host or join from the lobby"
                : "networking is off in this build — Tools > UnityPB > Networking",
            y - 48f);
        y -= step;

        Button quit = MakeButton(root, "Quit", "QUIT", buttonColour, textColour);
        Place(quit, y);
        quit.onClick.AddListener(SceneFlow.Quit);

        // The protocol, for the same reason the lobby shows it: a mismatch
        // has no other symptom. Two builds on different protocols simply
        // never see each other, which reads as a broken connection rather
        // than as different builds, and this is the line in the screenshot
        // that settles it.
        TextMeshProUGUI footer = Label(root, "Footer", 20f, TextAlignmentOptions.Center);
        footer.color = new Color(textColour.r, textColour.g, textColour.b, 0.55f);
        footer.SetText(NetVersion.Label);
        Anchor(footer.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(600f, 28f), new Vector2(0f, 28f));
    }

    // -------------------------------------------------------------- the pieces

    private void Place(Button button, float y) =>
        Anchor(button.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(460f, 68f), new Vector2(0f, y));

    /// The line under a button saying what it gets you. Worth the space here
    /// and nowhere else: this is the one screen somebody sees before they
    /// know what either scene is.
    private void Caption(RectTransform parent, string name, string text, float y)
    {
        TextMeshProUGUI label = Label(parent, name, 19f, TextAlignmentOptions.Center);
        label.color = new Color(textColour.r, textColour.g, textColour.b, 0.6f);
        label.SetText(text);
        Anchor(label.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(640f, 24f), new Vector2(0f, y));
    }

    private static RectTransform Panel(RectTransform parent, string name, Color colour, bool raycast)
    {
        RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);

        Image image = rect.gameObject.AddComponent<Image>();
        image.color = colour;
        image.raycastTarget = raycast;
        return rect;
    }

    private TextMeshProUGUI Label(RectTransform parent, string name, float size, TextAlignmentOptions alignment)
    {
        TextMeshProUGUI label = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        label.rectTransform.SetParent(parent, false);

        TMP_FontAsset resolved = font != null ? font : TMP_Settings.defaultFontAsset;
        if (resolved != null)
            label.font = resolved;

        label.fontSize = size;
        label.alignment = alignment;
        label.color = textColour;

        // Never a raycast target: a label is a wide invisible rectangle lying
        // across whatever is behind it, and these lie across the buttons.
        label.raycastTarget = false;
        label.SetText(string.Empty);
        return label;
    }

    private Button MakeButton(RectTransform parent, string name, string caption, Color fill, Color ink)
    {
        RectTransform rect = Panel(parent, name, fill, raycast: true);

        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = rect.GetComponent<Image>();

        TextMeshProUGUI label = Label(rect, "Caption", 30f, TextAlignmentOptions.Center);
        label.color = ink;
        label.SetText(caption);
        Stretch(label.rectTransform, Vector2.zero, Vector2.zero);

        return button;
    }

    private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = min;
        rect.offsetMax = max;
    }

    private static void Anchor(
        RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 size, Vector2 position)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
    }
}
