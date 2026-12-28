using Newtonsoft.Json;
using System;
using System.IO;
using DONT_TOUCH.Scripts.Modifiers;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public class SchematicManager : EditorWindow
{
    private enum Tab
    {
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
    private static void CompileAllButton()
    {
        Debug.ClearDeveloperConsole();

        if (!EditorApplication.isPlayingOrWillChangePlaymode)
        {
            if (FindObjectsOfType<ModifierBase>().Length > 0)
            {
                EditorApplication.ExecuteMenuItem("Edit/Play");
                return;
            }
        }

        CompileAll();
    }

    [MenuItem("SchematicManager/Open schematics directory")]
    private static void OpenDirectory()
    {
        if (!Directory.Exists(Config.ExportPath))
            Directory.CreateDirectory(Config.ExportPath);

        System.Diagnostics.Process.Start(Config.ExportPath);
    }

    private static void LogPlayModeState(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredPlayMode)
            return;

        ModifierBase[] modifiers = FindObjectsOfType<ModifierBase>();
        if (modifiers.Length > 0)
        {
            foreach (ModifierBase modifierBase in modifiers)
            {
                modifierBase.Apply = false;
                modifierBase.ApplyModifier();
                DestroyImmediate(modifierBase);
            }
        }

        CompileAll();
    }

    private static void CompileAll()
    {
        foreach (Schematic schematic in FindObjectsOfType<Schematic>())
        {
            schematic.CompileSchematic();
        }

        if (Config.OpenDirectoryAfterCompiling)
            OpenDirectory();
    }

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
        _importTab = new SchematicImportTab(this);
        _importTab.Refresh();
    }

    // The files can change when the user is in another window.
    private void OnFocus() => _importTab?.Refresh();

    private void OnGUI()
    {
        EditorGUILayout.Space();
        DrawTabs();
        EditorGUILayout.Space();

        if (_tab == Tab.Import)
            _importTab.Draw();
        else
            DrawSettings();
    }

    // GUILayout.Toolbar ignores the font size.
    private void DrawTabs()
    {
        string[] names = Enum.GetNames(typeof(Tab));

        using (new EditorGUILayout.HorizontalScope())
        {
            for (int i = 0; i < names.Length; i++)
            {
                bool isSelected = i == (int)_tab;
                GUIStyle style = i == 0 ? LeftTabStyle : i == names.Length - 1 ? RightTabStyle : MiddleTabStyle;

                if (!GUILayout.Toggle(isSelected, names[i], style, GUILayout.Height(36)) || isSelected)
                    continue;

                _tab = (Tab)i;

                // The rest of the window still has the layout of the previous tab.
                GUI.FocusControl(null);
                Repaint();
                GUIUtility.ExitGUI();
            }
        }
    }

    private void DrawSettings()
    {
        GUILayout.Label("Output directory", HeaderStyle);
        string newPath = SchematicImportTab.CleanPath(EditorGUILayout.DelayedTextField(Config.ExportPath, TextFieldStyle, GUILayout.Height(24)));
        if (newPath.Length > 0)
            Config.ExportPath = newPath;

        if (!Directory.Exists(Config.ExportPath) && Config.ExportPath != Config.DefaultExportPath)
            EditorGUILayout.HelpBox($"This directory doesn't exist. Until you create it, schematics are saved in \"{Config.DefaultExportPath}\".", MessageType.Warning);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Change output directory", ButtonStyle, GUILayout.Height(28)))
            {
                string path = EditorUtility.OpenFolderPanel("Select output path", Config.ExportPath, "");
                if (!string.IsNullOrEmpty(path))
                    Config.ExportPath = path;

                // The dialog interrupts drawing the window.
                SaveConfig();
                GUIUtility.ExitGUI();
            }

            if (GUILayout.Button("Reset output directory", ButtonStyle, GUILayout.Height(28)))
            {
                // A text field that is being edited wouldn't show the new path.
                GUI.FocusControl(null);
                Config.ExportPath = Config.DefaultExportPath;
            }

            if (GUILayout.Button("Open", ButtonStyle, GUILayout.Height(28)))
                OpenDirectory();
        }

        EditorGUILayout.Space();
        GUILayout.Label("Compiling", HeaderStyle);
        Config.OpenDirectoryAfterCompiling = EditorGUILayout.ToggleLeft("Open schematics directory after compiling", Config.OpenDirectoryAfterCompiling, TextStyle, GUILayout.Height(24));
        Config.ZipCompiledSchematics = EditorGUILayout.ToggleLeft("Put compiled schematics directly into .zip archives", Config.ZipCompiledSchematics, TextStyle, GUILayout.Height(24));

        SaveConfig();
    }

    private void SaveConfig()
    {
        if (Config.HasSameSettings(_prevConfig))
            return;

        _prevConfig = _prevConfig.CopyProperties(Config);
        File.WriteAllText(ConfigPath, JsonConvert.SerializeObject(Config, Formatting.Indented));
        _importTab.Refresh();
    }

    // The default text of the editor is too small for a list.
    public static GUIStyle HeaderStyle => _headerStyle ??= new GUIStyle(EditorStyles.boldLabel) { fontSize = 16 };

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

    private static GUIStyle _headerStyle;
    private static GUIStyle _textStyle;
    private static GUIStyle _wrappedTextStyle;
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
    private SchematicImportTab _importTab;
}