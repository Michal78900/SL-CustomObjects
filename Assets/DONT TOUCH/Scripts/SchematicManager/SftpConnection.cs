using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using Renci.SshNet;
using Renci.SshNet.Common;
using Renci.SshNet.Sftp;

/// <summary>
/// Sends schematics to a server and downloads them. It doesn't use Unity, so it can work on another thread.
/// </summary>
public class SftpConnection : IDisposable
{
    // Where servers keep schematics, depending on the hosting. The paths start in the directory opened after logging in.
    private static readonly string[] CommonDirectories =
    {
        "LabAPI/configs/MER/Schematics",
        ".config/SCP Secret Laboratory/LabAPI/configs/MER/Schematics",
        "AppData/Roaming/SCP Secret Laboratory/LabAPI/configs/MER/Schematics",
        "SCP Secret Laboratory/LabAPI/configs/MER/Schematics",
    };

    private const string TemporarySuffix = ".uploading";

    private readonly CancellationToken _token;
    private SftpClient _client;
    private long _doneBytes;
    private long _totalBytes;

    public SftpConnection(CancellationToken token) => _token = token;

    public string Host { get; set; }

    public int Port { get; set; }

    public string Username { get; set; }

    /// <summary>
    /// The password of the user, or of the private key if there is one.
    /// </summary>
    public string Password { get; set; }

    /// <summary>
    /// The file with the private key. If it's empty, the user logs in with the password.
    /// </summary>
    public string PrivateKeyPath { get; set; }

    /// <summary>
    /// The <see cref="Fingerprint"/> that the server had before.
    /// </summary>
    public string TrustedFingerprint { get; set; }

    /// <summary>
    /// The identity of the server. Another server can't have the same one.
    /// </summary>
    public string Fingerprint { get; private set; }

    /// <summary>
    /// The IP addresses of the server.
    /// </summary>
    public IReadOnlyList<IPAddress> Addresses { get; private set; } = Array.Empty<IPAddress>();

    public string Status { get; private set; } = "Connecting...";

    public float Progress => _totalBytes == 0 ? 0f : (float)_doneBytes / _totalBytes;

    /// <summary>
    /// Logs in to the server.
    /// </summary>
    /// <returns>False if <see cref="Fingerprint"/> isn't the trusted one. The password isn't sent then.</returns>
    public bool Connect()
    {
        // The library tries only the first address, but a server may not be available on all of them, for example on IPv6.
        Addresses = Dns.GetHostAddresses(Host);

        for (int i = 0; ; i++)
        {
            _token.ThrowIfCancellationRequested();

            try
            {
                return Connect(Addresses[i].ToString());
            }
            catch (Exception exception) when (exception is SocketException or SshOperationTimeoutException && i < Addresses.Count - 1)
            {
                _client.Dispose();
            }
        }
    }

    private bool Connect(string address)
    {
        ConnectionInfo info = new(address, Port, Username, CreateAuthenticationMethods())
        {
            Timeout = TimeSpan.FromSeconds(15),
        };

        // Mono in Unity can't check this type of keys, so ask the server for another one.
        foreach (string algorithm in info.HostKeyAlgorithms.Keys.Where(x => x.StartsWith("ecdsa")).ToList())
            info.HostKeyAlgorithms.Remove(algorithm);

        _client = new SftpClient(info);
        _client.HostKeyReceived += (_, args) =>
        {
            Fingerprint = args.FingerPrintSHA256;
            args.CanTrust = Fingerprint == TrustedFingerprint;
        };

        try
        {
            _client.Connect();
            return true;
        }
        catch (SshConnectionException) when (Fingerprint != null && Fingerprint != TrustedFingerprint)
        {
            return false;
        }
    }

    private AuthenticationMethod[] CreateAuthenticationMethods()
    {
        if (!string.IsNullOrEmpty(PrivateKeyPath))
            return new AuthenticationMethod[] { new PrivateKeyAuthenticationMethod(Username, ReadPrivateKey()) };

        // Some servers ask for the password in a different way.
        KeyboardInteractiveAuthenticationMethod keyboard = new(Username);
        keyboard.AuthenticationPrompt += (_, args) =>
        {
            foreach (AuthenticationPrompt prompt in args.Prompts)
                prompt.Response = Password;
        };

        return new AuthenticationMethod[] { new PasswordAuthenticationMethod(Username, Password), keyboard };
    }

    private PrivateKeyFile ReadPrivateKey()
    {
        try
        {
            return string.IsNullOrEmpty(Password) ? new PrivateKeyFile(PrivateKeyPath) : new PrivateKeyFile(PrivateKeyPath, Password);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new IOException($"The private key \"{PrivateKeyPath}\" doesn't exist.", exception);
        }
        catch (SshPassPhraseNullOrEmptyException exception)
        {
            throw new IOException("The private key is protected with a password. Enter it in the settings.", exception);
        }
        catch (NotImplementedException exception)
        {
            throw new IOException("This type of private key isn't supported. Use an Ed25519 or RSA key.", exception);
        }
        catch (Exception exception)
        {
            // A wrong password gives a different error for every type of key.
            throw new IOException("Couldn't read the private key. Check its password and if it's the right file: not the public one (.pub), " +
                                  "and exported to the OpenSSH format if it's from PuTTY (.ppk).", exception);
        }
    }

