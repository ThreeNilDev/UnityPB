#if UNITYPB_FUSION
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/*
 * The local player's HUD for NetworkArena: the health bar, the essence meter
 * and the four ability tiles.
 *
 * It was NetAbilityHud until it grew the health bar, which made the name
 * narrower than the file. Renamed 2026-12-13 rather than left to set, because
 * CLAUDE.md already records what happened the last time a name stopped
 * describing the thing: the paintball vocabulary now has GUIDs and serialised
 * field names hanging off it.
 *
 * TestArenaBuilder lays these out into its scene and wires each one to the
 * player it also built. Nothing can do that here: these bodies come out of
 * NetworkRunner.Spawn at runtime, so a scene object cannot hold a reference to
 * the loadout or the pool. The HUD therefore builds itself and rebinds when a
 * local body appears -- the same arrangement NetTouchHud uses, and the same
 * reason NetMarker finds the splat pool for itself.
 *
 * The widgets are the real ones. EssenceMeter and AbilitySlotTile are the
 * components from TestArena with one new method each, so the pips, the two
 * price rows and the colour for "cannot afford that" come across rather than
 * being approximated. What is different is only who tells them what to draw.
 *
 * **It builds in Start, not Awake, and that is load-bearing.** AbilitySlotTile
 * reads TouchControls in its own Awake to decide whether to show the key
 * digit, and TouchControls does not exist until NetTouchHud has built it --
 * also in Awake, in an order Unity does not define. Start runs after every
 * Awake, so by then the answer exists. Inside Build the subtree is assembled
 * deactivated, wired, and switched on once, because AddComponent on an active
 * object runs Awake immediately and a field set afterwards is set too late.
 * That trap is written up in full on NetTouchHud.
 *
 * **On touch the tile is the button, and the press goes on the wire as a
 * button rather than into the loadout.** AbilitySlotTile.OnPointerDown
 * latches into AbilityLoadout, which is right in TestArena and does nothing
 * here: the networked loadout is driven from the tick and its FixedUpdate
 * never runs. So each tile also carries a TouchHoldButton that
 * NetInputCollector reads into NetButton.Ability1..4, exactly as it reads
 * fire, jump and crouch. The button carries no tint, so it is pure input and
 * does not fight the tile for the colour.
 */
public class NetPlayerHud : MonoBehaviour
{
    [Tooltip("Optional. Labels fall back to TextMesh Pro's default font without it.")]
    [SerializeField] private TMP_FontAsset font;

    [Tooltip("Optional. Found at Start if left empty; only used to hide the HUD while the lobby has control.")]
    [SerializeField] private NetLauncher launcher;

    /// Ten pips against a 100 pool, so one pip is ten essence: Teleport costs
    /// two and Wired Reflexes locks two and a half.
    private const int PipCount = 10;

    private GameObject canvasObject;
    private EssenceMeter meter;
    private AbilitySlotTile[] tiles;
    private HealthBar healthBar;
    private TouchHoldButton[] buttons;
    private WeaponTile weaponTile;
    private TouchHoldButton weaponButton;
    private NetPlayer bound;
    private bool reported;

    /// "OUT -- back in 3", across the middle of the screen while you are
    /// waiting. Without it, being out is a body that will not move and no
    /// reason given, which is how Chris read it: "nothing happens in the game
    /// and the player has to leave to rejoin". Saying when you are coming
    /// back is most of the difference between a rule and a bug.
    private TextMeshProUGUI outLabel;
    private NetRespawn boundRespawn;
    private string shownOut;

    /// The four tile buttons, in slot order, for NetInputCollector. Null
    /// until Start has built them.
    public TouchHoldButton[] Buttons => buttons;

    /// The weapon tile's button, for NetInputCollector. Same arrangement as
    /// the ability tiles: the tile draws and this is what travels, because
    /// WeaponTile.OnPointerDown calls Swap, which is a request this body does
    /// not own -- the host decides what is in its hands.
    public TouchHoldButton WeaponButton => weaponButton;

