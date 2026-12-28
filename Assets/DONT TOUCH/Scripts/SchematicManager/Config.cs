using System;
using System.IO;

public class Config
{
    public static string DefaultExportPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "MapEditorReborn_CompiledSchematics");

    public Config()
    {
    }

    public Config(Config other) =>
        CopyProperties(other);
    
    public Config CopyProperties(Config source)
    {
        OpenDirectoryAfterCompiling = source.OpenDirectoryAfterCompiling;
        ExportPath = source.ExportPath;
        ZipCompiledSchematics = source.ZipCompiledSchematics;
        HideUnityObjects = source.HideUnityObjects;

        return this;
    }

    public bool OpenDirectoryAfterCompiling { get; set; } = false;

    public string ExportPath { get; set; } = DefaultExportPath;

    public bool ZipCompiledSchematics { get; set; } = false;

    public bool HideUnityObjects { get; set; } = true;

    /// <summary>
    /// Gets the directory where schematics are really saved, because the chosen one may not exist anymore.
    /// </summary>
    public string GetOutputPath() => Directory.Exists(ExportPath) ? ExportPath : DefaultExportPath;

    public bool HasSameSettings(Config other) =>
        OpenDirectoryAfterCompiling == other.OpenDirectoryAfterCompiling &&
        ExportPath == other.ExportPath &&
        ZipCompiledSchematics == other.ZipCompiledSchematics &&
        HideUnityObjects == other.HideUnityObjects;
}
