#if UNITYPB_FUSION
using System.Text;
using Fusion;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/*
 * Every body's health, on screen, in NetworkArena.
 *
 * This exists because shooting over a wire cannot otherwise be checked. The
 * debug HUD is a TestArena thing -- it hangs off the roster, the rounds and
 * the bots, none of which are networked yet -- so without something here you
 * can fire, and see a ball, and have no way of telling whether anything was
 * hurt. One number per body answers that, and the second number answers the
 * harder question: whether the damage crossed the wire or only happened on
 * the machine that fired.
 *
 * It reads Health, the plain component, and not NetHealth. That is the point
 * rather than a shortcut: on a client Health holds whatever NetHealth last
 * mirrored into it, so a number that moves here is proof the mirror works. A
 * readout wired to the networked property directly would have shown the right
 * answer whether or not the mirror did anything.
 *
 * Not a debug HUD and not wrapped in a development-build check, because it is
 * the only readout NetworkArena has. It goes when a real HUD arrives.
 */
public class NetHealthReadout : MonoBehaviour
{
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private Color textColour = new Color(0.92f, 0.95f, 1f);
    [SerializeField] private Color panelColour = new Color(0.05f, 0.07f, 0.1f, 0.72f);

    private TextMeshProUGUI label;
    private readonly StringBuilder text = new StringBuilder(256);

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
        panel.sizeDelta = new Vector2(330f, 220f);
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
}
#endif