    private void Start()
    {
        if (launcher == null)
            launcher = FindAnyObjectByType<NetLauncher>();

        UIInputBootstrap.EnsureEventSystem();
        Build();
        Refresh();
    }

    private void Update() => Refresh();

    /// Follows whichever body is local, and hides the lot when there is none.
    ///
    /// Rebinding is done on change rather than every frame because Bind is a
    /// write and the common case is that nothing has changed. Hiding while the
    /// menu is open matters on touch for the same reason NetTouchHud's
    /// controls do: the lobby's LEAVE button is the only way out of a session
    /// and a tile over it would swallow the tap.
    private void Refresh()
    {
        if (canvasObject == null)
            return;

        NetPlayer local = NetPlayer.Local;
        bool playing = local != null && (launcher == null || !launcher.MenuOpen);

        if (local != bound)
        {
            bound = local;
            Rebind(local);
            ReportOnce(local);
        }

        if (canvasObject.activeSelf != playing)
            canvasObject.SetActive(playing);

        RefreshOutLabel();
    }

    /// Written only when the text changes, never per frame: setting text
    /// rebuilds the mesh, and this is a whole second at a time.
    private void RefreshOutLabel()
    {
        if (outLabel == null)
            return;

        string line = null;
        if (boundRespawn != null && boundRespawn.WaitingToRespawn)
        {
            // Ceil, so the last second reads "1" rather than "0" for the
            // whole of it. Counting to zero and then waiting is the thing
            // that makes a countdown feel broken.
            int seconds = Mathf.CeilToInt(boundRespawn.SecondsUntilRespawn);
            line = seconds > 0 ? $"OUT  —  back in {seconds}" : "OUT";
        }

        if (line == shownOut)
            return;

        shownOut = line;
        outLabel.gameObject.SetActive(line != null);

        if (line != null)
            outLabel.SetText(line);
    }

    /// Says once, the first time there is a body to draw for, what it found.
    ///
    /// Here because "the HUD is not showing" has at least four causes that
    /// look identical from in front of the screen -- it was never built, it
    /// was built and hidden, it was built and bound to nothing, or the body
    /// has no pool to bind to -- and guessing between them cost a round
    /// already. Same argument as NetMarker's shot counters: a fix for
    /// something invisible should leave behind a way to see it.
    private void ReportOnce(NetPlayer local)
    {
        if (reported || local == null)
            return;

        reported = true;
        Debug.Log(
            $"NetPlayerHud: body {local.name}, "
            + $"meter {(meter != null ? "built" : "MISSING")}, "
            + $"tiles {(tiles != null ? tiles.Length : 0)}, "
            + $"pool {(local.GetComponent<Essence>() != null ? "found" : "MISSING")}, "
            + $"loadout {(local.GetComponent<AbilityLoadout>() != null ? "found" : "MISSING")}, "
            + $"health bar {(healthBar != null ? "built" : "MISSING")}, "
            + $"menu {(launcher != null && launcher.MenuOpen)}.", this);
    }

    private void Rebind(NetPlayer local)
    {
        AbilityLoadout loadout = local != null ? local.GetComponent<AbilityLoadout>() : null;
        Essence pool = local != null ? local.GetComponent<Essence>() : null;

        if (meter != null)
            meter.Bind(pool);

        if (healthBar != null)
            healthBar.Bind(local != null ? local.GetComponent<Health>() : null);

        boundRespawn = local != null ? local.GetComponent<NetRespawn>() : null;

        if (weaponTile != null)
            weaponTile.Bind(local != null ? local.GetComponent<WeaponSlots>() : null);

        if (tiles == null)
            return;

        for (int i = 0; i < tiles.Length; i++)
        {
            if (tiles[i] != null)
                tiles[i].Bind(loadout);
        }
    }

    // ------------------------------------------------------------- building

