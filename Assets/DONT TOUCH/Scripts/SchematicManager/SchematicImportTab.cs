using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

/// <summary>
/// The tab of <see cref="SchematicManager"/> that lists exported schematics and imports them back to the scene.
/// </summary>
public class SchematicImportTab
{
    private class Entry
    {
        public string Name;
        public string Path;
        public int? BlockCount;
        public DateTime Date;
    }

    private enum Column
    {
        Name,
        Blocks,
        Date,
    }

    // Reading big files takes a while, so do it again only when they change.
    private static readonly Dictionary<string, (DateTime Date, int Count)> BlockCounts = new();

    // Half-transparent, so they fit both themes of the editor.
    private static readonly Color SelectedColor = new(0.24f, 0.49f, 0.9f, 0.45f);
    private static readonly Color OddColor = new(0.5f, 0.5f, 0.5f, 0.1f);

    private readonly EditorWindow _window;
    private readonly SearchField _searchField = new();
    private List<Entry> _entries = new();
    private string _search = string.Empty;
    private string _path = string.Empty;
    private string _selectedPath;
    private Column _sortColumn = Column.Date;
    private bool _isDescending = true;
    private float _rowWidth;
    private Vector2 _scroll;

    public SchematicImportTab(EditorWindow window) => _window = window;

    public void Refresh()
    {
        _entries = new List<Entry>();

        if (!Directory.Exists(SchematicManager.Config.ExportPath))
            return;

        DirectoryInfo exportDirectory = new(SchematicManager.Config.ExportPath);

        foreach (DirectoryInfo directory in exportDirectory.GetDirectories())
        {
            FileInfo json = new(Path.Combine(directory.FullName, $"{directory.Name}.json"));
            if (json.Exists)
                _entries.Add(new Entry { Name = directory.Name, Path = directory.FullName, BlockCount = CountBlocks(json), Date = json.LastWriteTime });
        }

        foreach (FileInfo zip in exportDirectory.GetFiles("*.zip"))
            _entries.Add(new Entry { Name = Path.GetFileNameWithoutExtension(zip.Name), Path = zip.FullName, Date = zip.LastWriteTime });

        Sort();
    }

    private void Sort()
    {
        IEnumerable<Entry> byName = _entries.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase);
        _entries = (_sortColumn switch
        {
            Column.Blocks => byName.OrderBy(x => x.BlockCount),
            Column.Date => byName.OrderBy(x => x.Date),
            _ => byName,
        }).ToList();

