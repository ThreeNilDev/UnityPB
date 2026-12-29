#if UNITYPB_FUSION
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/*
 * The lobby screen: session name, Quick Play, Host, Join, Leave.
 *
 * This used to be NetLauncher.OnGUI. IMGUI was fine on a desktop and is a
 * dead end everywhere else: Unity's Device Simulator does not route input to
 * it at all, so the lobby could not be clicked in the simulator even though
 * the same build would have worked on a phone. Since mobile is a target, a
 * lobby that cannot be tested in the simulator is a lobby that only gets
 * tested on a desktop.
 *
 * So the launcher keeps the networking and this keeps the screen, which is
 * the split that should have existed anyway: NetLauncher has no UI in it now
 * and can be driven from a real menu later without untangling anything.
 *
 * It builds its own UI in Awake rather than being laid out by
 * NetworkArenaBuilder, for the same reasons BuyMenu does: the layout is a
 * fact about this component, every scene here is generated and thrown away,
 * so there is nothing to gain from making it inspectable.
 *
 * Text is written only when it changes, never per frame, because setting
 * text rebuilds the mesh.
 */
[RequireComponent(typeof(NetLauncher))]
public class NetLobbyUI : MonoBehaviour
{
    [Tooltip("Optional. Falls back to the TMP default, so a scene that forgets to set it still draws.")]
    [SerializeField] private TMP_FontAsset font;

    [SerializeField] private Color panelColour = new Color(0.09f, 0.10f, 0.12f, 0.92f);
    [SerializeField] private Color fieldColour = new Color(0.16f, 0.18f, 0.21f, 1f);
    [SerializeField] private Color buttonColour = new Color(0.20f, 0.23f, 0.27f, 1f);
    [SerializeField] private Color accentColour = new Color(0.98f, 0.76f, 0.26f, 1f);
    [SerializeField] private Color textColour = new Color(0.88f, 0.90f, 0.93f, 1f);

    private NetLauncher launcher;

    private RectTransform panelRect;
    private RectTransform idleGroup;
    private RectTransform runningGroup;
    private TextMeshProUGUI statusLabel;
    private TextMeshProUGUI pingLabel;
    private TextMeshProUGUI hintLabel;
    private RectTransform menuChip;
    private TextMeshProUGUI stripLabel;

    private string shownStatus;
    private int shownPing = int.MinValue;
    private int shownCount = int.MinValue;
    private bool shownRunning;
    private bool shownMenuOpen;
    private bool shownPanel;

    private void Awake()
    {
        launcher = GetComponent<NetLauncher>();

        // uGUI needs an EventSystem with InputSystemUIInputModule, and the
        // old Input Manager throws outright with activeInputHandler: 1.
        // This is known risk 6, and Core already has the one-liner for it.
        UIInputBootstrap.EnsureEventSystem();

        Build();
        Refresh(force: true);
    }

    private void Update() => Refresh(force: false);

    // ------------------------------------------------------------- the screen

    private void Build()
    {
        var canvasObject = new GameObject("Lobby Canvas", typeof(RectTransform));
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        // Above anything the game puts on screen: a lobby you cannot click
        // because the HUD is over it is the problem this change is fixing.
        canvas.sortingOrder = 500;

        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasObject.AddComponent<GraphicRaycaster>();

        RectTransform root = canvasObject.GetComponent<RectTransform>();

        RectTransform panel = Panel(root, "Lobby Panel", panelColour, raycast: true);
        panelRect = panel;
        Anchor(panel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(460f, 380f), new Vector2(32f, -32f));

        // --- not connected ---

        idleGroup = Panel(panel, "Idle", Color.clear, raycast: false);
        Stretch(idleGroup, Vector2.zero, Vector2.zero);

        TextMeshProUGUI sessionCaption = Label(idleGroup, "Session Caption", 26f, TextAlignmentOptions.Left);
        sessionCaption.color = accentColour;
        sessionCaption.SetText("SESSION");
        Anchor(sessionCaption.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            new Vector2(-48f, 32f), new Vector2(24f, -20f));

        BuildSessionField(idleGroup);

        Button quickPlay = MakeButton(idleGroup, "Quick Play", "QUICK PLAY", accentColour, Color.black);
        Anchor(quickPlay.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            new Vector2(-48f, 64f), new Vector2(24f, -130f));
        quickPlay.onClick.AddListener(launcher.QuickPlay);

        Button host = MakeButton(idleGroup, "Host", "HOST", buttonColour, textColour);
        Anchor(host.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 1f),
            new Vector2(-32f, 56f), new Vector2(24f, -206f));
        host.onClick.AddListener(launcher.HostOnly);

