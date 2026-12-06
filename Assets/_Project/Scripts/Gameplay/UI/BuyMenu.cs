using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/*
 * The loadout catalogue: four pages of weapons, magic, tech and types, with
 * what each one does and whether it exists yet.
 *
 * Chris asked for this as "a good visual representation of what's left to be
 * built", and that is deliberately what it is rather than a shop. There is no
 * money, no purchase and no loadout change here, because CLAUDE.md records the
 * buy *system* as undecided — whether there is one at all, what a buy window
 * is, how money is earned and whether it carries over are all still open, and
 * building an economy to answer them would be deciding them. So: the menu's
 * shape, with the project's own contents, and every entry saying plainly
 * whether it is built, part-built or only designed.
 *
 * That makes it useful twice. It is the screen the buy menu will grow out of
 * when the economy is settled — the pages, the list, the detail card and the
 * two price rows are the parts that will not change — and until then it is a
 * roadmap you can walk through with the thing it describes running behind it.
 *
 * It builds its own UI in Awake rather than being laid out by
 * TestArenaBuilder. Two reasons: the number of rows is a property of the
 * catalogue, so a builder that laid out rows would have to guess at how many,
 * and every scene in this project is generated and thrown away anyway, so
 * there is nothing to be gained by making the layout inspectable. The builder
 * only makes one empty object and hands this four references.
 *
 * Prices come off the real AbilityData asset for anything that has one, so a
 * built entry cannot misquote itself, and the pip unit comes off EssenceMeter
 * for the same reason the ability tiles take it from there: two places drawing
 * the same quantity must not be able to disagree.
 */
public class BuyMenu : MonoBehaviour
{
    [SerializeField, Required]
    private GameCatalogue catalogue;

    [Tooltip("The font for every label here. Without it nothing can be read, so the menu refuses to open.")]
    [SerializeField]
    private TMP_FontAsset font;

    [Tooltip("Opens and closes. Tab, or the pad's view button.")]
    [SerializeField]
    private InputActionReference toggleAction;

    [Tooltip("Disabled while the menu is open, which stops look, fire and movement and releases the cursor.")]
    [SerializeField]
    private PlayerInputReader player;

    [Tooltip("Optional. Decides whether the on-screen open button is live at all.")]
    [SerializeField]
    private TouchControls touchControls;

    [Tooltip("Optional. Where the pip unit comes from, so the menu and the HUD cannot disagree on what a pip is worth.")]
    [SerializeField]
    private EssenceMeter meter;

    [Tooltip("Used only if there is no meter to ask. Ten essence a pip matches a pool of 100 drawn as ten pips.")]
    [SerializeField]
    private float fallbackPerPip = 10f;

    [Header("Palette")]
    [SerializeField]
    private Color backdrop = new Color(0.02f, 0.03f, 0.05f, 0.86f);

    [SerializeField]
    private Color panel = new Color(0.07f, 0.08f, 0.10f, 0.95f);

    [SerializeField]
    private Color accent = new Color(1f, 0.72f, 0.26f, 1f);

    [SerializeField]
    private Color bodyText = new Color(0.88f, 0.90f, 0.94f, 0.95f);

    [SerializeField]
    private Color dimText = new Color(0.58f, 0.61f, 0.66f, 0.9f);

    [SerializeField]
    private Color rowSelected = new Color(1f, 0.72f, 0.26f, 0.16f);

    [SerializeField]
    private Color rowIdle = new Color(1f, 1f, 1f, 0.03f);

    [Header("Status")]
    [SerializeField]
    private Color built = new Color(0.44f, 0.84f, 0.5f, 0.95f);

    [SerializeField]
    private Color partial = new Color(1f, 0.78f, 0.3f, 0.95f);

    [SerializeField]
    private Color planned = new Color(0.45f, 0.48f, 0.55f, 0.9f);

    [Header("Pips")]
    [SerializeField]
    private Color costPip = new Color(1f, 0.72f, 0.26f, 0.95f);

    [SerializeField]
    private Color reservePip = new Color(0.78f, 0.84f, 0.92f, 0.8f);

    // ---- built at runtime ----

    private RectTransform root;
    private RectTransform openButton;
    private TextMeshProUGUI progress;

