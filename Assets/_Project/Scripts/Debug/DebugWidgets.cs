using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UIButton = UnityEngine.UI.Button;
using UISlider = UnityEngine.UI.Slider;

/*
 * Builds the debug menu's controls out of uGUI and keeps them in step with
 * the values they show.
 *
 * Panels describe each control once, as a getter and a setter. Refresh pulls
 * every getter back into its control, so a value changed somewhere else (a
 * preset, a copy from another bot) shows up without the panel doing anything.
 * Setters only run when the user changes something.
 *
 * Everything is sized from the font and re-sized in place when the font
 * changes, so changing it never rebuilds the slider being dragged.
 */
public class DebugWidgets
{
    private const float Spacing = 8f;

    private static readonly Color ButtonColour = new Color(0.24f, 0.27f, 0.32f, 1f);
    private static readonly Color PressedColour = new Color(0.40f, 0.46f, 0.55f, 1f);
    private static readonly Color TrackColour = new Color(0.16f, 0.18f, 0.21f, 1f);
    private static readonly Color FillColour = new Color(0.32f, 0.55f, 0.85f, 1f);
    private static readonly Color TextColour = new Color(0.92f, 0.94f, 0.96f, 1f);
    private static readonly Color HeaderColour = new Color(0.65f, 0.80f, 1f, 1f);

    /// What one part of the menu owns, so a tab can be torn down and rebuilt
    /// without touching the tab bar or the corner buttons.
    private class Scope
    {
        public readonly List<Action> Refreshers = new List<Action>();
        public readonly List<Action> Resizers = new List<Action>();

        public void Clear()
        {
            Refreshers.Clear();
            Resizers.Clear();
        }
    }

    private readonly Font font;
    private readonly float minRowHeight;
    private readonly Scope chrome = new Scope();
    private readonly Scope panel = new Scope();
    private readonly Stack<Transform> parents = new Stack<Transform>();

    private Scope scope;
    private int fontSize;

