using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/*
 * TestArena's way out: resume, back to the menu, or quit.
 *
 * Needed because TestArena had no exit of any kind -- not to a menu, not out
 * of the process. NetworkArena has had one since the lobby grew an Escape
 * handler; this is the same bargain on this side, which is also the bargain
 * BuyMenu already strikes here: opening the menu takes the player's input
 * away and hands the cursor back, because on desktop the cursor is captured
 * while you play and a menu you cannot point at is a menu you cannot use.
 *
 * Nothing is paused, despite the name. There is no pause anywhere in this
 * project -- over the wire there cannot be, since the simulation is the
 * host's -- and one scene behaving differently from the other would be worse
 * than neither pausing. Bots and the round clock keep running behind it.
 *
 * Escape is read from the keyboard directly rather than through an action,
 * for the reason NetLauncher gives for doing the same: PlayerInputReader is
 * switched off while this is up, so an action it owned could open the menu
 * and then never close it again.
 */
public class PauseMenu : MonoBehaviour
{
    [Tooltip("Disabled while the menu is up. Its own OnDisable is what releases the cursor and zeroes the move and fire intents.")]
    [SerializeField, Required] private PlayerInputReader player;

    [Tooltip("Optional. Asked whether this device takes taps, which decides whether the MENU chip exists at all.")]
    [SerializeField] private TouchControls touchControls;

    [Tooltip("Optional. Falls back to the TMP default.")]
    [SerializeField] private TMP_FontAsset font;

    [SerializeField] private Color panelColour = new Color(0.09f, 0.10f, 0.12f, 0.95f);
    [SerializeField] private Color buttonColour = new Color(0.20f, 0.23f, 0.27f, 1f);
    [SerializeField] private Color accentColour = new Color(0.98f, 0.76f, 0.26f, 1f);
    [SerializeField] private Color textColour = new Color(0.88f, 0.90f, 0.93f, 1f);

    private RectTransform root;
    private RectTransform chip;
    private bool open;
    private bool playerWasEnabled;

    private void Awake()
    {
        UIInputBootstrap.EnsureEventSystem();
        Build();
    }

    /// Start rather than Awake, for BuyMenu's reason: whether the chip exists
    /// depends on TouchControls having worked out what device this is, and
    /// component Awake order is undefined. Start runs after every Awake and
    /// before the first frame, so nothing flickers.
    private void Start() => SetOpen(false);

    private void Update()
    {
        if (PausePressed())
            SetOpen(!open);
    }

    /// Never leave the game stuck behind a menu that has been switched off.
    private void OnDisable()
    {
        if (open)
            SetOpen(false);
    }

    /// Escape, or Start on a pad. A press edge, because this toggles.
    private static bool PausePressed()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            return true;

        Gamepad pad = Gamepad.current;
        return pad != null && pad.startButton.wasPressedThisFrame;
    }

    public void SetOpen(bool value)
    {
        open = value;

        if (root != null)
            root.gameObject.SetActive(value);

        // The chip is only in the way while the menu is up, and only exists
        // on touch at all: on desktop there is a key for it and a dead button
        // would be clutter on top of the HUD.
        if (chip != null)
            chip.gameObject.SetActive(!value && touchControls != null && touchControls.IsTouchDevice);

        // Disabling the reader is what stops look, fire, movement and the
        // ability keys, and its own OnDisable releases the cursor. Remember
        // what it was rather than forcing it back on, because something else
        // -- a round end, the catalogue -- may have had it off already.
        if (player == null)
            return;

        if (value)
        {
            playerWasEnabled = player.enabled;
            player.enabled = false;
        }
        else
        {
            player.enabled = playerWasEnabled;
        }
    }

    // ------------------------------------------------------------- the screen

    private void Build()
    {
        var canvasObject = new GameObject("Pause Canvas", typeof(RectTransform));
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        // Above the HUD and above the catalogue, which draws at the HUD's own
        // order: a pause screen behind the thing it is pausing is the bug
        // NetLobbyUI's sortingOrder comment describes.
        canvas.sortingOrder = 600;

        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasObject.AddComponent<GraphicRaycaster>();

        RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();

        // Everything that is hidden together, so SetOpen toggles one object.
        root = Panel(canvasRect, "Pause Root", new Color(0f, 0f, 0f, 0.55f), raycast: true);
        Stretch(root, Vector2.zero, Vector2.zero);

        RectTransform panel = Panel(root, "Panel", panelColour, raycast: true);
        Anchor(panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(460f, 380f), Vector2.zero);

        TextMeshProUGUI title = Label(panel, "Title", 28f, TextAlignmentOptions.Center);
        title.color = accentColour;
        title.SetText("PAUSED");
        Anchor(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(-48f, 34f), new Vector2(0f, -24f));

        Button resume = MakeButton(panel, "Resume", "RESUME", accentColour, Color.black);
        Anchor(resume.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(-48f, 60f), new Vector2(0f, -76f));
        resume.onClick.AddListener(() => SetOpen(false));

        Button menu = MakeButton(panel, "Main Menu", "MAIN MENU", buttonColour, textColour);
        Anchor(menu.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(-48f, 60f), new Vector2(0f, -148f));
        menu.onClick.AddListener(() => SceneFlow.LoadMenu());

        Button quit = MakeButton(panel, "Quit", "QUIT", buttonColour, textColour);
        Anchor(quit.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(-48f, 60f), new Vector2(0f, -220f));
        quit.onClick.AddListener(SceneFlow.Quit);

        // The hit-zone option, and this is the place it actually earns its
        // keep: the menu opens over the game, so you can flick the zones on
        // while looking at the body you are unsure about and watch them
        // appear. Resuming is not required -- HitboxView listens for the
        // change and redraws where it stands.
        Button zones = MakeButton(panel, "Hit Zones", string.Empty, new Color(1f, 1f, 1f, 0.06f), textColour);
        Anchor(zones.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(-48f, 40f), new Vector2(0f, -296f));

        TextMeshProUGUI zoneCaption = zones.GetComponentInChildren<TextMeshProUGUI>();
        zoneCaption.fontSize = 19f;
        zoneCaption.color = new Color(textColour.r, textColour.g, textColour.b, 0.72f);
        WriteZoneCaption(zoneCaption);

        zones.onClick.AddListener(() =>
        {
            DebugOptions.ToggleHitZones();
            WriteZoneCaption(zoneCaption);
        });

        BuildChip(canvasRect);
    }

    /// The way in on touch, where there is no Escape key. Outside the root so
    /// it survives the root being hidden -- the same arrangement BuyMenu's
    /// GEAR button uses, and placed top-right because GEAR has top-left.
    private void BuildChip(RectTransform parent)
    {
        Button open = MakeButton(parent, "Menu Chip", "MENU", buttonColour, textColour);
        chip = open.GetComponent<RectTransform>();
        Anchor(chip, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(74f, 36f), new Vector2(-12f, -12f));
        open.onClick.AddListener(() => SetOpen(true));

        TextMeshProUGUI caption = chip.GetComponentInChildren<TextMeshProUGUI>();
        caption.fontSize = 16f;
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
