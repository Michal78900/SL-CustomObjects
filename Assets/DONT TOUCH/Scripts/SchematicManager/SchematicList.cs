using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// A list of schematics that can be sorted by its columns. It's used by the tabs of <see cref="SchematicManager"/>.
/// </summary>
public class SchematicList
{
    public class Entry
    {
        /// <summary>
        /// Something that stays the same after the list is refreshed, so the entry can stay selected.
        /// </summary>
        public string Id;

        public string Name;
        public string Tooltip;
        public int? BlockCount;
        public DateTime? Date;
        public Texture Icon;

        /// <summary>
        /// The object in the scene. Entries that have it can be turned on and off.
        /// </summary>
        public Schematic Schematic;
    }

    private enum Column
    {
        Name,
        Blocks,
        Date,
    }

    private const float CheckboxWidth = 24f;

    // Half-transparent, so they fit both themes of the editor.
    private static readonly Color SelectedColor = new(0.24f, 0.49f, 0.9f, 0.45f);
    private static readonly Color OddColor = new(0.5f, 0.5f, 0.5f, 0.1f);

    private readonly EditorWindow _window;
    private readonly string _dateName;
    private readonly string _noDateText;
    private readonly bool _hasCheckboxes;
    private readonly bool _hasBlocks;
    private string _selectedId;
    private Column _sortColumn;
    private bool _isDescending;
    private float _rowWidth;
    private Vector2 _scroll;

    /// <param name="window">The window with the list.</param>
    /// <param name="dateName">The name of the column with dates.</param>
    /// <param name="noDateText">What to show instead of a missing date.</param>
    /// <param name="hasCheckboxes">If the entries are objects in the scene, which can be turned on and off.</param>
    /// <param name="hasBlocks">If the numbers of blocks are known.</param>
    public SchematicList(EditorWindow window, string dateName, string noDateText, bool hasCheckboxes, bool hasBlocks = true)
    {
        _window = window;
        _dateName = dateName;
        _noDateText = noDateText;
        _hasCheckboxes = hasCheckboxes;
        _hasBlocks = hasBlocks;

        // The newest files are the most useful, but objects in the scene are easier to find by name.
        _sortColumn = hasCheckboxes ? Column.Name : Column.Date;
        _isDescending = !hasCheckboxes;
    }

    public event Action<Entry> Clicked;

    public event Action<Entry> DoubleClicked;

    public List<Entry> Entries { get; private set; } = new();

    public void SetEntries(IEnumerable<Entry> entries)
    {
        Entries = entries.ToList();
        Sort();
    }

    /// <param name="search">Only entries with this text in the name are visible.</param>
    /// <returns>The selected entry, or null if it isn't visible.</returns>
    public Entry Draw(string search = "")
    {
        List<Entry> found = Entries.Where(x => x.Name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
        if (found.Count == 0)
        {
            EditorGUILayout.HelpBox("No schematic has this name.", MessageType.Info);
            GUILayout.FlexibleSpace();
            return null;
        }

        DrawColumnHeaders();

        using (EditorGUILayout.ScrollViewScope scrollView = new(_scroll))
        {
            _scroll = scrollView.scrollPosition;

            for (int i = 0; i < found.Count; i++)
                DrawEntry(found[i], i % 2 == 1);
        }

        return found.Find(x => x.Id == _selectedId);
    }

    private void Sort()
    {
        IEnumerable<Entry> byName = Entries.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase);
        Entries = (_sortColumn switch
        {
            Column.Blocks => byName.OrderBy(x => x.BlockCount),
            Column.Date => byName.OrderBy(x => x.Date),
            _ => byName,
        }).ToList();

        if (_isDescending)
            Entries.Reverse();
    }

    private void DrawColumnHeaders()
    {
        Rect row = GUILayoutUtility.GetRect(0f, 24f, GUILayout.ExpandWidth(true));

        // Rows are narrower when the list has a scrollbar.
        if (_rowWidth > 0f)
            row.width = _rowWidth;

        if (_hasCheckboxes)
            DrawAllCheckbox(row);

        foreach (Column column in Enum.GetValues(typeof(Column)))
        {
            if (column == Column.Blocks && !_hasBlocks)
                continue;

            string label = column == Column.Date ? _dateName : column.ToString();
            if (column == _sortColumn)
                label += _isDescending ? " \u25BC" : " \u25B2";

            if (!GUI.Button(GetColumnRect(row, column), label, SchematicManager.ColumnHeaderStyle))
                continue;

            // Names start from A, but the biggest and the newest schematics are more useful at the top.
            _isDescending = column == _sortColumn ? !_isDescending : column != Column.Name;
            _sortColumn = column;
            Sort();

            // The list has already been read for this event.
            GUIUtility.ExitGUI();
        }
    }