    public DebugWidgets(int fontSize, float minRowHeight)
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        this.fontSize = fontSize;
        this.minRowHeight = minRowHeight;
    }

    /// Set by a panel when what it shows has changed shape, such as picking
    /// a different bot. The menu rebuilds the tab on its next refresh.
    public bool RebuildRequested { get; private set; }

    public void RequestRebuild() => RebuildRequested = true;

    private float RowHeight => Mathf.Max(minRowHeight, fontSize * 2.2f);
    private float LabelWidth => fontSize * 9.5f;
    private Transform Parent => parents.Peek();

    // ---- scopes ----

    /// Controls built from here on belong to the menu itself and live as long as it does.
    public void BeginChrome(Transform parent)
    {
        scope = chrome;
        parents.Clear();
        parents.Push(parent);
    }

    /// Clears the tab area and starts building a tab into it.
    public void BeginPanel(Transform parent)
    {
        foreach (Transform child in parent)
        {
            // Inactive straight away so the layout ignores it; destroyed at end of frame.
            child.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(child.gameObject);
        }

        panel.Clear();
        RebuildRequested = false;

        scope = panel;
        parents.Clear();
        parents.Push(parent);
    }

    public void SetFontSize(int size)
    {
        fontSize = size;
        Run(chrome.Resizers);
        Run(panel.Resizers);
    }

    public void Refresh(bool includePanel)
    {
        Run(chrome.Refreshers);
        if (includePanel)
            Run(panel.Refreshers);
    }

    private static void Run(List<Action> actions)
    {
        for (int i = 0; i < actions.Count; i++)
            actions[i]();
    }

    // ---- controls ----

    public void Header(string text)
    {
        Text label = MakeText(Parent, text, 2, FontStyle.Bold, TextAnchor.LowerLeft, HeaderColour);
        LayoutElement layout = label.gameObject.AddComponent<LayoutElement>();
        AddResizer(() => layout.minHeight = RowHeight);
    }

    public void Line(string text)
    {
        MakeText(Parent, text, 0, FontStyle.Normal, TextAnchor.UpperLeft, TextColour);
    }

    public void Line(Func<string> text)
    {
        Text label = MakeText(Parent, text(), 0, FontStyle.Normal, TextAnchor.UpperLeft, TextColour);
        scope.Refreshers.Add(() => label.text = text());
    }

    /// widthInFonts 0 fills the space available; otherwise a fixed width in font sizes.
    public UIButton Button(string label, Action onClick, float widthInFonts = 0f)
    {
        return MakeButton(label, null, onClick, widthInFonts);
    }

    public UIButton Button(Func<string> label, Action onClick, float widthInFonts = 0f)
    {
        return MakeButton(label(), label, onClick, widthInFonts);
    }

    /// A button that shows its state, which is easier to hit with a thumb
    /// than a checkbox.
    public void Toggle(string label, Func<bool> get, Action<bool> set)
    {
        string on = "[x]   " + label;
        string off = "[  ]   " + label;
        Button(() => get() ? on : off, () => set(!get()));
    }

    /// Slider with - and + either side: a slider handle is hard to land
    /// precisely with a thumb. The buttons step a twentieth of the range
    /// unless told otherwise.
    public void Slider(string label, float min, float max, Func<float> get, Action<float> set, float step = 0f)
    {
        if (step <= 0f)
            step = (max - min) / 20f;

        MakeSlider(label, min, max, false, get, set, step, "F2");
    }

    public void IntSlider(string label, int min, int max, Func<int> get, Action<int> set)
    {
        MakeSlider(label, min, max, true, () => get(), v => set(Mathf.RoundToInt(v)), 1f, "F0");
    }

    /// Controls added between BeginRow and EndRow sit side by side.
    public void BeginRow()
    {
        GameObject go = NewObject("Row", Parent);

        HorizontalLayoutGroup row = go.AddComponent<HorizontalLayoutGroup>();
        row.spacing = Spacing;
        row.childAlignment = TextAnchor.MiddleLeft;
        row.childControlWidth = true;
        row.childControlHeight = true;
        row.childForceExpandWidth = false;
        row.childForceExpandHeight = true;

        LayoutElement layout = go.AddComponent<LayoutElement>();
        AddResizer(() => layout.minHeight = RowHeight);

        parents.Push(go.transform);
    }

    public void EndRow() => parents.Pop();

    // ---- building blocks ----

    private UIButton MakeButton(string initial, Func<string> label, Action onClick, float widthInFonts)
    {
        GameObject go = NewObject("Button", Parent);

        Image image = go.AddComponent<Image>();
        image.color = Color.white;

        UIButton button = go.AddComponent<UIButton>();
        button.targetGraphic = image;

        ColorBlock colours = button.colors;
        colours.normalColor = ButtonColour;
        colours.highlightedColor = ButtonColour;
        colours.selectedColor = ButtonColour;
        colours.pressedColor = PressedColour;
        colours.disabledColor = PressedColour; // the active tab reads as "pressed"
        colours.colorMultiplier = 1f;
        button.colors = colours;

        button.onClick.AddListener(() => onClick());

        Text text = MakeText(go.transform, initial, 0, FontStyle.Normal, TextAnchor.MiddleCenter, TextColour);
        Stretch(text.rectTransform, 6f);

        LayoutElement layout = go.AddComponent<LayoutElement>();
        AddResizer(() =>
        {
            layout.minHeight = RowHeight;
            if (widthInFonts > 0f)
            {
                layout.minWidth = fontSize * widthInFonts;
                layout.preferredWidth = fontSize * widthInFonts;
                layout.flexibleWidth = 0f;
            }
            else
            {
                layout.flexibleWidth = 1f;
            }
        });

        if (label != null)
            scope.Refreshers.Add(() => text.text = label());

        return button;
    }

    private void MakeSlider(
        string label, float min, float max, bool whole,
        Func<float> get, Action<float> set, float step, string format)
    {
        BeginRow();

        Text caption = MakeText(Parent, label, 0, FontStyle.Normal, TextAnchor.MiddleLeft, TextColour);
        LayoutElement captionLayout = caption.gameObject.AddComponent<LayoutElement>();
        AddResizer(() =>
        {
            captionLayout.minWidth = LabelWidth;
            captionLayout.preferredWidth = LabelWidth;
        });

        Button("-", () => set(Mathf.Clamp(get() - step, min, max)), 2.2f);

        UISlider slider = MakeSliderControl(min, max, whole);
        slider.onValueChanged.AddListener(v => set(v));

        Button("+", () => set(Mathf.Clamp(get() + step, min, max)), 2.2f);

        EndRow();

        scope.Refreshers.Add(() =>
        {
            float value = get();
            slider.SetValueWithoutNotify(value);
            caption.text = $"{label}: {value.ToString(format)}";
        });
    }

    private UISlider MakeSliderControl(float min, float max, bool whole)
    {
        GameObject go = NewObject("Slider", Parent);

        LayoutElement layout = go.AddComponent<LayoutElement>();
        layout.flexibleWidth = 1f;
        layout.minWidth = 60f;

        Image track = NewImage("Track", go.transform, TrackColour);
        Band(track.rectTransform, 0.35f, 0.65f);

        RectTransform fillArea = NewObject("Fill Area", go.transform).GetComponent<RectTransform>();
        Band(fillArea, 0.35f, 0.65f);

        Image fill = NewImage("Fill", fillArea, FillColour);
        fill.raycastTarget = false;

        RectTransform handleArea = NewObject("Handle Area", go.transform).GetComponent<RectTransform>();
        Stretch(handleArea, 0f);

        Image handle = NewImage("Handle", handleArea, Color.white);
        handle.rectTransform.anchorMin = new Vector2(0f, 0f);
        handle.rectTransform.anchorMax = new Vector2(0f, 1f);
        AddResizer(() => handle.rectTransform.sizeDelta = new Vector2(RowHeight * 0.5f, 0f));

        UISlider slider = go.AddComponent<UISlider>();
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.direction = UISlider.Direction.LeftToRight;
        slider.minValue = min;
        slider.maxValue = max;
        slider.wholeNumbers = whole;

        return slider;
    }

    private Text MakeText(Transform parent, string value, int sizeOffset, FontStyle style, TextAnchor anchor, Color colour)
    {
        GameObject go = NewObject("Text", parent);

        Text text = go.AddComponent<Text>();
        text.font = font;
        text.fontStyle = style;
        text.alignment = anchor;
        text.color = colour;
        text.text = value;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;

        AddResizer(() => text.fontSize = fontSize + sizeOffset);
        return text;
    }

    private void AddResizer(Action resize)
    {
        scope.Resizers.Add(resize);
        resize();
    }

    private static GameObject NewObject(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    private static Image NewImage(string name, Transform parent, Color colour)
    {
        Image image = NewObject(name, parent).AddComponent<Image>();
        image.color = colour;
        Stretch(image.rectTransform, 0f);
        return image;
    }

    private static void Stretch(RectTransform rect, float horizontalInset)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(horizontalInset, 0f);
        rect.offsetMax = new Vector2(-horizontalInset, 0f);
    }

    /// Full width, and between two fractions of the height.
    private static void Band(RectTransform rect, float bottom, float top)
    {
        rect.anchorMin = new Vector2(0f, bottom);
        rect.anchorMax = new Vector2(1f, top);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
