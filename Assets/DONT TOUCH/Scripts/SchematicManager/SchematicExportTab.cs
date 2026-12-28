using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// The tab of <see cref="SchematicManager"/> that lists schematics in the open scene and exports them.
/// </summary>
public class SchematicExportTab
{
    private const int MaxVisibleProblems = 4;

    private readonly SchematicList _list;
    private List<SchematicProblem> _problems = new();

    public SchematicExportTab(EditorWindow window)
    {
        _list = new SchematicList(window, "Last export", "never", true);

        _list.Clicked += entry =>
        {
            Selection.activeGameObject = entry.Schematic.gameObject;
            EditorGUIUtility.PingObject(entry.Schematic.gameObject);
        };

        // Exporting can take long, so wait until the window is drawn.
        _list.DoubleClicked += entry => EditorApplication.delayCall += () => SchematicManager.Compile(entry.Schematic);
    }

    public void Refresh()
    {
        Schematic[] schematics = Object.FindObjectsOfType<Schematic>();
        _problems = SchematicProblem.Find(schematics.Where(x => x.ExportWithAll).ToArray())
            .OrderByDescending(x => x.IsError)
            .ToList();

        _list.SetEntries(schematics.Select(CreateEntry));
    }

    private SchematicList.Entry CreateEntry(Schematic schematic)
    {
        // Errors are first, so they are more important than warnings.
        SchematicProblem problem = _problems.Find(x => x.Schematic == schematic);

        return new SchematicList.Entry
        {
            Id = schematic.GetInstanceID().ToString(),
            Name = schematic.name,
            Tooltip = problem?.Text ?? "Double-click to export only this schematic.",
            Icon = problem == null ? null : GetIcon(problem),
            BlockCount = schematic.GetComponentsInChildren<SchematicBlock>().Count(x => x != schematic && !x.CompareTag("EditorOnly")),
            Date = GetLastExport(schematic.name),
            Schematic = schematic,
        };
    }

    public void Draw()
    {
        // Objects can be removed before the window knows that the scene has changed.
        if (_list.Entries.Any(x => x.Schematic == null) || _problems.Any(x => x.Schematic == null))
            Refresh();

        GUILayout.Label("Schematics in the scene", SchematicManager.HeaderStyle);

        if (_list.Entries.Count == 0)
        {
            EditorGUILayout.HelpBox("There are no active schematics in the scene. To add one, right-click in the Hierarchy and choose MER Blocks > Empty (Schematic).", MessageType.Info);
            return;
        }

        GUILayout.Label("Double-click a schematic to export only that one. Uncheck the ones that F6 should skip.", SchematicManager.WrappedTextStyle);
        _list.Draw();
        DrawProblems();
        DrawUploadHint();

        int count = _list.Entries.Count(x => x.Schematic.ExportWithAll);
        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUI.DisabledScope(count == 0))
            {
                string text = count == 0 ? "Check a schematic to export" : $"Export <b>{count}</b> {(count == 1 ? "schematic" : "schematics")} (F6)";
                if (GUILayout.Button(text, SchematicManager.ButtonStyle, GUILayout.Height(34)))
                    EditorApplication.delayCall += SchematicManager.CompileAllButton;
            }

            if (GUILayout.Button("Open directory", SchematicManager.ButtonStyle, GUILayout.Height(34), GUILayout.Width(130)))
                SchematicManager.OpenDirectory();
        }

        if (SchematicServer.IsConfigured)
        {
            using (new EditorGUI.DisabledScope(count == 0))
            {
                if (GUILayout.Button("Export and upload to the server", SchematicManager.ButtonStyle, GUILayout.Height(34)))
                    EditorApplication.delayCall += SchematicManager.CompileAllAndUpload;
            }
        }

        EditorGUILayout.Space();
    }

    private void DrawProblems()
    {
        foreach (SchematicProblem problem in _problems.Take(MaxVisibleProblems))
        {
            GUIContent content = new($"<b>{problem.Schematic.name}</b>: {problem.Text}", GetIcon(problem), "Click to select the object.");
            bool isClicked = GUILayout.Button(content, SchematicManager.ProblemStyle);
            EditorGUIUtility.AddCursorRect(GUILayoutUtility.GetLastRect(), MouseCursor.Link);

            if (!isClicked || problem.Source == null)
                continue;

            Selection.activeObject = problem.Source is Component component ? component.gameObject : problem.Source;
            EditorGUIUtility.PingObject(Selection.activeObject);
        }

        if (_problems.Count > MaxVisibleProblems)
            GUILayout.Label($"...and {_problems.Count - MaxVisibleProblems} more.", SchematicManager.TextStyle);
    }

    private static Texture GetIcon(SchematicProblem problem) =>
        EditorGUIUtility.IconContent(problem.IsError ? "console.erroricon.sml" : "console.warnicon.sml").image;

    private static void DrawUploadHint()
    {
        // The schematics are already saved on a server, or can be uploaded to it with the button below.
        if (SchematicServer.IsConfigured || SchematicManager.Config.ExportPath.Replace('\\', '/').TrimEnd('/').EndsWith("MER/Schematics"))
            return;

        string files = SchematicManager.Config.ZipCompiledSchematics ? "unzip the exported files" : "copy the exported folders";
        GUILayout.Label($"To use them in the game, {files} to LabAPI/configs/MER/Schematics on your server, or enter its SFTP details in Settings.", SchematicManager.WrappedTextStyle);
    }

    private static DateTime? GetLastExport(string name)
    {
        string path = Path.Combine(SchematicManager.Config.GetOutputPath(), name);

        return new[] { Path.Combine(path, $"{name}.json"), $"{path}.zip" }
            .Where(File.Exists)
            .Select(x => (DateTime?)File.GetLastWriteTime(x))
            .Max();
    }
}