        if (_isDescending)
            _entries.Reverse();
    }

    public void Draw()
    {
        DrawPathField();
        EditorGUILayout.Space();
        DrawList();
        HandleDrop();
    }

    private void DrawPathField()
    {
        GUILayout.Label("From a file", SchematicManager.HeaderStyle);

        using (new EditorGUILayout.HorizontalScope())
        {
            _path = EditorGUILayout.TextField(_path, SchematicManager.TextFieldStyle, GUILayout.Height(24));

            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(_path)))
            {
                if (GUILayout.Button("Import", SchematicManager.ButtonStyle, GUILayout.Width(80), GUILayout.Height(24)))
                    Import(CleanPath(_path));
            }
        }

        GUILayout.Label("Paste a path to a schematic folder, .zip or .json, or drop it on this window.", SchematicManager.WrappedTextStyle);
    }

    private void DrawList()
    {
        GUILayout.Label("From the output directory", SchematicManager.HeaderStyle);
        GUILayout.Label("Double-click a schematic to import it, or select it and use the button below.", SchematicManager.WrappedTextStyle);

        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            _search = _searchField.OnToolbarGUI(_search);

            if (GUILayout.Button("Refresh", EditorStyles.toolbarButton, GUILayout.Width(60)))
                Refresh();
        }

        List<Entry> found = _entries.Where(x => x.Name.IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
        if (found.Count == 0)
        {
            EditorGUILayout.HelpBox(_entries.Count == 0
                ? $"There are no schematics in \"{SchematicManager.Config.ExportPath}\"."
                : "No schematic has this name.", MessageType.Info);
            return;
        }

        DrawColumnHeaders();

        using (EditorGUILayout.ScrollViewScope scrollView = new(_scroll))
        {
            _scroll = scrollView.scrollPosition;

            for (int i = 0; i < found.Count; i++)
                DrawEntry(found[i], i % 2 == 1);
        }

        Entry selected = found.Find(x => x.Path == _selectedPath);
        using (new EditorGUI.DisabledScope(selected == null))
        {
            if (GUILayout.Button(selected == null ? "Select a schematic to import" : $"Import <b>{selected.Name}</b>", SchematicManager.ButtonStyle, GUILayout.Height(34)))
                Import(selected.Path);
        }

        EditorGUILayout.Space();
    }

    private void DrawColumnHeaders()
    {
        Rect row = GUILayoutUtility.GetRect(0f, 24f, GUILayout.ExpandWidth(true));

        // Rows are narrower when the list has a scrollbar.
        if (_rowWidth > 0f)
            row.width = _rowWidth;

        foreach (Column column in Enum.GetValues(typeof(Column)))
        {
            string arrow = column != _sortColumn ? string.Empty : _isDescending ? " \u25BC" : " \u25B2";
            if (!GUI.Button(GetColumnRect(row, column), column + arrow, SchematicManager.ColumnHeaderStyle))
                continue;

            // Names start from A, but the biggest and the newest schematics are more useful at the top.
            _isDescending = column == _sortColumn ? !_isDescending : column != Column.Name;
            _sortColumn = column;
            Sort();

            // The list has already been read for this event.
            GUIUtility.ExitGUI();
        }
    }

    private static Rect GetColumnRect(Rect row, Column column)
    {
        const float blocksWidth = 110f;
        const float dateWidth = 150f;

        return column switch
        {
            Column.Name => new Rect(row.x, row.y, row.width - blocksWidth - dateWidth, row.height),
            Column.Blocks => new Rect(row.xMax - blocksWidth - dateWidth, row.y, blocksWidth, row.height),
            _ => new Rect(row.xMax - dateWidth, row.y, dateWidth, row.height),
        };
    }

    private void DrawEntry(Entry entry, bool isOdd)
    {
        Rect row = GUILayoutUtility.GetRect(0f, 28f, GUILayout.ExpandWidth(true));

        if (entry.Path == _selectedPath)
            EditorGUI.DrawRect(row, SelectedColor);
        else if (isOdd)
            EditorGUI.DrawRect(row, OddColor);

        GUI.Label(GetColumnRect(row, Column.Name), new GUIContent(entry.Name, entry.Path), SchematicManager.CellStyle);
        GUI.Label(GetColumnRect(row, Column.Blocks), entry.BlockCount?.ToString() ?? ".zip", SchematicManager.CellStyle);
        GUI.Label(GetColumnRect(row, Column.Date), entry.Date.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), SchematicManager.CellStyle);

        Event current = Event.current;
        if (current.type == EventType.Repaint && _rowWidth != row.width)
        {
            // The column headers are already drawn with the old width.
            _rowWidth = row.width;
            _window.Repaint();
        }

        if (current.type != EventType.MouseDown || current.button != 0 || !row.Contains(current.mousePosition))
            return;

        _selectedPath = entry.Path;

        if (current.clickCount == 2)
            Import(entry.Path);

        current.Use();
        _window.Repaint();
    }

    private void HandleDrop()
    {
        Event current = Event.current;
        if (current.type is not (EventType.DragUpdated or EventType.DragPerform) || DragAndDrop.paths.Length == 0)
            return;

        DragAndDrop.visualMode = DragAndDropVisualMode.Copy;

        if (current.type == EventType.DragPerform)
        {
            DragAndDrop.AcceptDrag();

            // On Linux Unity sometimes gives a placeholder instead of the real path.
            if (DragAndDrop.paths.Contains("unity/external"))
                _window.ShowNotification(new GUIContent("Unity couldn't read the path. Drop it again or paste it."));
            else
                Import(DragAndDrop.paths);
        }

        current.Use();
    }

    // Importing changes the scene and can take long, so wait until the window is drawn.
    private void Import(params string[] paths) => EditorApplication.delayCall += () =>
    {
        int count = 0;
        foreach (string path in paths)
        {
            try
            {
                if (Decompiler.Import(path))
                    count++;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        if (_window != null)
            _window.ShowNotification(new GUIContent(count == paths.Length ? "Imported!" : "Import failed. See the Console."));
    };

    // File managers can copy a path in quotes or as a link.
    public static string CleanPath(string path)
    {
        path = path.Trim().Trim('"', '\'');
        return path.StartsWith("file://") ? new Uri(path).LocalPath : path;
    }

    private static int CountBlocks(FileInfo json)
    {
        if (BlockCounts.TryGetValue(json.FullName, out (DateTime Date, int Count) cached) && cached.Date == json.LastWriteTimeUtc)
            return cached.Count;

        const string key = "\"BlockType\":";
        string text = File.ReadAllText(json.FullName);
        int count = 0;

        for (int i = text.IndexOf(key, StringComparison.Ordinal); i >= 0; i = text.IndexOf(key, i + key.Length, StringComparison.Ordinal))
            count++;

        BlockCounts[json.FullName] = (json.LastWriteTimeUtc, count);
        return count;
    }
}