    /// <summary>
    /// Gets the directory with schematics on the server.
    /// </summary>
    /// <param name="directory">The directory chosen by the user. If it's empty, the common ones are checked.</param>
    /// <returns>Null if it doesn't exist.</returns>
    public string FindDirectory(string directory)
    {
        Status = "Looking for the directory...";
        string[] directories = string.IsNullOrWhiteSpace(directory) ? CommonDirectories : new[] { directory == "/" ? directory : directory.TrimEnd('/') };
        return directories.FirstOrDefault(_client.Exists);
    }

    /// <summary>
    /// Sends directories with schematics. The previous version of each one is replaced only after all its files are sent.
    /// </summary>
    public void Upload(IReadOnlyCollection<string> directories, string remoteDirectory)
    {
        _doneBytes = 0;
        _totalBytes = directories.SelectMany(Directory.GetFiles).Sum(x => new FileInfo(x).Length);

        foreach (string directory in directories)
        {
            string name = Path.GetFileName(directory);
            string path = $"{remoteDirectory}/{name}";
            string temporaryPath = $"{path}{TemporarySuffix}";

            Status = $"Sending {name}...";
            ThrowIfHasLinks(remoteDirectory, name);
            DeleteDirectory(temporaryPath);
            _client.CreateDirectory(temporaryPath);

            try
            {
                foreach (string file in Directory.GetFiles(directory))
                    UploadFile(file, $"{temporaryPath}/{Path.GetFileName(file)}");
            }
            catch when (_client.IsConnected)
            {
                DeleteDirectory(temporaryPath);
                throw;
            }

            DeleteDirectory(path);
            _client.RenameFile(temporaryPath, path);
        }
    }

    /// <summary>
    /// Gets names of directories and .zip files with schematics, and when they were changed.
    /// </summary>
    public List<(string FileName, DateTime Date)> GetSchematics(string remoteDirectory)
    {
        Status = "Reading the list of schematics...";

        // Checking what is inside of every directory would take too long.
        return GetFiles(remoteDirectory)
            .Where(x => !x.Name.StartsWith(".") && !x.Name.EndsWith(TemporarySuffix))
            .Where(x => x.IsDirectory || x.IsSymbolicLink || x.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            .Select(x => (x.Name, x.LastWriteTime))
            .ToList();
    }

    /// <summary>
    /// Downloads one directory or .zip file from <see cref="GetSchematics"/>.
    /// </summary>
    /// <returns>The path to it on this computer.</returns>
    public string Download(string remoteDirectory, string fileName, string localDirectory)
    {
        Status = $"Downloading {fileName}...";
        string remotePath = $"{remoteDirectory}/{fileName}";
        string localPath = GetLocalPath(localDirectory, fileName);
        SftpFileAttributes attributes = _client.GetAttributes(remotePath);

        if (!attributes.IsDirectory)
        {
            _totalBytes = attributes.Size;
            Directory.CreateDirectory(localDirectory);
            DownloadFile(remotePath, localPath);
            return localPath;
        }

        // Schematics don't have directories inside.
        List<ISftpFile> files = GetFiles(remotePath).Where(x => !x.IsDirectory).ToList();
        _totalBytes = files.Sum(x => x.Length);
        Directory.CreateDirectory(localPath);

        foreach (ISftpFile file in files)
            DownloadFile($"{remotePath}/{file.Name}", GetLocalPath(localPath, file.Name));

        return localPath;
    }

    public void Dispose() => _client?.Dispose();

    private void UploadFile(string path, string remotePath)
    {
        using FileStream file = File.OpenRead(path);
        using SftpFileStream remoteFile = _client.Open(remotePath, FileMode.CreateNew, FileAccess.Write);
        Copy(file, remoteFile);
    }

    private void DownloadFile(string remotePath, string path)
    {
        using SftpFileStream remoteFile = _client.OpenRead(remotePath);
        using FileStream file = File.Create(path);
        Copy(remoteFile, file);
    }

    // A broken or hostile server could use a name like "../file" to save it in another directory.
    private static string GetLocalPath(string directory, string fileName)
    {
        if (fileName != Path.GetFileName(fileName) || fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new IOException($"The file \"{fileName}\" on the server has a name that can't be used on this computer.");

        return Path.Combine(directory, fileName);
    }

    private void Copy(Stream source, Stream target)
    {
        byte[] buffer = new byte[32 * 1024];
        int count;

        while ((count = source.Read(buffer, 0, buffer.Length)) > 0)
        {
            _token.ThrowIfCancellationRequested();
            target.Write(buffer, 0, count);
            _doneBytes += count;
        }
    }

    // The library deletes the target of a link instead of the link, so it could delete files outside of the schematic.
    private void ThrowIfHasLinks(string directory, string name)
    {
        ISftpFile file = _client.ListDirectory(directory).FirstOrDefault(x => x.Name == name);
        if (file == null)
            return;

        if (file.IsSymbolicLink)
            throw new IOException($"\"{file.FullName}\" on the server is a link. Delete it there and try again.");

        if (!file.IsDirectory)
            return;

        foreach (ISftpFile child in GetFiles(file.FullName))
            ThrowIfHasLinks(file.FullName, child.Name);
    }

    private void DeleteDirectory(string path)
    {
        if (!_client.Exists(path))
            return;

        foreach (ISftpFile file in GetFiles(path))
        {
            if (file.IsDirectory)
                DeleteDirectory(file.FullName);
            else
                _client.DeleteFile(file.FullName);
        }

        _client.DeleteDirectory(path);
    }

    private IEnumerable<ISftpFile> GetFiles(string path) => _client.ListDirectory(path).Where(x => x.Name is not ("." or ".."));
}
