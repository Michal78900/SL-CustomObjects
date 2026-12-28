using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Renci.SshNet.Common;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The server settings in <see cref="SchematicManager"/> and moving schematics between that server and this computer.
/// </summary>
public static class SchematicServer
{
    private const string KeyPrefix = "SchematicManager.Sftp.";
    private const string DialogTitle = "Schematic server";
    private const int DefaultPort = 22;
    private static string _directory;

    // These settings are kept outside of the project, so they aren't shared together with it.
    private static string Host
    {
        get => EditorPrefs.GetString($"{KeyPrefix}Host");
        set => EditorPrefs.SetString($"{KeyPrefix}Host", value);
    }

    private static int Port
    {
        get => EditorPrefs.GetInt($"{KeyPrefix}Port", DefaultPort);
        set => EditorPrefs.SetInt($"{KeyPrefix}Port", value);
    }

    private static string Username
    {
        get => EditorPrefs.GetString($"{KeyPrefix}Username");
        set => EditorPrefs.SetString($"{KeyPrefix}Username", value);
    }

    private static string RemoteDirectory
    {
        get => EditorPrefs.GetString($"{KeyPrefix}Directory");
        set => EditorPrefs.SetString($"{KeyPrefix}Directory", value);
    }

    // Only the path is saved, the key stays where it is.
    private static string SavedKeyPath
    {
        get => EditorPrefs.GetString($"{KeyPrefix}PrivateKey");
        set => EditorPrefs.SetString($"{KeyPrefix}PrivateKey", value);
    }

    // The path was enough to use the key before this option existed.
    private static bool UsesPrivateKey
    {
        get => EditorPrefs.GetBool($"{KeyPrefix}UsesPrivateKey", SavedKeyPath.Length > 0);
        set => EditorPrefs.SetBool($"{KeyPrefix}UsesPrivateKey", value);
    }

    private static string PrivateKeyPath => UsesPrivateKey ? SavedKeyPath : string.Empty;

    private static bool IsExpanded
    {
        get => EditorPrefs.GetBool($"{KeyPrefix}IsExpanded");
        set => EditorPrefs.SetBool($"{KeyPrefix}IsExpanded", value);
    }

    // It's never saved on the disk and is forgotten when Unity is closed.
    private static string Password
    {
        get => SessionState.GetString($"{KeyPrefix}Password", string.Empty);
        set => SessionState.SetString($"{KeyPrefix}Password", value);
    }

    private static string FingerprintKey => $"{KeyPrefix}Fingerprint.{Host}:{Port}";

    /// <summary>
    /// The server and the user in one text.
    /// </summary>
    public static string Address => $"{Username}@{Host}:{Port}";

    public static bool IsConfigured => Host.Length > 0 && Username.Length > 0;

    public static void DrawSettings()
    {
        DrawHeader();
        if (!IsExpanded)
            return;

        string host = DrawField("Address", "You can find it in the panel of your hosting, together with the port and the username.", Host);
        if (host != Host)
        {
            string previousHost = Host;
            SetAddress(host);

            // Another server can have it in a different place.
            if (Host != previousHost)
                RemoteDirectory = string.Empty;
        }

        if (int.TryParse(DrawField("Port", string.Empty, Port.ToString()), out int port) && port is > 0 and <= 65535 && port != Port)
            Port = port;

        string username = DrawField("Username", string.Empty, Username);
        if (username != Username)
            Username = username;

        bool usesPrivateKey = SchematicManager.DrawToggle(UsesPrivateKey, "Use a key instead of a password", "Logs in with a private SSH key. The public key has to be added on the server.");
        if (usesPrivateKey != UsesPrivateKey)
        {
            GUI.FocusControl(null);
            UsesPrivateKey = usesPrivateKey;
        }

        if (usesPrivateKey)
            DrawPrivateKey();

        using (new EditorGUILayout.HorizontalScope())
        {
            SchematicManager.DrawLabel(usesPrivateKey ? "Key password" : "Password", usesPrivateKey ? "Leave it empty if the key has no password." : string.Empty);
            EditorGUI.BeginChangeCheck();
            string password = EditorGUILayout.PasswordField(Password, SchematicManager.TextFieldStyle, GUILayout.Height(24));
            if (EditorGUI.EndChangeCheck())
                Password = password;
        }

        DrawHint("<b>The password is not saved</b>. Enter it again after restarting Unity.");

        string directory = DrawField("Directory", "Where schematics are on the server. Leave it empty to find MER/Schematics automatically.", RemoteDirectory);
        if (directory != RemoteDirectory)
            RemoteDirectory = directory.Replace('\\', '/');

        EditorGUILayout.Space();

        using (new EditorGUI.DisabledScope(!IsConfigured))
        {
            if (GUILayout.Button("Test connection", SchematicManager.ButtonStyle, GUILayout.Height(28)))
                EditorApplication.delayCall += TestConnection;
        }
    }