    private TextMeshProUGUI[] tabLabels;
    private Image[] tabUnderlines;

    private RectTransform[] rowRects;
    private Image[] rowBacks;
    private Image[] rowStatuses;
    private TextMeshProUGUI[] rowNames;
    private TextMeshProUGUI[] rowPrices;
    private int[] rowEntries;

    private RectTransform[] glyphBars;
    private Image[] glyphImages;

    private TextMeshProUGUI detailName;
    private TextMeshProUGUI detailStatus;
    private TextMeshProUGUI detailSummary;
    private TextMeshProUGUI detailGap;
    private TextMeshProUGUI costLabel;
    private TextMeshProUGUI reserveLabel;
    private Image[] costPips;
    private Image[] reservePips;

    private CatalogueTab tab = CatalogueTab.Weapons;
    private int selected = -1;
    private bool open;

    /// What the player's input component was set to before the menu took it
    /// away. Restored rather than forced back on, so closing the menu during
    /// a round end — when something else has disabled the reader on purpose —
    /// does not hand control back to a body that is meant to be inert.
    private bool playerWasEnabled = true;

    private readonly StringBuilder text = new StringBuilder(64);

    /// The most rows any one page needs. Built once at that length and hidden
    /// down to the length of the current page, which is cheaper and steadier
    /// than creating and destroying rows on every page change.
    private int MostRows
    {
        get
        {
            int most = 0;
            foreach (CatalogueTab t in System.Enum.GetValues(typeof(CatalogueTab)))
            {
                catalogue.Tally(t, out _, out int total);
                most = Mathf.Max(most, total);
            }

            return most;
        }
    }

    private float PerPip
    {
        get
        {
            float unit = meter != null ? meter.PerPip : 0f;
            return unit > 0f ? unit : Mathf.Max(1f, fallbackPerPip);
        }
    }

    private void Awake()
    {
        if (catalogue == null || font == null)
        {
            Debug.LogWarning(
                $"{name}: BuyMenu has no catalogue or no font, so there is nothing it could draw. " +
                "Rebuild the test arena.", this);
            enabled = false;
            return;
        }

        BuildUi();
        root.gameObject.SetActive(false);
    }

    /// Start rather than Awake, because the open button's existence depends on
    /// TouchControls having worked out what device this is, and component
    /// Awake order is undefined. Start is guaranteed to run after every Awake,
    /// and before the first frame is drawn, so nothing flickers.
    private void Start() => SetOpen(false);

    private void OnEnable()
    {
        if (toggleAction != null && toggleAction.action != null)
            toggleAction.action.Enable();
    }

    private void OnDisable()
    {
        if (toggleAction != null && toggleAction.action != null)
            toggleAction.action.Disable();

        // Never leave the game paused behind a menu that has been switched
        // off: closing restores the player's input.
        if (open)
            SetOpen(false);
    }

    private void Update()
    {
        if (toggleAction != null && toggleAction.action != null && toggleAction.action.WasPressedThisFrame())
            SetOpen(!open);
    }

    // ------------------------------------------------------------ behaviour