    private void Build()
    {
        // Created *with* a RectTransform, as both the other runtime HUDs in
        // this scene are. Canvas carries RequireComponent(RectTransform), so
        // AddComponent would bring one along -- but then the root has to be
        // got at by casting transform, and a cast that depends on a
        // RequireComponent having already fired is a worse way to say the
        // same thing. Ask for it up front and there is nothing to cast.
        canvasObject = new GameObject("Ability Canvas", typeof(RectTransform));
        canvasObject.transform.SetParent(transform, false);

        // Deactivated for the whole of this method. See the header.
        canvasObject.SetActive(false);

        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        // Above the touch surfaces at 300, so a tile takes the tap rather than
        // the look area under it; below the readout at 400 and the lobby at
        // 500. That ordering is the runtime version of TestArena's
        // load-bearing canvas child order.
        canvas.sortingOrder = 350;

        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObject.AddComponent<GraphicRaycaster>();

        RectTransform root = canvasObject.GetComponent<RectTransform>();

        TouchControls controls = FindAnyObjectByType<NetTouchHud>()?.Controls;

        meter = BuildMeter(root);
        healthBar = BuildHealthBar(root);

        // Above the middle rather than dead centre, so it is not sitting on
        // the crosshair of the body you are about to become again.
        outLabel = Label(root, "Out Notice", 46f, TextAlignmentOptions.Center,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(760f, 60f), new Vector2(0f, 150f));
        outLabel.color = new Color(1f, 0.45f, 0.4f, 0.95f);
        outLabel.gameObject.SetActive(false);

        tiles = new AbilitySlotTile[4];
        buttons = new TouchHoldButton[4];
        for (int i = 0; i < tiles.Length; i++)
            tiles[i] = BuildTile(root, i, controls, out buttons[i]);

        weaponTile = BuildWeaponTile(root, controls, out weaponButton);

        canvasObject.SetActive(true);
    }