    // The settings are hidden under it until they are needed.
    private static void DrawHeader()
    {
        Rect rect = GUILayoutUtility.GetRect(0f, 28f, GUILayout.ExpandWidth(true));
        EditorGUIUtility.AddCursorRect(rect, MouseCursor.Link);

        if (GUI.Button(rect, new GUIContent(string.Empty, "Upload schematics straight to your server and import them back."), GUIStyle.none))
        {
            GUI.FocusControl(null);
            IsExpanded = !IsExpanded;
        }

        if (Event.current.type == EventType.Repaint)
            EditorStyles.foldout.Draw(new Rect(rect.x + 3f, rect.y + 6f, 16f, 16f), false, false, IsExpanded, false);

        GUIContent title = new("Server (SFTP)");
        Rect titleRect = new(rect.x + 18f, rect.y, SchematicManager.HeaderStyle.CalcSize(title).x, rect.height);
        GUI.Label(titleRect, title, SchematicManager.HeaderStyle);

        // The fields below show the same.
        if (IsExpanded)
            return;

        Rect addressRect = Rect.MinMaxRect(titleRect.xMax + 12f, rect.y, rect.xMax, rect.yMax);
        GUI.Label(addressRect, IsConfigured ? Address : "Not set up", SchematicManager.OneLineHintStyle);
    }

    /// <summary>
    /// Uploads schematics that are already exported.
    /// </summary>
    /// <returns>False if they weren't uploaded. The user already knows why.</returns>
    public static bool Upload(IReadOnlyCollection<string> names)
    {
        string temporaryPath = Path.GetFullPath(FileUtil.GetUniqueTempPathInProject());

        try
        {
            List<string> directories = names.Select(x => GetDirectory(x, temporaryPath)).ToList();
            string remoteDirectory = Run(connection =>
            {
                string directory = FindDirectory(connection);
                connection.Upload(directories, directory);
                return directory;
            });

            if (remoteDirectory == null)
                return false;

            SaveDirectory(remoteDirectory);
            Debug.Log($"<color=#00FF00>Uploaded <b>{string.Join("</b>, <b>", names)}</b> to {Host}, directory \"{remoteDirectory}\".</color>");
            return true;
        }
        finally
        {
            if (Directory.Exists(temporaryPath))
                Directory.Delete(temporaryPath, true);
        }
    }

    /// <summary>
    /// Gets names of directories and .zip files with schematics on the server, and when they were changed.
    /// </summary>
    /// <returns>Null if it failed. The user already knows why.</returns>
    public static List<(string FileName, DateTime Date)> GetSchematics()
    {
        string directory = null;
        List<(string, DateTime)> schematics = Run(connection =>
        {
            directory = FindDirectory(connection);
            return connection.GetSchematics(directory);
        });

        if (schematics != null)
            SaveDirectory(directory);

        return schematics;
    }

    /// <summary>
    /// Downloads one schematic from <see cref="GetSchematics"/>.
    /// </summary>
    /// <returns>The path to it on this computer, or null if it failed. The user already knows why.</returns>
    public static string Download(string fileName, string localDirectory) =>
        Run(connection => connection.Download(FindDirectory(connection), fileName, localDirectory));

    private static void TestConnection()
    {
        string directory = Run(FindDirectory);
        if (directory == null)
            return;

        SaveDirectory(directory);
        EditorUtility.DisplayDialog(DialogTitle, $"Connected. Found the directory for schematics:\n{directory}", "OK");
    }

    // The directory could have been found automatically, so show it in the settings.
    private static void SaveDirectory(string directory)
    {
        RemoteDirectory = directory;

        // A text field that is being edited wouldn't show the new path.
        GUIUtility.keyboardControl = 0;
        UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
    }

    private static string FindDirectory(SftpConnection connection) => connection.FindDirectory(_directory) ??
        throw new DirectoryNotFoundException(string.IsNullOrWhiteSpace(_directory)
            ? "The directory MER/Schematics wasn't found on the server. Make sure that MER is installed and start the server once, because MER creates this directory. " +
              "If it's in an unusual place, enter its path in the settings."
            : $"The directory \"{_directory}\" doesn't exist on the server.");

    // Older versions of MER can't read .zip files, so the server always gets directories.
    private static string GetDirectory(string name, string temporaryPath)
    {
        string path = Path.Combine(SchematicManager.Config.GetOutputPath(), name);
        if (Directory.Exists(path))
            return path;

        ZipFile.ExtractToDirectory($"{path}.zip", temporaryPath);
        return Path.Combine(temporaryPath, name);
    }

