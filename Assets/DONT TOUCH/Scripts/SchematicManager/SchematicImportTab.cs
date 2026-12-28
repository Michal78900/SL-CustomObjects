using System;
using System.Collections.Generic;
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
    // Reading big files takes a while, so do it again only when they change.
    private static readonly Dictionary<string, (DateTime Date, int Count)> BlockCounts = new();

    private readonly EditorWindow _window;
    private readonly SearchField _searchField = new();
    private readonly SchematicList _localList;
    private readonly SchematicList _serverList;
    private string _search = string.Empty;
    private string _path = string.Empty;
    private bool _isServerVisible;
    private string _loadedServer;

    public SchematicImportTab(EditorWindow window)
    {
        _window = window;
        _localList = new SchematicList(window, "Date", string.Empty, false);
        _localList.DoubleClicked += entry => Import(entry.Id);
        _serverList = new SchematicList(window, "Date", string.Empty, false, false);
        _serverList.DoubleClicked += entry => ImportFromServer(entry.Id);
    }

    public void Refresh() => _localList.SetEntries(GetExportedSchematics());

    private static IEnumerable<SchematicList.Entry> GetExportedSchematics()
    {
        if (!Directory.Exists(SchematicManager.Config.ExportPath))
            yield break;

        DirectoryInfo exportDirectory = new(SchematicManager.Config.ExportPath);

        foreach (DirectoryInfo directory in exportDirectory.GetDirectories())
        {
            FileInfo json = new(Path.Combine(directory.FullName, $"{directory.Name}.json"));
            if (json.Exists)
                yield return CreateEntry(directory.Name, directory.FullName, CountBlocks(json), json.LastWriteTime);
        }

        foreach (FileInfo zip in exportDirectory.GetFiles("*.zip"))
            yield return CreateEntry(Path.GetFileNameWithoutExtension(zip.Name), zip.FullName, null, zip.LastWriteTime);
    }

    private static SchematicList.Entry CreateEntry(string name, string path, int? blockCount, DateTime date) =>
        new() { Id = path, Name = name, Tooltip = path, BlockCount = blockCount, Date = date };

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
        GUILayout.Label("Exported schematics", SchematicManager.HeaderStyle);

        if (SchematicServer.IsConfigured)
            DrawSource();
        else
            _isServerVisible = false;

        GUILayout.Label("Double-click a schematic to import it, or select it and use the button below.", SchematicManager.WrappedTextStyle);

        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            _search = _searchField.OnToolbarGUI(_search);

            if (GUILayout.Button("Refresh", EditorStyles.toolbarButton, GUILayout.Width(60)))
            {
                if (_isServerVisible)
                    EditorApplication.delayCall += LoadServerList;
                else
                    Refresh();
            }
        }

        if (_isServerVisible && _loadedServer != SchematicServer.Address)
        {
            EditorGUILayout.HelpBox($"Click Refresh to connect to {SchematicServer.Address}.", MessageType.Info);
            return;
        }

        SchematicList list = _isServerVisible ? _serverList : _localList;
        if (list.Entries.Count == 0)
        {
            EditorGUILayout.HelpBox($"There are no schematics {(_isServerVisible ? "on the server" : $"in \"{SchematicManager.Config.ExportPath}\"")}.", MessageType.Info);
            return;
        }

        SchematicList.Entry selected = list.Draw(_search);
        using (new EditorGUI.DisabledScope(selected == null))
        {
            if (GUILayout.Button(selected == null ? "Select a schematic to import" : $"Import <b>{selected.Name}</b>", SchematicManager.ButtonStyle, GUILayout.Height(34)))
            {
                if (_isServerVisible)
                    ImportFromServer(selected.Id);
                else
                    Import(selected.Id);
            }
        }

        EditorGUILayout.Space();
    }

    private void DrawSource()
    {
        bool isServerVisible = SchematicManager.DrawTabs(_isServerVisible ? 1 : 0, new[] { "This computer", "Server" }, 28f) == 1;
        if (isServerVisible == _isServerVisible)
            return;

        _isServerVisible = isServerVisible;

        if (isServerVisible && _loadedServer != SchematicServer.Address)
            EditorApplication.delayCall += LoadServerList;

        // The rest of the window still has the layout of the previous list.
        _window.Repaint();
        GUIUtility.ExitGUI();
    }

    private void LoadServerList()
    {
        List<(string FileName, DateTime Date)> schematics = SchematicServer.GetSchematics();
        if (schematics == null)
            return;

        _serverList.SetEntries(schematics.Select(x => new SchematicList.Entry { Id = x.FileName, Name = x.FileName, Tooltip = x.FileName, Date = x.Date }));
        _loadedServer = SchematicServer.Address;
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
    private void Import(params string[] paths) => EditorApplication.delayCall += () => ImportNow(paths);

    private void ImportFromServer(string fileName) => EditorApplication.delayCall += () =>
    {
        string temporaryPath = Path.GetFullPath(FileUtil.GetUniqueTempPathInProject());

        try
        {
            string path = SchematicServer.Download(fileName, temporaryPath);
            if (path != null)
                ImportNow(path);
        }
        finally
        {
            if (Directory.Exists(temporaryPath))
                Directory.Delete(temporaryPath, true);
        }
    };

    private void ImportNow(params string[] paths)
    {
        List<string> names = new();
        bool isSuccess = true;

        foreach (string path in paths)
        {
            try
            {
                isSuccess &= Decompiler.Import(path, names);
            }
            catch (Exception exception)
            {
                isSuccess = false;
                Debug.LogException(exception);
            }
        }

        if (_window != null)
            SchematicManager.ShowResult(_window, "Imported", names, isSuccess);
    }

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
