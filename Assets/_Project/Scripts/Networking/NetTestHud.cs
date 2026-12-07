#if UNITYPB_FUSION
using System.Text;
using Fusion;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/*
 * NetworkArena's whole HUD: a crosshair, and every body's health.
 *
 * Both halves exist because shooting over a wire could not otherwise be
 * checked. The debug HUD is a TestArena thing -- it hangs off the roster, the
 * rounds and the bots, none of which are networked -- so this arena had no
 * readout of any kind and no reticle either.
 *
 * The crosshair is not decoration. The marker is a projectile with a real
 * arc: 60 m/s under full gravity drops 0.55 m over 20 m and 1.2 m over 30 m,
 * and this field is 30 x 50 m. Aiming a weapon like that by guessing at the
 * middle of the screen is not aiming, and "some shots do not register" is
 * what it feels like from the inside.
 *
 * The health list reads Health, the plain component, and not NetHealth. That
 * is the point rather than a shortcut: on a client Health holds whatever
 * NetHealth last mirrored into it, so a number that moves there is proof the
 * mirror works. A readout wired to the networked property directly would have
 * shown the right answer whether or not the mirror did anything.
 *
 * Not wrapped in a development-build check, because it is the only HUD there
 * is. It goes when a real one arrives.
 */
public class NetTestHud : MonoBehaviour
{
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private Color textColour = new Color(0.92f, 0.95f, 1f);
    [SerializeField] private Color panelColour = new Color(0.05f, 0.07f, 0.1f, 0.72f);

    [Tooltip("The crosshair. Pale rather than white so it reads against the sky and the ground both.")]
    [SerializeField] private Color crosshairColour = new Color(0.95f, 0.95f, 0.9f, 0.85f);

    private TextMeshProUGUI label;
    private readonly StringBuilder text = new StringBuilder(256);

    private NetPlayer countsOwner;
    private NetMarker countsMarker;