    /// <summary>
    /// Connects to the server and shows the progress until the action ends.
    /// </summary>
    /// <returns>The result of the action, or null if it failed or was cancelled.</returns>
    private static T Run<T>(Func<SftpConnection, T> action) where T : class
    {
        if (UsesPrivateKey && PrivateKeyPath.Length == 0)
        {
            EditorUtility.DisplayDialog(DialogTitle, "Choose the private key in SchematicManager > Settings, or turn off logging in with a key.", "OK");
            return null;
        }

        if (Password.Length == 0 && PrivateKeyPath.Length == 0)
        {
            EditorUtility.DisplayDialog(DialogTitle, "Enter the password in SchematicManager > Settings. It's forgotten every time Unity is closed.", "OK");
            return null;
        }

        // Settings of the editor can't be read on another thread.
        _directory = RemoteDirectory;
        string trustedFingerprint = EditorPrefs.GetString(FingerprintKey);

        while (true)
        {
            using CancellationTokenSource cancellation = new();
            using SftpConnection connection = new(cancellation.Token)
            {
                Host = Host,
                Port = Port,
                Username = Username,
                Password = Password,
                PrivateKeyPath = PrivateKeyPath,
                TrustedFingerprint = trustedFingerprint,
            };

            Task<T> task = Task.Run(() => connection.Connect() ? action(connection) : null);

            try
            {
                while (!task.IsCompleted)
                {
                    if (EditorUtility.DisplayCancelableProgressBar(DialogTitle, connection.Status, connection.Progress))
                        cancellation.Cancel();

                    Thread.Sleep(50);
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            if (task.Exception != null || task.IsCanceled)
            {
                if (!cancellation.IsCancellationRequested)
                    ShowError(task.Exception.InnerException, connection);

                return null;
            }

            if (task.Result != null || cancellation.IsCancellationRequested)
                return task.Result;

            if (!AskIfTrusted(trustedFingerprint, connection.Fingerprint))
                return null;

            trustedFingerprint = connection.Fingerprint;
            EditorPrefs.SetString(FingerprintKey, trustedFingerprint);
        }
    }

    private static bool AskIfTrusted(string trustedFingerprint, string fingerprint)
    {
        string text = trustedFingerprint.Length == 0
            ? $"This is the first connection to {Host}. Is it your server?\n\nIts fingerprint is:\nSHA256:{fingerprint}"
            : $"{Host} has a different fingerprint than before. It's normal if the server was reinstalled or moved. Otherwise someone may be trying to steal your password.\n\n" +
              $"The new fingerprint is:\nSHA256:{fingerprint}";

        return EditorUtility.DisplayDialog(DialogTitle, text, "Trust and connect", "Cancel");
    }

    private static void ShowError(Exception exception, SftpConnection connection)
    {
        string text = exception switch
        {
            SshAuthenticationException => PrivateKeyPath.Length == 0
                ? "The server didn't accept the username or the password. Check them in the settings."
                : "The server didn't accept the username or the private key. Check them in the settings and if the public key is added on the server.",
            SocketException when connection.Addresses.Count == 0 => $"The address {Host} doesn't exist. Check it in the settings.",
            SocketException or SshOperationTimeoutException => $"Couldn't connect to {Host}:{Port} ({string.Join(", ", connection.Addresses)}). Check the address and the port.",
            SftpPermissionDeniedException => "This user doesn't have access to the directory with schematics.",
            _ => exception.Message,
        };

        Debug.LogError($"<color=red>The server can't be used!</color> {text}\n{exception}");
        EditorUtility.DisplayDialog(DialogTitle, text, "OK");
    }

    private static void DrawPrivateKey()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            SchematicManager.DrawLabel("Private key", "Only the path is saved, the key stays where it is.");
            string path = SchematicImportTab.CleanPath(EditorGUILayout.DelayedTextField(PrivateKeyPath, SchematicManager.TextFieldStyle, GUILayout.Height(24)));
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            if (path.StartsWith("~/"))
                path = Path.Combine(home, path.Substring(2));

            if (path != SavedKeyPath)
                SavedKeyPath = path;

            if (!GUILayout.Button("Browse", SchematicManager.ButtonStyle, GUILayout.Width(80), GUILayout.Height(24)))
                return;

            string selected = EditorUtility.OpenFilePanel("Select the private key", Path.Combine(home, ".ssh"), "");
            if (!string.IsNullOrEmpty(selected))
            {
                GUI.FocusControl(null);
                SavedKeyPath = selected;
            }

            // The dialog interrupts drawing the window.
            GUIUtility.ExitGUI();
        }
    }

    // Panels show the address in different ways, for example sftp://user@example.com:2022.
    private static void SetAddress(string address)
    {
        address = address.Trim();
        string link = address.Contains("://") ? address : $"sftp://{address}";

        if (!Uri.TryCreate(link, UriKind.Absolute, out Uri uri) || uri.Host.Length == 0)
        {
            Host = address;
            return;
        }

        Host = uri.Host;

        if (uri.Port > 0)
            Port = uri.Port;

        if (uri.UserInfo.Length > 0)
            Username = Uri.UnescapeDataString(uri.UserInfo.Split(':')[0]);
    }

    private static string DrawField(string label, string tooltip, string value)
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            SchematicManager.DrawLabel(label, tooltip);
            return EditorGUILayout.DelayedTextField(value, SchematicManager.TextFieldStyle, GUILayout.Height(24)).Trim();
        }
    }

    // Shows a short description under a field.
    private static void DrawHint(string text)
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Space(SchematicManager.LabelWidth + 6f);
            GUILayout.Label(text, SchematicManager.HintStyle);
        }

        GUILayout.Space(6f);
    }
}
