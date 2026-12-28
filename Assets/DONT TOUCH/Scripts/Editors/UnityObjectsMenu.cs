using System;
using System.Linq;
using System.Reflection;
using UnityEditor;

/// <summary>
/// Hides Unity's own objects in the GameObject menu and in the right-click menu of the Hierarchy, because only MER Blocks are exported.
/// </summary>
[InitializeOnLoad]
public static class UnityObjectsMenu
{
    private static readonly string[] HiddenMenus =
    {
        "GameObject/Create Empty",
        "GameObject/Create Empty Child",
        "GameObject/Create Empty Parent",
        "GameObject/2D Object",
        "GameObject/3D Object",
        "GameObject/Effects",
        "GameObject/Light",
        "GameObject/Audio",
        "GameObject/Video",
        "GameObject/UI",
        "GameObject/UI Toolkit",
        "GameObject/XR",
        "GameObject/Camera",
        "GameObject/Visual Scripting Scene Variables",
    };

    // Unity builds its menus again after every compilation, and they aren't ready yet at this point.
    static UnityObjectsMenu() => EditorApplication.delayCall += HideIfEnabled;

    /// <summary>
    /// Applies a changed setting without waiting for the next compilation.
    /// </summary>
    public static void Refresh() => EditorApplication.delayCall += RebuildMenus;

    private static void RebuildMenus()
    {
        CallUnity(typeof(EditorUtility), "RebuildAllMenus");
        HideIfEnabled();
    }

    private static void HideIfEnabled()
    {
        if (!SchematicManager.Config.HideUnityObjects)
            return;

        foreach (string path in Unsupported.GetSubmenus("GameObject").Where(IsHidden))
            CallUnity(typeof(Menu), "RemoveMenuItem", path);

        CallUnity(typeof(EditorUtility), "Internal_UpdateAllMenus");
    }

    private static bool IsHidden(string path) => HiddenMenus.Any(menu => path == menu || path.StartsWith(menu + "/"));

    // Unity has no public methods for this. In a version without them the menu just stays full.
    private static void CallUnity(Type type, string method, params object[] arguments) =>
        type.GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static)?.Invoke(null, arguments);
}