    public void SetOpen(bool value)
    {
        open = value;

        if (root != null)
            root.gameObject.SetActive(value);

        // The on-screen opener is only in the way while the menu is up, and
        // only exists on touch at all: on desktop there is a key for it and a
        // dead button would just be clutter.
        if (openButton != null)
            openButton.gameObject.SetActive(!value && touchControls != null && touchControls.IsTouchDevice);

        // Disabling the reader is what stops look, fire, movement and the
        // ability keys, and its own OnDisable releases the cursor — which is
        // the whole reason this is a component toggle rather than a flag. On
        // desktop the cursor is captured during play, so a menu you cannot
        // point at would be a menu you cannot use.
        if (player != null)
        {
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

        if (value)
        {
            SelectTab(tab);
            RefreshProgress();
        }
    }

    private void SelectTab(CatalogueTab value)
    {
        tab = value;

        foreach (CatalogueTab t in System.Enum.GetValues(typeof(CatalogueTab)))
        {
            int i = (int)t;
            if (tabLabels == null || i >= tabLabels.Length)
                continue;

            bool current = t == tab;
            tabLabels[i].color = current ? accent : dimText;
            tabUnderlines[i].color = current ? accent : new Color(1f, 1f, 1f, 0.06f);
        }

        FillRows();

        // First row of the new page, so the detail card is never blank and
        // never still describing something from the page you just left.
        Select(rowEntries != null && rowEntries.Length > 0 && rowRects[0].gameObject.activeSelf
            ? rowEntries[0]
            : -1);
    }

    private void FillRows()
    {
        int shown = 0;

        for (int i = 0; i < catalogue.Count; i++)
        {
            CatalogueEntry entry = catalogue.Get(i);
            if (entry == null || entry.tab != tab || shown >= rowRects.Length)
                continue;

            rowEntries[shown] = i;
            rowRects[shown].gameObject.SetActive(true);
            rowNames[shown].SetText(entry.displayName);
            rowStatuses[shown].color = StatusColour(entry.status);

            // The price on the row, rather than pips: a row is one line and a
            // number is shorter than a column of squares. The pips are on the
            // detail card, where there is room for the comparison they are
            // for.
            rowPrices[shown].SetText(RowPrice(entry));
            rowPrices[shown].color = entry.status == BuildStatus.Built ? bodyText : dimText;
            rowNames[shown].color = entry.status == BuildStatus.Planned ? dimText : bodyText;

            shown++;
        }

        for (int i = shown; i < rowRects.Length; i++)
            rowRects[i].gameObject.SetActive(false);
    }

    private void Select(int entryIndex)
    {
        selected = entryIndex;

        for (int i = 0; i < rowRects.Length; i++)
        {
            bool isSelected = rowRects[i].gameObject.activeSelf && rowEntries[i] == entryIndex;
            rowBacks[i].color = isSelected ? rowSelected : rowIdle;
        }

        CatalogueEntry entry = catalogue.Get(entryIndex);
        if (entry == null)
        {
            detailName.SetText(string.Empty);
            detailStatus.SetText(string.Empty);
            detailSummary.SetText(string.Empty);
            detailGap.SetText(string.Empty);
            GlyphDrawer.Draw(glyphBars, glyphImages, GlyphShape.None, planned);
            ShowPips(false, 0f, 0f);
            return;
        }

        detailName.SetText(entry.displayName);
        GlyphDrawer.Draw(glyphBars, glyphImages, entry.glyph, StatusColour(entry.status));

        detailStatus.SetText(StatusWord(entry.status));
        detailStatus.color = StatusColour(entry.status);

        detailSummary.SetText(entry.summary);

        // The gap line is the reason this screen exists, so it is labelled
        // rather than left as another paragraph.
        if (string.IsNullOrEmpty(entry.gap))
        {
            detailGap.SetText(string.Empty);
        }
        else
        {
            text.Clear();
            text.Append(entry.status == BuildStatus.Built ? "NOTE   " : "MISSING   ").Append(entry.gap);
            detailGap.SetText(text);
        }

        // Weapons are not priced in essence at all, and a planned ability
        // whose numbers nobody has chosen must not draw an empty row, which
        // would read as free.
        bool pips = entry.tab != CatalogueTab.Weapons && entry.tab != CatalogueTab.Types && entry.Costed;
        ShowPips(pips, entry.Cost, entry.Reserve);
    }

    private void ShowPips(bool show, float cost, float reserve)
    {
        costLabel.enabled = show;
        reserveLabel.enabled = show;

        float unit = PerPip;
        for (int i = 0; i < costPips.Length; i++)
        {
            costPips[i].enabled = show && i < Lit(cost, unit);
            reservePips[i].enabled = show && i < Lit(reserve, unit);
        }
    }

    /// Rounded up, exactly as the ability tiles do it, so a cost smaller than
    /// one pip still shows as one: "it costs something" matters more than how
    /// much at this size.
    private static int Lit(float amount, float unit) =>
        unit > 0f ? Mathf.CeilToInt(amount / unit - 0.001f) : 0;

    private void RefreshProgress()
    {
        catalogue.TallyAll(out int done, out int all);

        text.Clear();
        text.Append("BUILT ").Append(done).Append(" OF ").Append(all);
        progress.SetText(text);
    }

    private string RowPrice(CatalogueEntry entry)
    {
        if (entry.tab == CatalogueTab.Weapons || entry.tab == CatalogueTab.Types)
            return string.Empty;

        if (!entry.Costed)
            return "not costed";

        text.Clear();
        if (entry.Cost > 0f)
            text.Append(entry.Cost.ToString("F0")).Append(" use");

        if (entry.Reserve > 0f)
        {
            if (text.Length > 0)
                text.Append("  ");

            text.Append(entry.Reserve.ToString("F0")).Append(" held");
        }

        if (text.Length == 0)
            text.Append("free");

        return text.ToString();
    }

    private Color StatusColour(BuildStatus status) => status switch
    {
        BuildStatus.Built => built,
        BuildStatus.Partial => partial,
        _ => planned,
    };

    private static string StatusWord(BuildStatus status) => status switch
    {
        BuildStatus.Built => "BUILT",
        BuildStatus.Partial => "PART BUILT",
        _ => "NOT BUILT YET",
    };

    // --------------------------------------------------------------- layout

    private void BuildUi()
    {
        // The whole screen, so the world behind is tinted rather than hidden —
        // the source kept it visible too, and it matters more here, where the
        // thing being described is running behind the description.
        root = Panel((RectTransform)transform, "Catalogue", backdrop);
        Stretch(root, Vector2.zero, Vector2.zero);

        // Inset by a margin rather than given a fixed size, so it still fits
        // a phone in landscape without a second set of numbers.
        RectTransform frame = Panel(root, "Frame", panel);
        Stretch(frame, new Vector2(110f, 70f), new Vector2(-110f, -70f));

        TextMeshProUGUI title = Label(frame, "Title", 30f, TextAlignmentOptions.TopLeft, accent);
        Anchor(title.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(520f, 40f), new Vector2(32f, -24f));
        title.SetText("LOADOUT CATALOGUE");

        progress = Label(frame, "Progress", 20f, TextAlignmentOptions.TopRight, dimText);
        Anchor(progress.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(300f, 28f), new Vector2(-32f, -30f));

        TextMeshProUGUI hint = Label(frame, "Hint", 17f, TextAlignmentOptions.BottomRight, dimText);
        Anchor(hint.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(600f, 24f), new Vector2(-32f, 20f));
        hint.SetText("names are placeholders · nothing is for sale yet · see CLAUDE.md");

        BuildTabs(frame);
        BuildRows(frame);
        BuildDetail(frame);
        BuildCloseButton(frame);
        BuildOpenButton();
    }

    private void BuildTabs(RectTransform frame)
    {
        var tabs = (CatalogueTab[])System.Enum.GetValues(typeof(CatalogueTab));
        tabLabels = new TextMeshProUGUI[tabs.Length];
        tabUnderlines = new Image[tabs.Length];

        for (int i = 0; i < tabs.Length; i++)
        {
            CatalogueTab value = tabs[i];

            RectTransform hit = Panel(frame, $"Tab {value}", new Color(0f, 0f, 0f, 0f));
            Anchor(hit, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(190f, 44f), new Vector2(32f + i * 196f, -78f));
            hit.GetComponent<Image>().raycastTarget = true;
            hit.gameObject.AddComponent<ClickRelay>().Clicked = () => SelectTab(value);

            TextMeshProUGUI label = Label(hit, "Label", 21f, TextAlignmentOptions.Midline, dimText);
            Stretch(label.rectTransform, Vector2.zero, new Vector2(0f, -6f));
            label.SetText(value.ToString().ToUpperInvariant());
            tabLabels[i] = label;

            // A line under the current page rather than a filled tab, because
            // a filled one competes with the accent on the rows.
            RectTransform underline = Panel(hit, "Underline", new Color(1f, 1f, 1f, 0.06f));
            Anchor(underline, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 3f), Vector2.zero);
            tabUnderlines[i] = underline.GetComponent<Image>();
        }
    }

