#if UNITYPB_FUSION
using UnityEngine;
using UnityEngine.UI;

/*
 * The on-screen controls for NetworkArena, so the networked game can be
 * played on a phone.
 *
 * TestArena has had these since the paintball project; NetworkArena had
 * nothing at all. Its only input path was NetInputCollector reading the mouse,
 * the keyboard and a pad, so on a phone you could join a session, spawn a
 * body, and then stand still in it.
 *
 * The widgets themselves are the same five components TestArena uses --
 * TouchMoveStick, TouchLookArea, two TouchHoldButtons and a third for crouch,
 * with TouchControls deciding whether any of it belongs on screen. Nothing
 * here is a networked copy of them. What is new is only the arrangement, and
 * that NetInputCollector pulls the values into the tick's input instead of
 * PlayerInputReader pushing them at a state machine.
 *
 * It builds its own canvas in Awake, which is the house pattern in this scene
 * rather than a shortcut: NetLobbyUI and NetTestHud both do it, and so does
 * BuyMenu over in TestArena. The reasons are the ones in BuyMenu -- every
 * scene here is generated and thrown away, so there is nothing to gain from
 * making the layout inspectable, and a builder laying this out would have to
 * be kept in step with the widget set by hand.
 *
 * Child order is *not* load-bearing here, which is the one way this is simpler
 * than TestArena's HUD. There are no cover markers and no ability tiles to
 * lose a tap to, so the stack is only "buttons above surfaces". See
 * TouchControls for what that constraint costs when it does apply.
 */
public class NetTouchHud : MonoBehaviour
{
    [Tooltip("Auto puts the controls on screen only on a touch device. Always is how you try them on a desktop without a build.")]
    [SerializeField] private TouchControls.Mode mode = TouchControls.Mode.Auto;

    [Tooltip("How far a drag the full height of the screen turns you.")]
    [SerializeField] private float lookDegreesPerScreenHeight = 180f;

    [Tooltip("Optional. Found at Start if left empty; only used to tell whether there is a body to drive.")]
    [SerializeField] private NetLauncher launcher;

    [SerializeField] private Color buttonColour = new Color(1f, 1f, 1f, 0.3f);
    [SerializeField] private Color handleColour = new Color(1f, 1f, 1f, 0.35f);

    public TouchControls Controls { get; private set; }
    public TouchMoveStick Stick { get; private set; }
    public TouchLookArea LookArea { get; private set; }
    public TouchHoldButton Fire { get; private set; }
    public TouchHoldButton Jump { get; private set; }
    public TouchHoldButton Crouch { get; private set; }

    /// Whether this is a touch device at all, resolved once by TouchControls.
    public bool IsTouchDevice => Controls != null && Controls.IsTouchDevice;

    private void Awake()
    {
        // uGUI needs an EventSystem with the new Input System's module or
        // nothing is clickable, and the old module throws outright under
        // activeInputHandler: 1. Known risk 6; Core has the one-liner.
        UIInputBootstrap.EnsureEventSystem();

        Build();
    }

    private void Start()
    {
        if (launcher == null)
            launcher = FindAnyObjectByType<NetLauncher>();

        Refresh();
    }

    /// The controls come and go with having a body to drive.
    ///
    /// Not cosmetic. They are deactivated rather than faded, so while the
    /// lobby is up the look surface is not there to swallow a tap meant for
    /// HOST or QUIT -- and on touch there is no Escape key, so the lobby's
    /// buttons are the only way out of a session.
    private void Update() => Refresh();

    private void Refresh()
    {
        if (Controls == null || !Controls.IsTouchDevice)
            return;

        bool playing = NetPlayer.Local != null && (launcher == null || !launcher.MenuOpen);

        if (Controls.Shown != playing)
            Controls.SetShown(playing);
    }

    // ------------------------------------------------------------ the screen

