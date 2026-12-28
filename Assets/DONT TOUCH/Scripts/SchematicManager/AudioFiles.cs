using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Copies sounds of speakers from the project to an exported schematic, and back when the schematic is imported.
/// </summary>
public static class AudioFiles
{
    private const string ImportFolder = "Assets/ImportedSounds";

    // Unity can import more formats, but MER can't play them.
    private static readonly string[] Extensions = { ".wav", ".ogg", ".mp3" };

    public static string GetName(AudioClip clip) => Path.GetFileName(AssetDatabase.GetAssetPath(clip));

    public static bool IsSupported(string fileName) => Extensions.Contains(Path.GetExtension(fileName), StringComparer.OrdinalIgnoreCase);

    public static void Export(AudioClip clip, string schematicDirectoryPath)
    {
        string path = Path.Combine(schematicDirectoryPath, GetName(clip));

        // Several speakers can have the same sound.
        if (!File.Exists(path))
            File.Copy(AssetDatabase.GetAssetPath(clip), path);
    }

    /// <summary>
    /// Brings a sound back to the project. If the same file is already there, it's used instead.
    /// </summary>
    /// <returns>Null if the sound can't be imported. The reason is in the console.</returns>
    public static AudioClip Import(string schematicDirectoryPath, string schematicName, string fileName)
    {
        // Schematics are often downloaded, so don't let them copy any other files.
        if (!IsSupported(fileName) || fileName.IndexOfAny(new[] { '/', '\\', ':' }) != -1)
        {
            Debug.LogWarning($"\"{fileName}\" is not a correct name of a sound, so it won't be imported.");
            return null;
        }

        string sourcePath = Path.Combine(schematicDirectoryPath, fileName);
        if (!File.Exists(sourcePath))
        {
            Debug.LogWarning($"The sound \"{fileName}\" is missing in the folder of the schematic \"{schematicName}\".");
            return null;
        }

        string path = AssetDatabase.FindAssets("t:AudioClip")
            .Select(AssetDatabase.GUIDToAssetPath)
            .FirstOrDefault(x => string.Equals(Path.GetFileName(x), fileName, StringComparison.OrdinalIgnoreCase) && IsSameFile(x, sourcePath));

        if (path == null)
        {
            string folder = $"{ImportFolder}/{schematicName}";
            Directory.CreateDirectory(folder);

            path = AnimationSource.GetFreePath($"{folder}/{Path.GetFileNameWithoutExtension(fileName)}", Path.GetExtension(fileName));
            File.Copy(sourcePath, path);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log($"Sound restored in {path}");
        }

        return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    }

    private static bool IsSameFile(string first, string second)
    {
        return new FileInfo(first).Length == new FileInfo(second).Length &&
               File.ReadAllBytes(first).SequenceEqual(File.ReadAllBytes(second));
    }
}
