using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

/*
 * On-screen key/value overlay, grouped by owner so one bot's lines stay
 * together instead of interleaving alphabetically with every other bot's.
 *
 * Entries keep the order they were first written in, so lines don't jump
 * around between frames.
 *
 * Groups can be collapsed to a single line from the Debug menu's HUD tab.
 * Not by tapping here: this is IMGUI, which gets no input with the project
 * on the new Input System only.
 *
 * Every entry point is [Conditional], so the calls disappear from release
 * builds along with the strings passed to them.
 */
public class DebugHud : MonoBehaviour
{
    [SerializeField]
    private bool show = true;

    [SerializeField]
    private int fontSize = 18;

    [SerializeField]
    private int columns = 2;

    [SerializeField]
    private int keyWidth = 80;

    [SerializeField]
    private int padding = 10;

    private class Entry
    {
        public string Key;
        public string Value;
    }

    private class Group
    {
        public string Name;
        public Color Tint = Color.white;
        public bool Collapsed;
        public readonly List<Entry> Entries = new List<Entry>();

        // Built once rather than per frame in OnGUI.
        public string OpenTitle;
        public string ClosedTitle;

        public void Set(string key, string value)
        {
            for (int i = 0; i < Entries.Count; i++)
            {
                if (Entries[i].Key == key)
                {
                    Entries[i].Value = value;
                    return;
                }
            }

            Entries.Add(new Entry { Key = key, Value = value });
        }
    }

    private static readonly List<Group> groups = new List<Group>();

    private GUIStyle headerStyle;
    private GUIStyle keyStyle;
    private GUIStyle valueStyle;
    private Texture2D backdrop;

    public bool Show
    {
        get => show;
        set => show = value;
    }

    public int Columns
    {
        get => columns;
        set => columns = Mathf.Clamp(value, 1, 4);
    }

    /// Pixels kept clear at the top of the right-hand column, for the debug
    /// menu's corner buttons. IMGUI draws over every uGUI canvas, so without
    /// this a full HUD covered the buttons that hide it.
    public float ReservedTopRight { get; set; }

    /// Set while the debug menu is open, for the same reason: it would draw over the menu.
    public bool Suppressed { get; set; }

    public int FontSize
    {
        get => fontSize;
        set
        {
            fontSize = Mathf.Clamp(value, 10, 48);
            headerStyle = null;
        }
    }

    private void OnEnable()
    {
        groups.Clear();
    }

    /// Ungrouped line, drawn at the top. For match-wide things.
    [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
    public static void Set(string key, string value)
    {
        Find(string.Empty).Set(key, value);
    }

    /// Grouped line. Pass the object's name as the group.
    [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
    public static void Set(string group, string key, string value)
    {
        Find(group).Set(key, value);
    }

    /// Colour a whole group — team colours make four bots readable at a glance.
    [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
    public static void Tint(string group, Color colour)
    {
        Find(group).Tint = colour;
    }

    /// Drop a group when its owner is gone, so dead objects don't linger.
    [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
    public static void Clear(string group)
    {
        for (int i = 0; i < groups.Count; i++)
        {
            if (groups[i].Name == group)
            {
                groups.RemoveAt(i);
                return;
            }
        }
    }

    /// Collapse or expand every titled group at once.
    public static void SetAllCollapsed(bool collapsed)
    {
        for (int i = 0; i < groups.Count; i++)
            if (groups[i].Name.Length > 0)
                groups[i].Collapsed = collapsed;
    }

    /// The titled groups currently on the HUD, in display order.
    public static void GetGroupNames(List<string> into)
    {
        into.Clear();
        for (int i = 0; i < groups.Count; i++)
            if (groups[i].Name.Length > 0)
                into.Add(groups[i].Name);
    }

    public static bool IsCollapsed(string group)
    {
        for (int i = 0; i < groups.Count; i++)
            if (groups[i].Name == group)
                return groups[i].Collapsed;

        return false;
    }

    public static void SetCollapsed(string group, bool collapsed)
    {
        for (int i = 0; i < groups.Count; i++)
        {
            if (groups[i].Name == group)
            {
                groups[i].Collapsed = collapsed;
                return;
            }
        }
    }

    private static Group Find(string name)
    {
        for (int i = 0; i < groups.Count; i++)
            if (groups[i].Name == name)
                return groups[i];

        Group group = new Group
        {
            Name = name,
            OpenTitle = "[-] " + name,
            ClosedTitle = "[+] " + name,
        };

        // The ungrouped block always sits first.
        if (name.Length == 0)
            groups.Insert(0, group);
        else
            groups.Add(group);

        return group;
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private void OnGUI()
    {
        if (!show || Suppressed || groups.Count == 0)
            return;

        EnsureStyles();

        float columnWidth = (Screen.width - padding * (columns + 1)) / (float)columns;
        float lineHeight = fontSize * 1.35f;

        int column = 0;
        float x = padding;
        float y = ColumnTop(column);

        for (int g = 0; g < groups.Count; g++)
        {
            Group group = groups[g];
            if (group.Entries.Count == 0)
                continue;

            bool titled = group.Name.Length > 0;
            int shown = titled && group.Collapsed ? 0 : group.Entries.Count;
            float blockHeight = lineHeight * (shown + (titled ? 1 : 0));

            // Run off the bottom? Start the next column.
            if (y + blockHeight > Screen.height - padding && column < columns - 1)
            {
                column++;
                x = padding + column * (columnWidth + padding);
                y = ColumnTop(column);
            }

            GUI.DrawTexture(new Rect(x - 4f, y - 3f, columnWidth, blockHeight + 6f), backdrop);

            if (titled)
            {
                headerStyle.normal.textColor = group.Tint;
                string title = group.Collapsed ? group.ClosedTitle : group.OpenTitle;
                GUI.Label(new Rect(x, y, columnWidth, lineHeight), title, headerStyle);
                y += lineHeight;
            }

            for (int e = 0; e < shown; e++)
            {
                Entry entry = group.Entries[e];
                float indent = titled ? padding : 0f;

                GUI.Label(new Rect(x + indent, y, keyWidth, lineHeight), entry.Key, keyStyle);
                GUI.Label(
                    new Rect(x + indent + keyWidth, y, columnWidth - keyWidth - indent, lineHeight),
                    entry.Value,
                    valueStyle
                );

                y += lineHeight;
            }

            y += lineHeight * 0.45f;
        }
    }

    /// The right-hand column starts below the debug menu's corner buttons.
    private float ColumnTop(int column) =>
        padding + (column == columns - 1 ? ReservedTopRight : 0f);

    private void EnsureStyles()
    {
        if (headerStyle != null && headerStyle.fontSize == fontSize)
            return;

        headerStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = fontSize,
            fontStyle = FontStyle.Bold,
        };
        keyStyle = new GUIStyle(GUI.skin.label) { fontSize = fontSize };
        valueStyle = new GUIStyle(GUI.skin.label) { fontSize = fontSize };

        keyStyle.normal.textColor = new Color(1f, 1f, 1f, 0.5f);
        valueStyle.normal.textColor = Color.white;

        if (backdrop == null)
        {
            backdrop = new Texture2D(1, 1);
            backdrop.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.6f));
            backdrop.Apply();
        }
    }
#endif
}