    private void Awake()
    {
        var canvasObject = new GameObject("Readout Canvas", typeof(RectTransform));
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        // Under the lobby's 500, so the lobby covers this rather than the
        // other way round.
        canvas.sortingOrder = 400;

        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        // No GraphicRaycaster at all: there is nothing here to press, and a
        // raycaster over the whole top-right corner would eat taps meant for
        // whatever is behind it.
        RectTransform root = canvasObject.GetComponent<RectTransform>();

        RectTransform panel = new GameObject("Panel", typeof(RectTransform)).GetComponent<RectTransform>();
        panel.SetParent(root, false);
        Image image = panel.gameObject.AddComponent<Image>();
        image.color = panelColour;
        image.raycastTarget = false;

        panel.anchorMin = new Vector2(1f, 1f);
        panel.anchorMax = new Vector2(1f, 1f);
        panel.pivot = new Vector2(1f, 1f);
        panel.sizeDelta = new Vector2(360f, 268f);
        panel.anchoredPosition = new Vector2(-24f, -24f);

        label = new GameObject("Health", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        label.rectTransform.SetParent(panel, false);

        TMP_FontAsset resolved = font != null ? font : TMP_Settings.defaultFontAsset;
        if (resolved != null)
            label.font = resolved;

        label.fontSize = 22f;
        label.alignment = TextAlignmentOptions.TopLeft;
        label.color = textColour;
        label.raycastTarget = false;

        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = new Vector2(14f, 12f);
        label.rectTransform.offsetMax = new Vector2(-14f, -12f);
        BuildCrosshair(root);
    }

    /// Four short bars around a gap, rather than a dot or a cross.
    ///
    /// The gap is the point: a solid mark covers the thing you are shooting
    /// at, and at these ranges the target is small on screen. Bars also give
    /// the eye a centre to judge "a bit above" by, which this weapon needs --
    /// see the drop numbers at the top of this file.
    ///
    /// Boxes rather than a sprite, like every other image in this project.
    private void BuildCrosshair(RectTransform root)
    {
        RectTransform centre = new GameObject("Crosshair", typeof(RectTransform)).GetComponent<RectTransform>();
        centre.SetParent(root, false);
        centre.anchorMin = new Vector2(0.5f, 0.5f);
        centre.anchorMax = new Vector2(0.5f, 0.5f);
        centre.pivot = new Vector2(0.5f, 0.5f);
        centre.sizeDelta = Vector2.zero;
        centre.anchoredPosition = Vector2.zero;

        const float gap = 7f;
        const float length = 11f;
        const float thickness = 2f;

        Bar(centre, "Up", new Vector2(thickness, length), new Vector2(0f, gap + length * 0.5f));
        Bar(centre, "Down", new Vector2(thickness, length), new Vector2(0f, -(gap + length * 0.5f)));
        Bar(centre, "Left", new Vector2(length, thickness), new Vector2(-(gap + length * 0.5f), 0f));
        Bar(centre, "Right", new Vector2(length, thickness), new Vector2(gap + length * 0.5f, 0f));
    }

    private void Bar(RectTransform parent, string name, Vector2 size, Vector2 position)
    {
        RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;

        Image image = rect.gameObject.AddComponent<Image>();
        image.color = crosshairColour;
        image.raycastTarget = false;
    }

    /// Rebuilt once a frame rather than on a change, because there is nothing
    /// to hang a change event off: Health raises an event when a body is
    /// eliminated and says nothing when it merely loses points. A handful of
    /// bodies and one SetText a frame is not worth a subscription to fix.
    private void Update()
    {
        text.Clear();

        // Which peer this is, because it changes what a wrong number means.
        // Damage is the host's to decide, so a hit that the host disagrees
        // with shows up only on a client -- and a bug that only bites a
        // client is invisible if you cannot tell which one you are looking at.
        NetworkRunner runner = FindAnyObjectByType<NetworkRunner>();
        if (runner != null && runner.IsRunning)
        {
            text.Append(runner.IsServer ? "HOST" : "CLIENT")
                .Append("   proto ")
                .Append(NetVersion.Protocol)
                .Append('\n');
        }

        AppendShots(text);

        Health[] bodies = FindObjectsByType<Health>(FindObjectsSortMode.None);

        if (bodies.Length == 0)
        {
            text.Append("no bodies");
        }
        else
        {
            foreach (Health body in bodies)
            {
                text.Append(body.transform.name)
                    .Append("  ")
                    .Append(Mathf.CeilToInt(body.Current))
                    .Append('/')
                    .Append(Mathf.CeilToInt(body.Max));

                if (body.IsEliminated)
                    text.Append("  OUT");

                text.Append('\n');
            }
        }

        label.SetText(text);
    }

    /// The local shooter's own tally against the host's.
    ///
    /// Health alone cannot diagnose "it registers, but not every shot": five
    /// numbers that each went down by twenty say nothing about the fifteen
    /// shots that did not. The comparison is the whole point --
    ///
    ///   you 20, host 20, 4 hit    the host's cast disagrees with yours
    ///   you 20, host 6            the input never reached the host
    ///   host 20 struck, 4 hit     the shots are landing on something else
    ///   DROPPED                   the buffer filled; the shot never flew
    ///
    /// Only the local body's, because the local body is the only one whose
    /// own count this machine has. The host sees its own two halves agree by
    /// definition, which is itself worth knowing: a disagreement there would
    /// mean something far stranger than a missed shot.
    private void AppendShots(StringBuilder into)
    {
        NetMarker marker = LocalMarker();
        if (marker == null)
            return;

        into.Append("you   ").Append(marker.LocalFired).Append(" fired   ")
            .Append(marker.LocalLanded).Append(" hit\n");

        into.Append("host  ").Append(marker.HostFired).Append(" fired   ")
            .Append(marker.HostStruck).Append(" struck   ")
            .Append(marker.HostLanded).Append(" hit");

        // Only once it has happened. A zero every frame is one more number to
        // read past, and a non-zero one is a different fault from all three
        // above.
        if (marker.HostDropped > 0)
            into.Append("   ").Append(marker.HostDropped).Append(" DROPPED");

        into.Append('\n');

        // And what it struck, which is the question "struck but did not hit"
        // raises next. Three lines in NetMarker that would have found the KCC
        // collider bug in ten seconds rather than three rounds of guessing.
        //
        // Host only, because it is the host's own reading and is not on the
        // wire -- so on a client it would be a permanent "last -", one more
        // dead line to read past.
        string struck = marker.LastStruck;
        if (!string.IsNullOrEmpty(struck) && struck != "-")
            into.Append("last  ").Append(struck).Append('\n');
    }

    /// Cached against the body it came from, so a respawned body picks up the
    /// new marker and an ordinary frame costs no GetComponent.
    private NetMarker LocalMarker()
    {
        NetPlayer local = NetPlayer.Local;

        if (local == null)
        {
            countsOwner = null;
            countsMarker = null;
            return null;
        }

        if (countsOwner != local)
        {
            countsOwner = local;
            countsMarker = local.GetComponent<NetMarker>();
        }

        return countsMarker;
    }
}
#endif
