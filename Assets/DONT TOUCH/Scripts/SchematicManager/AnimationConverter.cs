using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AdminToys;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// The game doesn't have <see cref="PrimitiveComponent"/>, so it would skip its animated properties.
/// This class makes a copy of the animations, which changes components of the game instead.
/// </summary>
public static class AnimationConverter
{
    private const string FolderName = "AnimationExport";
    private const string FolderPath = "Assets/" + FolderName;

    /// <summary>
    /// Properties of <see cref="PrimitiveComponent"/> and what is animated in the game instead of them.
    /// </summary>
    public static readonly Dictionary<string, (Type Type, string Name)[]> Properties = new()
    {
        { "Color.r", new[] { (typeof(PrimitiveObjectToy), "MaterialColor.r") } },
        { "Color.g", new[] { (typeof(PrimitiveObjectToy), "MaterialColor.g") } },
        { "Color.b", new[] { (typeof(PrimitiveObjectToy), "MaterialColor.b") } },
        { "Color.a", new[] { (typeof(PrimitiveObjectToy), "MaterialColor.a") } },
        { "Visible", new[] { (typeof(MeshRenderer), "m_Enabled") } },

        // A cube has a different collider than other primitives. The game skips the one that the object doesn't have.
        { "Collidable", new[] { (typeof(BoxCollider), "m_Enabled"), (typeof(MeshCollider), "m_Enabled") } },
    };

    /// <summary>
    /// Gets all primitives of the schematic whose color, visibility or collider is animated.
    /// </summary>
    public static HashSet<PrimitiveComponent> GetAnimatedPrimitives(Schematic schematic)
    {
        HashSet<PrimitiveComponent> primitives = new();

        foreach (Animator animator in schematic.GetComponentsInChildren<Animator>())
        {
            if (animator.runtimeAnimatorController == null)
                continue;

            foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips.Distinct())
            {
                foreach (EditorCurveBinding binding in GetPrimitiveBindings(clip))
                {
                    if (AnimationUtility.GetAnimatedObject(animator.gameObject, binding) is PrimitiveComponent primitive)
                        primitives.Add(primitive);
                }
            }
        }

        return primitives;
    }

    /// <summary>
    /// Creates a temporary copy of the controller and its clips. Call <see cref="Delete"/> after building the bundle.
    /// </summary>
    /// <returns>The same controller if it doesn't animate any properties of primitives.</returns>
    public static RuntimeAnimatorController Create(RuntimeAnimatorController controller)
    {
        if (!controller.animationClips.Any(IsConvertible))
            return controller;

        Delete();
        AssetDatabase.CreateFolder("Assets", FolderName);

        // The name has to stay the same, because the schematic uses it to find the controller.
        string controllerPath = AssetDatabase.GetAssetPath(controller);
        string copyPath = $"{FolderPath}/{Path.GetFileName(controllerPath)}";
        if (!AssetDatabase.CopyAsset(controllerPath, copyPath))
            throw new IOException($"Couldn't copy the controller \"{controllerPath}\".");

        RuntimeAnimatorController copy = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(copyPath);
        Dictionary<AnimationClip, AnimationClip> clips = copy.animationClips.Distinct().Where(IsConvertible).ToDictionary(x => x, Convert);

        foreach (AnimationClip clip in clips.Values)
            AssetDatabase.AddObjectToAsset(clip, copy);

        if (copy is AnimatorOverrideController overrideController)
            ReplaceOverrides(overrideController, clips);
        else
            ReplaceClips(copyPath, clips);

        EditorUtility.SetDirty(copy);
        AssetDatabase.SaveAssetIfDirty(copy);
        return copy;
    }

    public static void Delete()
    {
        if (AssetDatabase.IsValidFolder(FolderPath))
            AssetDatabase.DeleteAsset(FolderPath);
    }

    private static bool IsConvertible(AnimationClip clip) => GetPrimitiveBindings(clip).Any();

    private static IEnumerable<EditorCurveBinding> GetPrimitiveBindings(AnimationClip clip) =>
        AnimationUtility.GetCurveBindings(clip).Where(x => x.type == typeof(PrimitiveComponent) && Properties.ContainsKey(x.propertyName));

    private static AnimationClip Convert(AnimationClip clip)
    {
        AnimationClip copy = Object.Instantiate(clip);
        copy.name = clip.name;

        Dictionary<EditorCurveBinding, AnimationCurve> newCurves = new();
        foreach (EditorCurveBinding binding in GetPrimitiveBindings(clip))
        {
            AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, binding);
            newCurves[binding] = null;

            foreach ((Type type, string propertyName) in Properties[binding.propertyName])
                newCurves[EditorCurveBinding.FloatCurve(binding.path, type, propertyName)] = curve;
        }

        // Setting curves one by one is very slow in big animations.
        AnimationUtility.SetEditorCurves(copy, newCurves.Keys.ToArray(), newCurves.Values.ToArray());
        return copy;
    }

    // An override controller keeps the original clips, which it needs to know what to replace.
    private static void ReplaceOverrides(AnimatorOverrideController controller, Dictionary<AnimationClip, AnimationClip> clips)
    {
        List<KeyValuePair<AnimationClip, AnimationClip>> overrides = new();
        controller.GetOverrides(overrides);

        for (int i = 0; i < overrides.Count; i++)
        {
            AnimationClip original = overrides[i].Key;
            AnimationClip used = overrides[i].Value != null ? overrides[i].Value : original;

            if (original != null && clips.TryGetValue(used, out AnimationClip converted))
                overrides[i] = new KeyValuePair<AnimationClip, AnimationClip>(original, converted);
        }

        controller.ApplyOverrides(overrides);
    }

    // Clips can be used in states, blend trees and synced layers, so look through everything in the file.
    private static void ReplaceClips(string controllerPath, Dictionary<AnimationClip, AnimationClip> clips)
    {
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(controllerPath))
        {
            if (asset == null || asset is AnimationClip)
                continue;

            SerializedObject serializedObject = new(asset);
            SerializedProperty property = serializedObject.GetIterator();

            while (property.Next(true))
            {
                if (property.propertyType == SerializedPropertyType.ObjectReference &&
                    property.objectReferenceValue is AnimationClip clip &&
                    clips.TryGetValue(clip, out AnimationClip converted))
                {
                    property.objectReferenceValue = converted;
                }
            }

            serializedObject.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