    private void DrawAllCheckbox(Rect row)
    {
        int count = Entries.Count(x => x.Schematic.ExportWithAll);

        EditorGUI.showMixedValue = count > 0 && count < Entries.Count;
        EditorGUI.BeginChangeCheck();
        bool isOn = EditorGUI.Toggle(GetCheckboxRect(row), count == Entries.Count);
        EditorGUI.showMixedValue = false;
        DrawCheckboxTooltip(row);

        if (EditorGUI.EndChangeCheck())
            SetExportWithAll(isOn, Entries.Select(x => x.Schematic).ToArray());
    }

    private void DrawEntry(Entry entry, bool isOdd)
    {
        Rect row = GUILayoutUtility.GetRect(0f, 28f, GUILayout.ExpandWidth(true));

        if (entry.Id == _selectedId)
            EditorGUI.DrawRect(row, SelectedColor);
        else if (isOdd)
            EditorGUI.DrawRect(row, OddColor);

        if (_hasCheckboxes)
        {
            EditorGUI.BeginChangeCheck();
            bool isOn = EditorGUI.Toggle(GetCheckboxRect(row), entry.Schematic.ExportWithAll);
            DrawCheckboxTooltip(row);
            if (EditorGUI.EndChangeCheck())
                SetExportWithAll(isOn, entry.Schematic);
        }

        string date = entry.Date?.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) ?? _noDateText;
        GUI.Label(GetColumnRect(row, Column.Name), new GUIContent(entry.Name, entry.Icon, entry.Tooltip), SchematicManager.CellStyle);
        if (_hasBlocks)
            GUI.Label(GetColumnRect(row, Column.Blocks), entry.BlockCount?.ToString() ?? ".zip", SchematicManager.CellStyle);
        GUI.Label(GetColumnRect(row, Column.Date), date, SchematicManager.CellStyle);

        Event current = Event.current;
        if (current.type == EventType.Repaint && _rowWidth != row.width)
        {
            // The column headers are already drawn with the old width.
            _rowWidth = row.width;
            _window.Repaint();
        }

        if (current.type != EventType.MouseDown || current.button != 0 || !row.Contains(current.mousePosition))
            return;

        _selectedId = entry.Id;

        if (current.clickCount == 2)
            DoubleClicked?.Invoke(entry);
        else
            Clicked?.Invoke(entry);

        current.Use();
        _window.Repaint();
    }

    private static void SetExportWithAll(bool isOn, params Schematic[] schematics)
    {
        Undo.RecordObjects(schematics, "Change Exported Schematics");

        foreach (Schematic schematic in schematics)
        {
            schematic.ExportWithAll = isOn;
            PrefabUtility.RecordPrefabInstancePropertyModifications(schematic);
        }
    }

    private Rect GetColumnRect(Rect row, Column column)
    {
        const float dateWidth = 150f;
        float blocksWidth = _hasBlocks ? 110f : 0f;
        float nameX = _hasCheckboxes ? row.x + CheckboxWidth : row.x;

        return column switch
        {
            Column.Name => new Rect(nameX, row.y, row.xMax - blocksWidth - dateWidth - nameX, row.height),
            Column.Blocks => new Rect(row.xMax - blocksWidth - dateWidth, row.y, blocksWidth, row.height),
            _ => new Rect(row.xMax - dateWidth, row.y, dateWidth, row.height),
        };
    }

    // Checkboxes without a label can't have their own tooltip.
    private static void DrawCheckboxTooltip(Rect row) =>
        GUI.Label(GetCheckboxRect(row), new GUIContent(string.Empty, "F6 and the button below export only checked schematics."));

    private static Rect GetCheckboxRect(Rect row) => new(row.x + 6f, row.y, CheckboxWidth - 6f, row.height);
}