    private void BuildRows(RectTransform frame)
    {
        RectTransform list = Panel(frame, "List", new Color(1f, 1f, 1f, 0.02f));
        list.anchorMin = new Vector2(0f, 0f);
        list.anchorMax = new Vector2(0.36f, 1f);
        list.offsetMin = new Vector2(32f, 54f);
        list.offsetMax = new Vector2(0f, -132f);

        int count = Mathf.Max(1, MostRows);
        rowRects = new RectTransform[count];
        rowBacks = new Image[count];
        rowStatuses = new Image[count];
        rowNames = new TextMeshProUGUI[count];
        rowPrices = new TextMeshProUGUI[count];
        rowEntries = new int[count];

        for (int i = 0; i < count; i++)
        {
            int row = i;

            RectTransform rect = Panel(list, $"Row {i + 1}", rowIdle);
            Anchor(rect, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, 46f), new Vector2(0f, -(8f + i * 50f)));
            rect.offsetMin = new Vector2(8f, rect.offsetMin.y);
            rect.offsetMax = new Vector2(-8f, rect.offsetMax.y);

            Image back = rect.GetComponent<Image>();
            back.raycastTarget = true;
            rect.gameObject.AddComponent<ClickRelay>().Clicked = () => Select(rowEntries[row]);
            rowBacks[i] = back;
            rowRects[i] = rect;

            // A square per row in the status colour, so the shape of what is
            // left is readable down the page without reading a word of it.
            RectTransform dot = Panel(rect, "Status", planned);
            Anchor(dot, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(8f, 8f), new Vector2(12f, 0f));
            rowStatuses[i] = dot.GetComponent<Image>();

            TextMeshProUGUI nameLabel = Label(rect, "Name", 20f, TextAlignmentOptions.MidlineLeft, bodyText);
            Anchor(nameLabel.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero);
            nameLabel.rectTransform.offsetMin = new Vector2(30f, 0f);
            nameLabel.rectTransform.offsetMax = new Vector2(-120f, 0f);
            rowNames[i] = nameLabel;

            TextMeshProUGUI price = Label(rect, "Price", 16f, TextAlignmentOptions.MidlineRight, dimText);
            Anchor(price.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                new Vector2(118f, 0f), new Vector2(-12f, 0f));
            rowPrices[i] = price;
        }
    }

    private void BuildDetail(RectTransform frame)
    {
        RectTransform card = Panel(frame, "Detail", new Color(1f, 1f, 1f, 0.03f));
        card.anchorMin = new Vector2(0.38f, 0f);
        card.anchorMax = new Vector2(1f, 1f);
        card.offsetMin = new Vector2(0f, 54f);
        card.offsetMax = new Vector2(-32f, -132f);

        detailName = Label(card, "Name", 28f, TextAlignmentOptions.TopLeft, bodyText);
        Anchor(detailName.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, 38f), new Vector2(24f, -22f));
        // Kept clear of the glyph in the top-right corner, so a long name
        // wraps under itself rather than running behind the picture.
        detailName.rectTransform.offsetMax = new Vector2(-92f, detailName.rectTransform.offsetMax.y);

        detailStatus = Label(card, "Status", 18f, TextAlignmentOptions.TopLeft, planned);
        Anchor(detailStatus.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, 24f), new Vector2(24f, -62f));
        detailStatus.rectTransform.offsetMax = new Vector2(-92f, detailStatus.rectTransform.offsetMax.y);

        // The picture, top-right of the card, where the source put its icon.
        // A fixed pool of bars that GlyphDrawer positions: the selection
        // changes on a click, and a screen that allocates on every click is
        // one that stutters on a phone.
        //
        // The bars are anchored to the centre of this box, so every number in
        // GlyphDrawer reads as a distance from the middle of the picture.
        RectTransform glyph = Panel(card, "Glyph", new Color(1f, 1f, 1f, 0f));
        Anchor(glyph, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(52f, 52f), new Vector2(-24f, -18f));

        glyphBars = new RectTransform[GlyphDrawer.MaxBars];
        glyphImages = new Image[GlyphDrawer.MaxBars];
        for (int i = 0; i < GlyphDrawer.MaxBars; i++)
        {
            RectTransform bar = Panel(glyph, $"Bar {i + 1}", bodyText);
            Anchor(bar, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);

            Image image = bar.GetComponent<Image>();
            image.enabled = false;
            glyphBars[i] = bar;
            glyphImages[i] = image;
        }

        detailSummary = Label(card, "Summary", 20f, TextAlignmentOptions.TopLeft, bodyText);
        Anchor(detailSummary.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, 96f), new Vector2(24f, -98f));
        detailSummary.rectTransform.offsetMax = new Vector2(-24f, detailSummary.rectTransform.offsetMax.y);

        detailGap = Label(card, "Gap", 18f, TextAlignmentOptions.TopLeft, dimText);
        Anchor(detailGap.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, 120f), new Vector2(24f, -200f));
        detailGap.rectTransform.offsetMax = new Vector2(-24f, detailGap.rectTransform.offsetMax.y);

        // Two price rows in the same pip unit as the HUD, which is the useful
        // thing the source's buy menu had: "each use" against "essence held"
        // are two different prices and one number cannot say both.
        costLabel = Label(card, "Cost Label", 17f, TextAlignmentOptions.MidlineLeft, dimText);
        Anchor(costLabel.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(150f, 22f), new Vector2(24f, 78f));
        costLabel.SetText("EACH USE");

        reserveLabel = Label(card, "Reserve Label", 17f, TextAlignmentOptions.MidlineLeft, dimText);
        Anchor(reserveLabel.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(150f, 22f), new Vector2(24f, 44f));
        reserveLabel.SetText("ESSENCE HELD");

        costPips = PipRow(card, "Cost Pip", 78f, costPip);
        reservePips = PipRow(card, "Reserve Pip", 44f, reservePip);
    }

    private Image[] PipRow(RectTransform parent, string name, float fromBottom, Color colour)
    {
        // Ten, matching the HUD's column, so a full-pool cost fills the row
        // and the two readouts are the same ruler.
        Image[] pips = new Image[10];
        for (int i = 0; i < pips.Length; i++)
        {
            RectTransform pip = Panel(parent, $"{name} {i + 1}", costPip);
            Anchor(pip, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(10f, 10f), new Vector2(186f + i * 15f, fromBottom + 6f));

            Image image = pip.GetComponent<Image>();
            image.color = colour;
            image.enabled = false;
            pips[i] = image;
        }

        return pips;
    }

    private void BuildCloseButton(RectTransform frame)
    {
        RectTransform close = Panel(frame, "Close", new Color(1f, 1f, 1f, 0.08f));
        Anchor(close, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(40f, 40f), new Vector2(-24f, -74f));
        close.GetComponent<Image>().raycastTarget = true;
        close.gameObject.AddComponent<ClickRelay>().Clicked = () => SetOpen(false);

        TextMeshProUGUI mark = Label(close, "Mark", 22f, TextAlignmentOptions.Midline, bodyText);
        Stretch(mark.rectTransform, Vector2.zero, Vector2.zero);
        mark.SetText("X");
    }

    /// The way in on touch, where there is no Tab key. Parented outside the
    /// menu's own root so it survives the root being hidden, and only turned
    /// on for a touch device — on desktop it would be a button nobody needs
    /// sitting on top of the HUD.
    private void BuildOpenButton()
    {
        openButton = Panel((RectTransform)transform, "Open Catalogue", new Color(1f, 1f, 1f, 0.12f));
        Anchor(openButton, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(74f, 36f), new Vector2(84f, -12f));
        openButton.GetComponent<Image>().raycastTarget = true;
        openButton.gameObject.AddComponent<ClickRelay>().Clicked = () => SetOpen(true);

        TextMeshProUGUI label = Label(openButton, "Label", 16f, TextAlignmentOptions.Midline, bodyText);
        Stretch(label.rectTransform, Vector2.zero, Vector2.zero);
        label.SetText("GEAR");
    }

    // -------------------------------------------------------------- helpers

    private static RectTransform Panel(RectTransform parent, string name, Color colour)
    {
        RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);

        Image image = rect.gameObject.AddComponent<Image>();
        image.color = colour;

        // Off by default and turned on only for the things that are actually
        // pressed, so a backdrop or a label cannot swallow a click meant for
        // a row underneath it.
        image.raycastTarget = false;
        return rect;
    }

    private TextMeshProUGUI Label(
        RectTransform parent, string name, float size, TextAlignmentOptions alignment, Color colour)
    {
        TextMeshProUGUI label = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        label.rectTransform.SetParent(parent, false);
        label.font = font;
        label.fontSize = size;
        label.alignment = alignment;
        label.color = colour;
        label.raycastTarget = false;
        label.SetText(string.Empty);
        return label;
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