    /// Bottom-centre, which is TestArena's geometry to the pixel: 360 x 18 at
    /// y 44, a track with a fill over it, quarter marks, and the number to the
    /// right.
    ///
    /// Bottom-centre and not bottom-right, where the source puts it and where
    /// hud-reference.md element 9 says it belongs, because on touch
    /// bottom-right is fire and jump. **Bottom-centre is empty on both
    /// devices, so one layout serves both** -- which is the whole reason it
    /// can be copied across unchanged.
    ///
    /// Nothing here is a raycast target. The bar's left half lies over the
    /// touch stick's rect, and this canvas is above the controls, so a bar
    /// that took raycasts would eat the thumb that drives the body.
    private HealthBar BuildHealthBar(RectTransform parent)
    {
        RectTransform rect = Rect("Health Bar", parent,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(360f, 18f), new Vector2(0f, 44f));

        // The track: what is left of you is drawn over this, so the track
        // showing through *is* the damage taken. One image rather than a
        // second driven fill.
        Image track = rect.gameObject.AddComponent<Image>();
        track.color = new Color(0.5f, 0.12f, 0.12f, 0.45f);
        track.raycastTarget = false;

        RectTransform fill = Rect("Fill", rect,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        fill.offsetMin = Vector2.zero;
        fill.offsetMax = Vector2.zero;
        Image fillImage = fill.gameObject.AddComponent<Image>();
        fillImage.raycastTarget = false;

        // Quarter marks, over the fill so they stay readable at any health.
        // They turn "about half" into "two more of those", which is what a bar
        // cannot say on its own. Parented after the fill because uGUI draws
        // later siblings on top.
        for (int i = 1; i < 4; i++)
        {
            RectTransform tick = new GameObject($"Tick {i}", typeof(RectTransform))
                .GetComponent<RectTransform>();
            tick.SetParent(rect, false);
            tick.anchorMin = new Vector2(i / 4f, 0f);
            tick.anchorMax = new Vector2(i / 4f, 1f);
            tick.pivot = new Vector2(0.5f, 0.5f);
            tick.sizeDelta = new Vector2(2f, -6f);
            tick.anchoredPosition = Vector2.zero;

            Image tickImage = tick.gameObject.AddComponent<Image>();
            tickImage.color = new Color(0f, 0f, 0f, 0.35f);
            tickImage.raycastTarget = false;
        }

        // The number, to the right of the bar rather than on it: a label over
        // a bar that changes colour under it is the one place this HUD would
        // have to fight itself for contrast.
        TextMeshProUGUI points = Label(rect, "Points", 22f, TextAlignmentOptions.MidlineLeft,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(70f, 28f), new Vector2(12f, 0f));

        HealthBar built = rect.gameObject.AddComponent<HealthBar>();
        RuntimeWire.Set(built, "fill", fill);
        RuntimeWire.Set(built, "fillImage", fillImage);
        RuntimeWire.Set(built, "label", points);
        return built;
    }

    /// Top-left, matching TestArena. Not the source's bottom-left, which on
    /// touch is the stick and crouch.
    private EssenceMeter BuildMeter(RectTransform parent)
    {
        RectTransform rect = Rect("Essence Meter", parent,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(26f, 270f), new Vector2(44f, -44f));

        Image[] pips = new Image[PipCount];
        for (int i = 0; i < PipCount; i++)
        {
            RectTransform pip = new GameObject($"Pip {i + 1}", typeof(RectTransform))
                .GetComponent<RectTransform>();
            pip.SetParent(rect, false);

            // Anchored by fraction of the column, so the meter keeps its
            // proportions at any size or aspect. Index 0 is the bottom, which
            // is the order EssenceMeter fills them in.
            pip.anchorMin = new Vector2(0f, i / (float)PipCount);
            pip.anchorMax = new Vector2(1f, (i + 1) / (float)PipCount);
            pip.offsetMin = new Vector2(0f, 3f);
            pip.offsetMax = new Vector2(0f, -3f);

            Image image = pip.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            pips[i] = image;
        }

        EssenceMeter built = rect.gameObject.AddComponent<EssenceMeter>();
        RuntimeWire.Set(built, "pips", pips);
        return built;
    }

    /// A column up the right edge above jump, clearing NetTouchHud's jump
    /// button, whose top edge is around y 265.
    /// What you are holding, directly above the health bar. TestArena's
    /// geometry to the pixel, for the reason the health bar is: two scenes
    /// whose HUDs disagree about where a thing lives are two HUDs.
    ///
    /// Bottom-centre rather than the source's bottom-right, because on a
    /// phone that corner is fire, jump and four ability tiles. See
    /// TestArenaBuilder, where the same rect is argued out.
    private WeaponTile BuildWeaponTile(RectTransform parent, TouchControls controls, out TouchHoldButton button)
    {
        RectTransform rect = Rect("Weapon Tile", parent,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(220f, 40f), new Vector2(0f, 72f));

        Image face = rect.gameObject.AddComponent<Image>();
        face.color = new Color(1f, 0.72f, 0.26f, 0.5f);

        TextMeshProUGUI nameLabel = Label(rect, "Name", 20f, TextAlignmentOptions.MidlineLeft,
            new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
            new Vector2(-52f, 0f), new Vector2(6f, 0f));

        TextMeshProUGUI keyLabel = Label(rect, "Key", 16f, TextAlignmentOptions.MidlineRight,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(34f, 28f), new Vector2(-10f, 0f));
        keyLabel.SetText("X");

        // The tap target, as on the ability tiles. No tint of its own, so it
        // is pure input and does not fight WeaponTile for the colour.
        button = rect.gameObject.AddComponent<TouchHoldButton>();

        WeaponTile tile = rect.gameObject.AddComponent<WeaponTile>();
        RuntimeWire.Set(tile, "tile", face);
        RuntimeWire.Set(tile, "nameLabel", nameLabel);
        RuntimeWire.Set(tile, "keyLabel", keyLabel);
        RuntimeWire.Set(tile, "touchControls", controls);
        return tile;
    }

    private AbilitySlotTile BuildTile(RectTransform parent, int index, TouchControls controls, out TouchHoldButton button)
    {
        RectTransform rect = Rect($"Ability Slot {index + 1}", parent,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            TouchLayout.AbilityTileSize, TouchLayout.AbilityTileOffset(index));

        Image face = rect.gameObject.AddComponent<Image>();

        // The bracket, outside the face on the left so it does not eat into
        // the tap target. Tinted with the tile by AbilitySlotTile.
        RectTransform frameRect = Rect("Bracket", rect,
            new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 0.5f),
            new Vector2(7f, 0f), new Vector2(-6f, 0f));
        Image frame = frameRect.gameObject.AddComponent<Image>();
        frame.raycastTarget = false;

        // Which key this slot answers to. AbilitySlotTile hides it on touch,
        // where the tile is the button and a digit would name a control the
        // player has not got.
        TextMeshProUGUI key = Label(rect, "Key", 15f, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(22f, 22f), new Vector2(6f, -4f));
        key.color = new Color(1f, 1f, 1f, 0.55f);
        key.SetText((index + 1).ToString());

        // The ability name, out to the left and right-aligned, so every name
        // ends at the same place however long it is.
        TextMeshProUGUI label = Label(rect, "Name", 19f, TextAlignmentOptions.MidlineRight,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(260f, 30f), new Vector2(-18f, 0f));

        Image[] costPips = PipRow(rect, "Cost", 14f);
        Image[] reservePips = PipRow(rect, "Reserve", 25f);

        // On only while a sustained ability is running. Never a raycast
        // target: it sits over the tile and would eat the tap meant for it.
        RectTransform markRect = Rect("Running", rect,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(24f, 24f), new Vector2(0f, 6f));
        Image mark = markRect.gameObject.AddComponent<Image>();
        mark.color = new Color(1f, 0.95f, 0.85f, 0.95f);
        mark.raycastTarget = false;

        // Input, and nothing else. No tint is wired, so it does not fight
        // AbilitySlotTile for the face's colour.
        button = rect.gameObject.AddComponent<TouchHoldButton>();

        AbilitySlotTile tile = rect.gameObject.AddComponent<AbilitySlotTile>();
        RuntimeWire.Set(tile, "slotIndex", index);
        RuntimeWire.Set(tile, "tile", face);
        RuntimeWire.Set(tile, "frame", frame);
        RuntimeWire.Set(tile, "runningMark", mark);
        RuntimeWire.Set(tile, "meter", meter);
        RuntimeWire.Set(tile, "costPips", costPips);
        RuntimeWire.Set(tile, "reservePips", reservePips);
        RuntimeWire.Set(tile, "keyLabel", key);
        RuntimeWire.Set(tile, "nameLabel", label);
        RuntimeWire.Set(tile, "touchControls", controls);
        return tile;
    }