        Button join = MakeButton(idleGroup, "Join", "JOIN", buttonColour, textColour);
        Anchor(join.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            new Vector2(-32f, 56f), new Vector2(8f, -206f));
        join.onClick.AddListener(launcher.JoinOnly);

        // Back to the front screen, so this build can go and play offline
        // instead. It is in the *idle* group rather than beside LEAVE because
        // this is where you land after a session ends under you -- LEAVE has
        // its own route to the menu, and the one case that needs a button is
        // the one where there is no session left to leave.
        Button menu = MakeButton(idleGroup, "Main Menu", "MAIN MENU", buttonColour, textColour);
        Anchor(menu.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 1f),
            new Vector2(-32f, 48f), new Vector2(24f, -274f));
        menu.onClick.AddListener(launcher.BackToMenu);

        // The way out of a standalone build. LEAVE only returns you here, and
        // from here there was nothing at all to press, which is the other
        // half of why alt+F4 was the only exit.
        Button quit = MakeButton(idleGroup, "Quit", "QUIT", buttonColour, textColour);
        Anchor(quit.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            new Vector2(-32f, 48f), new Vector2(8f, -274f));
        quit.onClick.AddListener(launcher.Quit);

        // --- connected ---

        runningGroup = Panel(panel, "Running", Color.clear, raycast: false);
        Stretch(runningGroup, Vector2.zero, Vector2.zero);

        pingLabel = Label(runningGroup, "Ping", 24f, TextAlignmentOptions.Left);
        Anchor(pingLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            new Vector2(-48f, 32f), new Vector2(24f, -120f));

        // Ends the session and goes back to the front screen in one press,
        // rather than dropping you in an empty lobby to press something else.
        Button leave = MakeButton(runningGroup, "Leave", "LEAVE", buttonColour, textColour);
        Anchor(leave.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            new Vector2(-48f, 64f), new Vector2(24f, -206f));
        leave.onClick.AddListener(launcher.LeaveToMenu);

        // The discoverable half of the fix. This panel is on screen the whole
        // time you are playing, so it is where somebody finds out that Escape
        // is what hands the cursor back -- otherwise the LEAVE button goes on
        // looking broken rather than unreachable.
        hintLabel = Label(runningGroup, "Hint", 20f, TextAlignmentOptions.TopLeft);
        hintLabel.color = new Color(textColour.r, textColour.g, textColour.b, 0.62f);
        Anchor(hintLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            new Vector2(-48f, 48f), new Vector2(24f, -282f));

        // The hit-zone option, in the *running* group on purpose: checking
        // what is hittable is a thing you do against another player, and this
        // scene is the only place there is one. Toggling takes effect where
        // the bodies already stand -- HitboxView listens for the change --
        // so the zones come up on the player you are looking at.
        Button zones = MakeButton(runningGroup, "Hit Zones", string.Empty, new Color(1f, 1f, 1f, 0.06f), textColour);
        Anchor(zones.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            new Vector2(-48f, 40f), new Vector2(24f, -330f));

        TextMeshProUGUI zoneCaption = zones.GetComponentInChildren<TextMeshProUGUI>();
        zoneCaption.fontSize = 19f;
        zoneCaption.color = new Color(textColour.r, textColour.g, textColour.b, 0.72f);
        WriteZoneCaption(zoneCaption);

        zones.onClick.AddListener(() =>
        {
            DebugOptions.ToggleHitZones();
            WriteZoneCaption(zoneCaption);
        });

        // --- shared ---

        // Outside both groups, because a failed start has to still be
        // readable once the idle controls come back -- "Left the session" is
        // written as the session ends, and the idle group is what shows next.
        //
        // It moves rather than being two labels. Connected, the status IS the
        // main line and belongs at the top. Idle, it is a message about what
        // just happened and belongs under the buttons: at the top it lands on
        // the SESSION caption, which is exactly what it did.
        statusLabel = Label(panel, "Status", 22f, TextAlignmentOptions.TopLeft);
        statusLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
        statusLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
        statusLabel.rectTransform.pivot = new Vector2(0f, 1f);
        statusLabel.gameObject.SetActive(false);

        BuildPlayingChrome(root);
    }

    /// What is on screen while you are actually playing: a chip and one line
    /// of session state, and nothing else.
    ///
    /// What used to be here was the whole 460 x 352 panel, up for the entire
    /// session so that somebody would discover Escape hands the cursor back.
    /// It cost far more than it was worth. Anchored top-left it covers the
    /// essence meter at (44, -44) outright, and this canvas is 150 sorting
    /// orders above the ability HUD, so the meter was drawn and then painted
    /// over -- which is how Chris found it: "the magic might be showing but
    /// its behind the leave UI element".
    ///
    /// The chip sits where TestArena already proved the corner is clear: its
    /// GEAR button is at exactly this spot, beside exactly this meter.
    ///
    /// **It has to work on both devices and it is not the same control on
    /// each.** On touch it is the only way in -- there is no Escape key and
    /// the cursor is never locked -- so it is a button that opens the menu.
    /// On desktop the cursor is locked while you play, so nothing there can
    /// be clicked and the chip is a *hint*: it names the key. Same rect,
    /// different caption, which is the arrangement HintFor already uses.
    private void BuildPlayingChrome(RectTransform root)
    {
        Button open = MakeButton(root, "Menu Chip", string.Empty, buttonColour, textColour);
        menuChip = open.GetComponent<RectTransform>();
        Anchor(menuChip, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(74f, 36f), new Vector2(84f, -12f));
        open.onClick.AddListener(launcher.OpenMenu);

        TextMeshProUGUI caption = menuChip.GetComponentInChildren<TextMeshProUGUI>();
        caption.fontSize = 16f;
        caption.SetText(UnityEngine.Device.Application.isMobilePlatform ? "MENU" : "ESC");

        // Ping and the player count stay on screen rather than going behind
        // the chip with everything else. They are what you read to tell a
        // broken connection from a broken build, and "N in" is how you know
        // anybody else is there at all -- worth one dim line.
        stripLabel = Label(root, "Session Strip", 20f, TextAlignmentOptions.MidlineLeft);
        stripLabel.color = new Color(textColour.r, textColour.g, textColour.b, 0.7f);
        Anchor(stripLabel.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(320f, 36f), new Vector2(168f, -12f));
    }

    private void BuildSessionField(RectTransform parent)
    {
        RectTransform field = Panel(parent, "Session Field", fieldColour, raycast: true);
        Anchor(field, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            new Vector2(-48f, 56f), new Vector2(24f, -60f));

        // An input field needs a viewport it can clip the text to, and a text
        // component inside it. Built by hand because there is no prefab here
        // and nothing else in the project needs one.
        RectTransform viewport = new GameObject("Text Area", typeof(RectTransform)).GetComponent<RectTransform>();
        viewport.SetParent(field, false);
        Stretch(viewport, new Vector2(12f, 6f), new Vector2(-12f, -6f));
        viewport.gameObject.AddComponent<RectMask2D>();

        TextMeshProUGUI text = Label(viewport, "Text", 26f, TextAlignmentOptions.Left);
        Stretch(text.rectTransform, Vector2.zero, Vector2.zero);

        TMP_InputField input = field.gameObject.AddComponent<TMP_InputField>();
        input.textViewport = viewport;
        input.textComponent = text;
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.SetTextWithoutNotify(launcher.SessionName);

        // Read on change rather than on end-edit, so the name is current even
        // if Quick Play is tapped without the field losing focus first --
        // which on a touchscreen is the normal way to do it.
        input.onValueChanged.AddListener(value => launcher.SessionName = value);
    }

    // -------------------------------------------------------------- the state
    /// Where the status sits in each state. Connected it is the headline, so
    /// it goes at the top; idle it is a note about what just happened, so it
    /// goes below the buttons and out of the caption's way.
    private static readonly Vector2 StatusWhenRunning = new Vector2(24f, -24f);
    private static readonly Vector2 StatusWhenIdle = new Vector2(24f, -338f);

    private void Refresh(bool force)
    {
        bool running = launcher.IsRunning;
        if (force || running != shownRunning)
        {
            shownRunning = running;
            idleGroup.gameObject.SetActive(!running);
            runningGroup.gameObject.SetActive(running);

            RectTransform rect = statusLabel.rectTransform;
            rect.sizeDelta = new Vector2(-48f, running ? 86f : 72f);
            rect.anchoredPosition = running ? StatusWhenRunning : StatusWhenIdle;

            // The panel is sized to whichever set of controls is showing.
            // One height for both leaves an empty strip under LEAVE, which
            // reads as something failing to draw rather than as spare room.
            panelRect.sizeDelta = new Vector2(460f, running ? 352f : 440f);
        }

        // The panel is for the lobby and for the menu, never for playing.
        // See BuildPlayingChrome for what it was doing to the essence meter.
        bool menuUp = running && launcher.MenuOpen;
        bool panelUp = !running || menuUp;
        if (force || panelUp != shownPanel)
        {
            shownPanel = panelUp;
            panelRect.gameObject.SetActive(panelUp);
            menuChip.gameObject.SetActive(!panelUp);
            stripLabel.gameObject.SetActive(!panelUp);
        }

        // The player count rides with the ping rather than with the status.
        // On the status line it pushed "Hosting 'unitypb-dev' · protocol 1" past
        // the panel and wrapped a lone "in" onto a second line.
        string status = launcher.Status;
        if (force || status != shownStatus)
        {
            shownStatus = status;
            statusLabel.gameObject.SetActive(!string.IsNullOrEmpty(status));
            statusLabel.SetText(status ?? string.Empty);
        }

        if (!running)
            return;

        // Before the ping, because the ping block returns early when nothing
        // about it has changed -- and the menu opens without the ping moving.
        bool menuOpen = launcher.MenuOpen;
        if (force || menuOpen != shownMenuOpen)
        {
            shownMenuOpen = menuOpen;
            hintLabel.SetText(HintFor(menuOpen));
        }

        int ping = Mathf.RoundToInt(launcher.PingMilliseconds);
        int count = launcher.PlayerCount;
        if (!force && ping == shownPing && count == shownCount)
            return;

        shownPing = ping;
        shownCount = count;
        string line = $"Ping {ping} ms  ·  {count} in";
        pingLabel.SetText(line);
        stripLabel.SetText(line);
    }


    /// What to tell the player about getting out.
    ///
    /// On touch there is no Escape key and the cursor is never locked, so the
    /// buttons are live the whole time and naming a key would name a control
    /// the player has not got -- the same reason AbilitySlotTile hides its
    /// digit on a phone.
    private static string HintFor(bool menuOpen)
    {
        if (UnityEngine.Device.Application.isMobilePlatform)
            return "LEAVE ends the session";

        return menuOpen
            ? "ESC to go back to the game"
            : "ESC for the cursor, then LEAVE";
    }
    private static void WriteZoneCaption(TextMeshProUGUI caption) =>
        caption.SetText(DebugOptions.ShowHitZones ? "HIT ZONES   ON" : "HIT ZONES   OFF");

    // ------------------------------------------------------------- the pieces

    private static RectTransform Panel(RectTransform parent, string name, Color colour, bool raycast)
    {
        RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);

        Image image = rect.gameObject.AddComponent<Image>();
        image.color = colour;

        // Off unless this is something you press, so a backdrop or a label
        // cannot swallow a tap meant for a button under it.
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
        // across whatever is behind it.
        label.raycastTarget = false;
        label.SetText(string.Empty);
        return label;
    }

    private Button MakeButton(RectTransform parent, string name, string caption, Color fill, Color ink)
    {
        RectTransform rect = Panel(parent, name, fill, raycast: true);

        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = rect.GetComponent<Image>();

        TextMeshProUGUI label = Label(rect, "Caption", 26f, TextAlignmentOptions.Center);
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
#endif