    /// Builds the canvas with everything deactivated, wires it, and only then
    /// switches it on.
    ///
    /// The order matters and is the one thing here that is easy to get wrong.
    /// A component's Awake runs the moment AddComponent is called on an
    /// *active* object, so a field assigned afterwards is assigned too late:
    /// TouchHoldButton caches its idle colour from `tint` in Awake, and a
    /// button wired after the fact goes transparent the first time it is
    /// released. TouchControls is worse -- it resolves IsTouchDevice from
    /// `mode` in Awake, so a mode set afterwards is simply ignored.
    ///
    /// The editor builders never meet this, because AddComponent in edit mode
    /// runs no Awake at all and the values are serialised before play. A HUD
    /// put together at runtime has to arrange the same order by hand, and
    /// building the subtree inactive is how.
    private void Build()
    {
        var canvasObject = new GameObject("Touch Canvas", typeof(RectTransform));
        canvasObject.transform.SetParent(transform, false);
        canvasObject.SetActive(false);

        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        // Under the readout (400) and the lobby (500). The crosshair belongs
        // over the thumb surfaces, and controls above the lobby would make it
        // untappable -- which is the bug this scene already had once, with the
        // cursor instead of a finger.
        canvas.sortingOrder = 300;

        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasObject.AddComponent<GraphicRaycaster>();

        RectTransform root = canvasObject.GetComponent<RectTransform>();

        // Surfaces first, buttons after: uGUI picks the later sibling, so a
        // button overlapping a surface wins the tap. Fire sits in the bottom
        // right of the look area, so that overlap is not hypothetical.
        LookArea = BuildLookArea(root);
        Stick = BuildStick(root);

        Fire = BuildButton(root, "Fire Button", new Vector2(1f, 0f), new Vector2(150f, 150f), new Vector2(-40f, 40f));
        Jump = BuildButton(root, "Jump Button", new Vector2(1f, 0f), new Vector2(110f, 110f), new Vector2(-60f, 210f));
        Crouch = BuildButton(root, "Crouch Button", new Vector2(0f, 0.5f), new Vector2(120f, 120f), new Vector2(40f, 0f));

        Controls = canvasObject.AddComponent<TouchControls>();
        Set(Controls, "mode", mode);
        Set(Controls, "controls", new[]
        {
            LookArea.gameObject,
            Stick.gameObject,
            Fire.gameObject,
            Jump.gameObject,
            Crouch.gameObject,
        });

        canvasObject.SetActive(true);

        // Off until there is a body. Refresh does this from Start onwards, but
        // Start is a frame away and the lobby is on screen now.
        Controls.SetShown(false);
    }

    /// The right half, full height: the finger that aims is the one not on the
    /// stick. A transparent Image is the drag surface -- it has to be a Graphic
    /// to be raycast at all, and an alpha of zero still is.
    private TouchLookArea BuildLookArea(RectTransform parent)
    {
        RectTransform rect = Surface(parent, "Touch Look Area", new Vector2(0.5f, 0f), Vector2.one);
        TouchLookArea area = rect.gameObject.AddComponent<TouchLookArea>();
        Set(area, "degreesPerScreenHeight", lookDegreesPerScreenHeight);
        return area;
    }

    /// The left half, full height. The stick plants itself wherever the thumb
    /// lands rather than sitting in a corner, which is why it is a half-screen
    /// area and not a small circle -- and why crouch is at mid height on the
    /// edge rather than in the bottom corner where that thumb rests.
    private TouchMoveStick BuildStick(RectTransform parent)
    {
        RectTransform rect = Surface(parent, "Touch Move Stick", Vector2.zero, new Vector2(0.5f, 1f));

        var handle = new GameObject("Handle", typeof(RectTransform)).GetComponent<RectTransform>();
        handle.SetParent(rect, false);
        handle.anchorMin = new Vector2(0.5f, 0.5f);
        handle.anchorMax = new Vector2(0.5f, 0.5f);
        handle.pivot = new Vector2(0.5f, 0.5f);
        handle.sizeDelta = new Vector2(80f, 80f);

        Image handleImage = handle.gameObject.AddComponent<Image>();
        handleImage.color = handleColour;
        handleImage.raycastTarget = false;

        // Visible only while a finger is down, and TouchMoveStick is what
        // shows it.
        handle.gameObject.SetActive(false);

        TouchMoveStick stick = rect.gameObject.AddComponent<TouchMoveStick>();
        Set(stick, "handle", handle);
        return stick;
    }

    private static RectTransform Surface(RectTransform parent, string name, Vector2 anchorMin, Vector2 anchorMax)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.pivot = new Vector2(0.5f, 0.5f);

        Image surface = rect.gameObject.AddComponent<Image>();
        surface.color = new Color(0f, 0f, 0f, 0f);
        surface.raycastTarget = true;
        return rect;
    }

    private TouchHoldButton BuildButton(RectTransform parent, string name, Vector2 anchor, Vector2 size, Vector2 offset)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.sizeDelta = size;
        rect.anchoredPosition = offset;

        Image image = rect.gameObject.AddComponent<Image>();
        image.color = buttonColour;
        image.raycastTarget = true;

        TouchHoldButton button = rect.gameObject.AddComponent<TouchHoldButton>();
        Set(button, "tint", image);
        return button;
    }

    /// Writes a private serialised field on a component this has just created,
    /// before that component's Awake has had a chance to read it.
    ///
    /// Reflection, which the house rules forbid in *editor* code -- known risk
    /// 2, where a SerializedObject is both available and the only safe way,
    /// and where setting a C# property by reflection once broke a builder
    /// outright. None of that applies here: there is no SerializedObject at
    /// runtime, nothing built here is ever serialised, and the alternative is
    /// a public setter on four widgets for the benefit of one caller.
    ///
    /// Fields only, never properties, which is the half of risk 2 that does
    /// still apply.
    private static void Set(Object target, string field, object value)
    {
        var info = target.GetType().GetField(field,
            System.Reflection.BindingFlags.Instance
            | System.Reflection.BindingFlags.Public
            | System.Reflection.BindingFlags.NonPublic);

        if (info == null)
        {
            Debug.LogError($"NetTouchHud: {target.GetType().Name} has no field '{field}', so it is "
                + "left at its default and this control will misbehave. A rename needs following "
                + "through to here.", target);
            return;
        }

        info.SetValue(target, value);
    }
}
#endif