    private static Image[] PipRow(RectTransform parent, string name, float fromBottom)
    {
        Image[] pips = new Image[4];
        for (int i = 0; i < pips.Length; i++)
        {
            RectTransform rect = Rect($"{name} {i + 1}", parent,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(7f, 7f), new Vector2(9f + i * 10f, fromBottom));

            Image image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.enabled = false;
            pips[i] = image;
        }

        return pips;
    }

    private TextMeshProUGUI Label(
        RectTransform parent, string name, float size, TextAlignmentOptions align,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
        Vector2 sizeDelta, Vector2 position)
    {
        RectTransform rect = Rect(name, parent, anchorMin, anchorMax, pivot, sizeDelta, position);

        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null)
            text.font = font;
        text.fontSize = size;
        text.alignment = align;
        text.textWrappingMode = TextWrappingModes.NoWrap;

        // Never a raycast target. An ability name is a wide invisible
        // rectangle lying across the touch look area, and it would swallow
        // the drag that turns the body.
        text.raycastTarget = false;
        return text;
    }

    private static RectTransform Rect(
        string name, RectTransform parent,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
        Vector2 sizeDelta, Vector2 position)
    {
        RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.sizeDelta = sizeDelta;
        rect.anchoredPosition = position;
        return rect;
    }
}
#endif
