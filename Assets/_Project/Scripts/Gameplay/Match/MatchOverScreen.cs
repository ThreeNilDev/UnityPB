using UnityEngine;
using UnityEngine.UI;

/*
 * Shown when the match ends: who won, the final score, and a button to play
 * again. Without it the game simply stopped starting rounds, and on a phone
 * nothing said why.
 *
 * Talks only through events. MatchEnded shows it, RoundStarted hides it, and
 * "Play again" raises MatchRestartRequested, so it can be swapped for a
 * designed screen later without touching the match code.
 *
 * Built at runtime, so the only setup is adding the component.
 */
public class MatchOverScreen : MonoBehaviour
{
    private const int SortingOrder = 500; // above the game's UI, below the debug menu

    [SerializeField]
    private Color redColour = new Color(1f, 0.45f, 0.4f);

    [SerializeField]
    private Color blueColour = new Color(0.45f, 0.65f, 1f);

    [SerializeField]
    private Color drawColour = Color.white;

    private Font font;
    private GameObject root;
    private Text title;
    private Text score;

    private void Awake()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        Build();
        root.SetActive(false);
    }

    private void OnEnable()
    {
        EventBus<MatchEnded>.Subscribe(HandleMatchEnded);
        EventBus<RoundStarted>.Subscribe(HandleRoundStarted);
    }

    private void OnDisable()
    {
        EventBus<MatchEnded>.Unsubscribe(HandleMatchEnded);
        EventBus<RoundStarted>.Unsubscribe(HandleRoundStarted);
    }

    private void HandleMatchEnded(MatchEnded e)
    {
        bool red = e.WinningTeam == (int)TeamId.Red;
        bool blue = e.WinningTeam == (int)TeamId.Blue;

        title.text = red ? "Red wins" : blue ? "Blue wins" : "Draw";
        title.color = red ? redColour : blue ? blueColour : drawColour;
        score.text = $"{e.RedScore}  :  {e.BlueScore}";

        root.SetActive(true);
    }

    private void HandleRoundStarted(RoundStarted e) => root.SetActive(false);

    private void PlayAgain() => EventBus<MatchRestartRequested>.Raise(new MatchRestartRequested());

    // ---- construction ----

    private void Build()
    {
        root = new GameObject("Match Over Canvas", typeof(RectTransform));
        root.transform.SetParent(transform, false);

        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;

        // Sized against a 1080p landscape screen and scaled to fit the device.
        CanvasScaler scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        root.AddComponent<GraphicRaycaster>();

        // Dims the field and swallows taps, so nothing behind it can be pressed.
        Image shade = NewObject("Shade", root.transform).AddComponent<Image>();
        shade.color = new Color(0f, 0f, 0f, 0.6f);
        Stretch(shade.rectTransform);

        RectTransform panel = NewObject("Panel", root.transform).GetComponent<RectTransform>();
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.sizeDelta = new Vector2(720f, 480f);
        panel.gameObject.AddComponent<Image>().color = new Color(0.08f, 0.09f, 0.11f, 0.95f);

        VerticalLayoutGroup column = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        column.padding = new RectOffset(40, 40, 40, 40);
        column.spacing = 16f;
        column.childAlignment = TextAnchor.MiddleCenter;
        column.childControlWidth = true;
        column.childControlHeight = true;
        column.childForceExpandWidth = true;
        column.childForceExpandHeight = false;

        NewText(panel, "Match over", 40, FontStyle.Normal, new Color(1f, 1f, 1f, 0.6f));
        title = NewText(panel, "", 96, FontStyle.Bold, Color.white);
        score = NewText(panel, "", 72, FontStyle.Normal, Color.white);
        NewButton(panel, "Play again", PlayAgain);
    }

    private Text NewText(Transform parent, string value, int size, FontStyle style, Color colour)
    {
        Text text = NewObject("Text", parent).AddComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.fontStyle = style;
        text.color = colour;
        text.alignment = TextAnchor.MiddleCenter;
        text.text = value;
        text.raycastTarget = false;
        return text;
    }

    private void NewButton(Transform parent, string label, UnityEngine.Events.UnityAction onClick)
    {
        GameObject go = NewObject("Button", parent);

        Image image = go.AddComponent<Image>();
        image.color = Color.white;

        Button button = go.AddComponent<Button>();
        button.targetGraphic = image;

        ColorBlock colours = button.colors;
        colours.normalColor = new Color(0.24f, 0.27f, 0.32f, 1f);
        colours.highlightedColor = colours.normalColor;
        colours.selectedColor = colours.normalColor;
        colours.pressedColor = new Color(0.40f, 0.46f, 0.55f, 1f);
        button.colors = colours;
        button.onClick.AddListener(onClick);

        go.AddComponent<LayoutElement>().minHeight = 110f;

        Text text = NewText(go.transform, label, 48, FontStyle.Normal, Color.white);
        Stretch(text.rectTransform);
    }

    private static GameObject NewObject(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
