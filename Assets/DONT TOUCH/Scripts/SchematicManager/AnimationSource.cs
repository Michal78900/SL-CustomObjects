using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Unity removes the editable curves and states from animations put in an AssetBundle.
/// This class adds the original files to the bundle as text, so that an imported schematic has animations that can be edited.
/// </summary>
public static class AnimationSource
{
    private const string AssetName = "AnimationSource";
    private const string AssetPath = "Assets/" + AssetName + ".txt";
    private const string ImportFolder = "Assets/ImportedAnimations";

    private static readonly string[] Extensions = { ".controller", ".overrideController", ".anim", ".mask" };

    private class SourceData
    {
        public string ControllerGuid { get; set; }

        public List<SourceFile> Files { get; set; }
    }

    private class SourceFile
    {
        public string Name { get; set; }

        public string Guid { get; set; }

        public string Text { get; set; }
    }

    /// <summary>
    /// Creates a temporary asset with the files of the controller. Call <see cref="Delete"/> after building the bundle.
    /// </summary>
    /// <returns>Null if the files can't be saved as text.</returns>
    public static TextAsset Create(RuntimeAnimatorController controller)
    {
        string controllerPath = AssetDatabase.GetAssetPath(controller);
        List<SourceFile> files = new();

        // Clips can also come from models (e.g. .fbx), which have no text form.
        bool canSave = HasSource(controllerPath) && controller.animationClips.All(x => HasSource(AssetDatabase.GetAssetPath(x)));
        if (canSave)
        {
            foreach (string path in AssetDatabase.GetDependencies(controllerPath).Where(HasSource))
            {
                string guid = AssetDatabase.AssetPathToGUID(path);
                AssetDatabase.SaveAssetIfDirty(new GUID(guid));
                files.Add(new SourceFile { Name = Path.GetFileName(path), Guid = guid, Text = File.ReadAllText(path) });
            }

            canSave = files.All(x => x.Text.StartsWith("%YAML"));
        }

        if (!canSave)
        {
            Debug.LogWarning($"Original files of \"{controller.name}\" can't be added to the schematic, because not all of its clips are .anim files. It will work in game, but importing the schematic may not bring back everything.");
            return null;
        }

        SourceData data = new() { ControllerGuid = AssetDatabase.AssetPathToGUID(controllerPath), Files = files };
        File.WriteAllText(AssetPath, JsonConvert.SerializeObject(data));
        AssetDatabase.ImportAsset(AssetPath, ImportAssetOptions.ForceSynchronousImport);

        return AssetDatabase.LoadAssetAtPath<TextAsset>(AssetPath);
    }

    public static void Delete()
    {
        if (File.Exists(AssetPath))
            AssetDatabase.DeleteAsset(AssetPath);
    }

    /// <summary>
    /// Brings the original controller and clips back to the project.
    /// Files that are already there are used if they didn't change, and never overwritten.
    /// </summary>
    /// <returns>False if the bundle has no original files, e.g. because it was made by an older version.</returns>
    public static bool TryRestore(AssetBundle bundle, string schematicName, out RuntimeAnimatorController controller)
    {
        controller = null;

        TextAsset asset = bundle.LoadAllAssets<TextAsset>().FirstOrDefault(x => x.name == AssetName);
        if (asset == null)
            return false;

        SourceData data = JsonConvert.DeserializeObject<SourceData>(asset.text);
        SourceFile controllerFile = data.Files.FirstOrDefault(x => x.Guid == data.ControllerGuid);
        if (controllerFile == null || !data.Files.All(IsValid))
        {
            Debug.LogWarning($"Animations in the schematic \"{schematicName}\" have invalid source files. They will be recovered from the built animation.");
            return false;
        }

        List<SourceFile> filesToWrite = data.Files.Where(x => !IsInProject(x)).ToList();

        // The project has a different version of some file, so import everything as a separate copy.
        if (data.Files.Except(filesToWrite).Any(IsChanged))
        {
            ChangeGuids(data.Files);
            filesToWrite = data.Files;
        }

        if (filesToWrite.Count > 0)
            WriteFiles(filesToWrite, GetImportFolder(schematicName, Path.GetFileNameWithoutExtension(controllerFile.Name)));

        controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AssetDatabase.GUIDToAssetPath(controllerFile.Guid));
        return controller != null;
    }

    /// <summary>
    /// Gets a folder that doesn't exist yet, where animations of an imported schematic can be saved.
    /// </summary>
    public static string GetImportFolder(string schematicName, string controllerName) => GetFreePath($"{ImportFolder}/{schematicName}/{controllerName}", string.Empty);

    private static bool HasSource(string path) => Extensions.Contains(Path.GetExtension(path));

    // Schematics are often downloaded, so don't let them write any other files or outside of the folder.
    private static bool IsValid(SourceFile file)
    {
        return HasSource(file.Name) &&
               file.Name.IndexOfAny(new[] { '/', '\\', ':' }) == -1 &&
               GUID.TryParse(file.Guid, out _) &&
               file.Text.StartsWith("%YAML");
    }

    // Unity remembers paths of deleted assets, so check the file too.
    private static bool IsInProject(SourceFile file) => File.Exists(AssetDatabase.GUIDToAssetPath(file.Guid));

    private static bool IsChanged(SourceFile file)
    {
        string path = AssetDatabase.GUIDToAssetPath(file.Guid);

        return AssetDatabase.LoadAllAssetsAtPath(path).Any(x => x != null && EditorUtility.IsDirty(x)) ||
               File.ReadAllText(path).Replace("\r\n", "\n") != file.Text.Replace("\r\n", "\n");
    }

    private static void ChangeGuids(List<SourceFile> files)
    {
        foreach (string oldGuid in files.Select(x => x.Guid).ToArray())
        {
            string newGuid = GUID.Generate().ToString();

            foreach (SourceFile file in files)
            {
                file.Text = file.Text.Replace(oldGuid, newGuid);
                if (file.Guid == oldGuid)
                    file.Guid = newGuid;
            }
        }
    }

    private static void WriteFiles(List<SourceFile> files, string folder)
    {
        Directory.CreateDirectory(folder);

        foreach (SourceFile file in files)
        {
            string extension = Path.GetExtension(file.Name);
            string path = GetFreePath($"{folder}/{Path.GetFileNameWithoutExtension(file.Name)}", extension);

            // The files refer to each other by GUIDs, so they have to stay the same.
            File.WriteAllText($"{path}.meta", $"fileFormatVersion: 2\nguid: {file.Guid}\n");
            File.WriteAllText(path, file.Text);
        }

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Debug.Log($"Animations restored in {folder}");
    }

    /// <summary>
    /// Adds a number to the name if a file or folder with this name already exists.
    /// </summary>
    public static string GetFreePath(string path, string extension)
    {
        string result = path + extension;
        for (int i = 1; File.Exists(result) || Directory.Exists(result); i++)
            result = $"{path} {i}{extension}";

        return result;
    }
}
