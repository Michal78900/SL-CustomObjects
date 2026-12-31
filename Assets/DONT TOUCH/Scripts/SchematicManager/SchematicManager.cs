using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using DONT_TOUCH.Scripts.Modifiers;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public class SchematicManager : EditorWindow
{
    private enum Tab
    {
        Export,
        Import,
        Settings,
    }

    public static Config Config { get; private set; }

    public static string ConfigPath { get; }

    static SchematicManager()
    {
        EditorApplication.playModeStateChanged += LogPlayModeState;

        ConfigPath = Path.Combine(Directory.GetCurrentDirectory(), "Assets", "config.json");
        Config = File.Exists(ConfigPath) ? JsonConvert.DeserializeObject<Config>(File.ReadAllText(ConfigPath)) : new Config();
        _prevConfig = new Config(Config);
    }

    [MenuItem("SchematicManager/Compile all _F6")]
    public static void CompileAllButton()
    {
        Debug.ClearDeveloperConsole();
        CompileAll(false);
    }

    [MenuItem("SchematicManager/Open schematics directory")]
    public static void OpenDirectory()
    {
        string path = Config.GetOutputPath();
        if (!Directory.Exists(path))
            Directory.CreateDirectory(path);

        System.Diagnostics.Process.Start(path);
    }

    private static void LogPlayModeState(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode)
            CompileAll(false);
    }

    /// <summary>
    /// Exports all checked schematics and uploads them to the server.
    /// </summary>
    public static void CompileAllAndUpload()
    {
        Debug.ClearDeveloperConsole();
        CompileAll(true);
    }

    private static void CompileAll(bool isUploading)
    {
        Schematic[] schematics = FindObjectsOfType<Schematic>();
        Schematic[] turnedOn = schematics.Where(x => x.ExportWithAll).ToArray();

        if (schematics.Length == 0)
            Debug.LogWarning("Nothing was exported, because there are no active schematics in the scene.");
        else if (turnedOn.Length == 0)
            Debug.LogWarning("Nothing was exported, because all schematics are unchecked. Check them in the menu SchematicManager > Export.");
        else
            CompileAndUpload(turnedOn, isUploading);
    }

    private static void CompileAndUpload(Schematic[] schematics, bool isUploading)
    {
        List<string> names = Compile(schematics);
        if (!isUploading || names.Count == 0 || !SchematicServer.Upload(names))
            return;

        foreach (SchematicManager window in Resources.FindObjectsOfTypeAll<SchematicManager>())
            ShowResult(window, "Uploaded", names, names.Count == schematics.Length);
    }

    /// <summary>
    /// Exports the schematics. A problem with one of them doesn't stop the others.
    /// </summary>
    /// <returns>Names of the exported schematics.</returns>
    public static List<string> Compile(params Schematic[] schematics)
    {
        List<string> names = new();
        Schematic[] applied = schematics.Select(ApplyModifiers).ToArray();

        try
        {
            List<SchematicProblem> problems = SchematicProblem.Find(applied);

            foreach (SchematicProblem problem in problems)
            {
                // The temporary copy will be gone when someone clicks the message.
                Schematic original = schematics[Array.IndexOf(applied, problem.Schematic)];
                UnityEngine.Object source = original == problem.Schematic ? problem.Source : original;

                if (problem.IsError)
                    Debug.LogError($"<color=red><b>{original.name}</b> was not exported! {problem.Text}</color>", source);
                else
                    Debug.LogWarning($"<b>{original.name}</b>: {problem.Text}", source);
            }

            for (int i = 0; i < schematics.Length; i++)
            {
                if (problems.Any(x => x.IsError && x.Schematic == applied[i]))
                    continue;

                try
                {
                    applied[i].CompileSchematic();
                    names.Add(schematics[i].name);
                }
                catch (Exception exception)
                {
                    Debug.LogError($"<color=red><b>{schematics[i].name}</b> was not exported!</color>", schematics[i]);
                    Debug.LogException(exception, schematics[i]);
                }
            }
        }
        finally
        {
            foreach (Schematic copy in applied.Except(schematics))
                DestroyImmediate(copy.gameObject);
        }

        foreach (SchematicManager window in Resources.FindObjectsOfTypeAll<SchematicManager>())
        {
            window.Refresh();
            ShowResult(window, "Exported", names, names.Count == schematics.Length);
        }

        if (Config.OpenDirectoryAfterCompiling && names.Count > 0)
            OpenDirectory();

        return names;
    }

    /// <summary>
    /// Applies modifiers on a temporary copy, so they stay in the scene.
    /// </summary>
    /// <returns>The same schematic if it has no modifiers.</returns>
    private static Schematic ApplyModifiers(Schematic schematic)
    {
        if (schematic.GetComponentsInChildren<ModifierBase>().Length == 0)
            return schematic;

        Schematic copy = Instantiate(schematic);
        copy.name = schematic.name;

        foreach (ModifierBase modifier in copy.GetComponentsInChildren<ModifierBase>())
        {
            // Null means that it was already applied together with another one. A modifier on the root would copy the whole schematic.
            if (modifier != null && modifier.transform != copy.transform)
                modifier.ApplyAll(false);
        }

        return copy;
    }

    /// <summary>
    /// Shows a message like "Imported ColorTest" in the window.
    /// </summary>
    public static void ShowResult(EditorWindow window, string action, List<string> names, bool isSuccess)
    {
        // A long list wouldn't fit in the window.
        string text = names.Count switch
        {
            0 => $"Nothing was {action.ToLowerInvariant()}",
            <= 3 => $"{action} <b>{string.Join("</b>, <b>", names)}</b>",
            _ => $"{action} <b>{names.Count}</b> schematics",
        };

        // Notifications have rich text turned off, and the style that they use isn't public.
        PropertyInfo property = typeof(EditorStyles).GetProperty("notificationText", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        if (property?.GetValue(null) is GUIStyle style)
            style.richText = true;
        else
            text = text.Replace("<b>", string.Empty).Replace("</b>", string.Empty);

        // The text gets smaller when a line doesn't fit in the window, so keep the lines short.
        window.ShowNotification(new GUIContent(isSuccess ? text : $"{text}.\nThere were errors, see the Console."));
    }

    [MenuItem("SchematicManager/Export")]
    private static void ShowExport() => ShowWindow(Tab.Export);

    [MenuItem("SchematicManager/Import Schematic/Choose from list")]
    private static void ShowImport() => ShowWindow(Tab.Import);

    [MenuItem("SchematicManager/Settings")]
    private static void ShowSettings() => ShowWindow(Tab.Settings);

    private static void ShowWindow(Tab tab)
    {
        SchematicManager window = GetWindow<SchematicManager>("Schematic Manager");
        window.minSize = new Vector2(460, 300);
        window._tab = tab;
    }

    private void OnEnable()
    {
        _exportTab = new SchematicExportTab(this);
        _importTab = new SchematicImportTab(this);
        ObjectChangeEvents.changesPublished += OnObjectsChanged;
        Refresh();
    }

    private void OnDisable() => ObjectChangeEvents.changesPublished -= OnObjectsChanged;

    // The files can change when the user is in another window.
    private void OnFocus() => Refresh();

    private void OnHierarchyChange() => _isSceneChanged = true;

    // It's also called when a property changes in the Inspector.
    private void OnObjectsChanged(ref ObjectChangeEventStream stream) => _isSceneChanged = true;

    // Dragging an object changes it all the time, and this is called only 10 times per second.
    private void OnInspectorUpdate()
    {
        if (!_isSceneChanged || _tab != Tab.Export)
            return;

        _isSceneChanged = false;
        _exportTab.Refresh();
        Repaint();
    }

    private void Refresh()
    {
        _exportTab?.Refresh();
        _importTab?.Refresh();
        Repaint();
    }

    private void OnGUI()
    {
        EditorGUILayout.Space();
        int tab = DrawTabs((int)_tab, Enum.GetNames(typeof(Tab)), 36f);
        if (tab != (int)_tab)
        {
            _tab = (Tab)tab;

            // The rest of the window still has the layout of the previous tab.
            GUI.FocusControl(null);
            Repaint();
            GUIUtility.ExitGUI();
        }

        EditorGUILayout.Space();

        switch (_tab)
        {
            case Tab.Export:
                _exportTab.Draw();
                break;

            case Tab.Import:
                _importTab.Draw();
                break;

            case Tab.Settings:
                using (EditorGUILayout.ScrollViewScope scrollView = new(_settingsScroll))
                {
                    _settingsScroll = scrollView.scrollPosition;
                    DrawSettings();
                }

                break;
        }
    }

    // GUILayout.Toolbar ignores the font size.
    /// <returns>The index of the selected tab.</returns>
    public static int DrawTabs(int selected, string[] names, float height)
    {
        int clicked = selected;

        using (new EditorGUILayout.HorizontalScope())
        {
            for (int i = 0; i < names.Length; i++)
            {
                GUIStyle style = i == 0 ? LeftTabStyle : i == names.Length - 1 ? RightTabStyle : MiddleTabStyle;
                if (GUILayout.Toggle(i == selected, names[i], style, GUILayout.Height(height)) && i != selected)
                    clicked = i;
            }
        }

        return clicked;
    }

    private void DrawSettings()
    {
        GUILayout.Label("General", HeaderStyle);
        DrawOutputDirectory();

        Config.OpenDirectoryAfterCompiling = DrawToggle(Config.OpenDirectoryAfterCompiling, "Open the directory after exporting", string.Empty);
        Config.ZipCompiledSchematics = DrawToggle(Config.ZipCompiledSchematics, "Export as .zip", "Saves every schematic as one .zip file instead of a directory.");
        Config.HideUnityObjects = DrawToggle(Config.HideUnityObjects, "Show only MER Blocks in the GameObject menu", "Hides Unity's own objects, like 3D Object > Cube, because they are not exported.");

        EditorGUILayout.Space();
        SchematicServer.DrawSettings();

        SaveConfig();
    }

    private void DrawOutputDirectory()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            DrawLabel("Output directory", "Exported schematics are saved here. Clear it to use the default directory on the desktop.");
            string newPath = SchematicImportTab.CleanPath(EditorGUILayout.DelayedTextField(Config.ExportPath, TextFieldStyle, GUILayout.Height(24)));

            if (newPath.Length == 0)
            {
                // A text field that is being edited wouldn't show the default path.
                GUI.FocusControl(null);
                newPath = Config.DefaultExportPath;
            }

            Config.ExportPath = newPath;

            if (GUILayout.Button("Browse", ButtonStyle, GUILayout.Width(80), GUILayout.Height(24)))
            {
                string path = EditorUtility.OpenFolderPanel("Select output directory", Config.ExportPath, "");
                if (!string.IsNullOrEmpty(path))
                {
                    GUI.FocusControl(null);
                    Config.ExportPath = path;
                }

                // The dialog interrupts drawing the window.
                SaveConfig();
                GUIUtility.ExitGUI();
            }

            if (GUILayout.Button("Open", ButtonStyle, GUILayout.Width(60), GUILayout.Height(24)))
                OpenDirectory();
        }

        if (!Directory.Exists(Config.ExportPath) && Config.ExportPath != Config.DefaultExportPath)
            EditorGUILayout.HelpBox($"This directory doesn't exist. Until you create it, schematics are saved in \"{Config.DefaultExportPath}\".", MessageType.Warning);
    }

    public static bool DrawToggle(bool value, string text, string tooltip) =>
        EditorGUILayout.ToggleLeft(new GUIContent(text, tooltip), value, TextStyle, GUILayout.Height(24));

    // Shows the name of a field on its left side.
    public static void DrawLabel(string text, string tooltip) =>
        GUILayout.Label(new GUIContent(text, tooltip), TextStyle, GUILayout.Width(LabelWidth), GUILayout.Height(24));

    private void SaveConfig()
    {
        if (Config.HasSameSettings(_prevConfig))
            return;

        if (Config.HideUnityObjects != _prevConfig.HideUnityObjects)
            UnityObjectsMenu.Refresh();

        _prevConfig = _prevConfig.CopyProperties(Config);
        File.WriteAllText(ConfigPath, JsonConvert.SerializeObject(Config, Formatting.Indented));
        Refresh();
    }

    // The default text of the editor is too small for a list.
    public static GUIStyle HeaderStyle => _headerStyle ??= new GUIStyle(EditorStyles.boldLabel) { fontSize = 16, alignment = TextAnchor.MiddleLeft };

    public static GUIStyle TextStyle => _textStyle ??= new GUIStyle(EditorStyles.label) { fontSize = 14, alignment = TextAnchor.MiddleLeft };

    public static GUIStyle CellStyle => _cellStyle ??= new GUIStyle(TextStyle) { padding = new RectOffset(6, 2, 0, 0) };

    public static GUIStyle ColumnHeaderStyle => _columnHeaderStyle ??= new GUIStyle(EditorStyles.toolbarButton)
    {
        fontSize = 14,
        alignment = TextAnchor.MiddleLeft,
        padding = new RectOffset(6, 2, 0, 0),
        fixedHeight = 0f,
    };

    public static GUIStyle WrappedTextStyle => _wrappedTextStyle ??= new GUIStyle(TextStyle) { wordWrap = true };

    public static GUIStyle HintStyle => _hintStyle ??= new GUIStyle(WrappedTextStyle)
    {
        fontSize = 13,
        richText = true,
        normal = { textColor = EditorGUIUtility.isProSkin ? new Color(0.6f, 0.6f, 0.6f) : new Color(0.35f, 0.35f, 0.35f) },
    };

    public static GUIStyle OneLineHintStyle => _oneLineHintStyle ??= new GUIStyle(HintStyle) { wordWrap = false, richText = false, clipping = TextClipping.Clip };

    public static GUIStyle ProblemStyle => _problemStyle ??= new GUIStyle(WrappedTextStyle) { richText = true };

    public static GUIStyle TextFieldStyle => _textFieldStyle ??= new GUIStyle(EditorStyles.textField) { fontSize = 14, alignment = TextAnchor.MiddleLeft };

    public static GUIStyle ButtonStyle => _buttonStyle ??= new GUIStyle(GUI.skin.button) { fontSize = 14, richText = true };

    private static GUIStyle LeftTabStyle => _leftTabStyle ??= CreateTabStyle("ButtonLeft");

    private static GUIStyle MiddleTabStyle => _middleTabStyle ??= CreateTabStyle("ButtonMid");

    private static GUIStyle RightTabStyle => _rightTabStyle ??= CreateTabStyle("ButtonRight");

    private static GUIStyle CreateTabStyle(string original) => new(GUI.skin.GetStyle(original)) { fontSize = 16, fixedHeight = 0f };

    public static GUIStyle UnityRichTextStyle
    {
        get
        {
            if (_settingsStyle != null)
                return _settingsStyle;

            _settingsStyle = new GUIStyle
            {
                richText = true,
            };

            return _settingsStyle;
        }
    }

    public const float LabelWidth = 120f;
    private static GUIStyle _headerStyle;
    private static GUIStyle _textStyle;
    private static GUIStyle _wrappedTextStyle;
    private static GUIStyle _hintStyle;
    private static GUIStyle _oneLineHintStyle;
    private static GUIStyle _problemStyle;
    private static GUIStyle _cellStyle;
    private static GUIStyle _columnHeaderStyle;
    private static GUIStyle _textFieldStyle;
    private static GUIStyle _buttonStyle;
    private static GUIStyle _leftTabStyle;
    private static GUIStyle _middleTabStyle;
    private static GUIStyle _rightTabStyle;
    private static GUIStyle _settingsStyle;
    private static Config _prevConfig;

    [SerializeField] private Tab _tab;
    private Vector2 _settingsScroll;
    private bool _isSceneChanged;
    private SchematicExportTab _exportTab;
    private SchematicImportTab _importTab;
}