using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Something in a schematic that stops it from being exported or may not work as expected.
/// </summary>
public class SchematicProblem
{
    private const long BigAnimationSize = 100 * 1024 * 1024;

    private SchematicProblem(Schematic schematic, Object source, bool isError, string text)
    {
        Schematic = schematic;
        Source = source;
        IsError = isError;
        Text = text;
    }

    public Schematic Schematic { get; }

    /// <summary>
    /// The object that has to be fixed.
    /// </summary>
    public Object Source { get; }

    /// <summary>
    /// If the schematic can't be exported because of it.
    /// </summary>
    public bool IsError { get; }

    public string Text { get; }

    /// <summary>
    /// Checks schematics that are going to be exported together.
    /// </summary>
    public static List<SchematicProblem> Find(IReadOnlyCollection<Schematic> schematics)
    {
        List<SchematicProblem> problems = new();

        // Some systems don't distinguish between lower and upper case in names of files.
        foreach (IGrouping<string, Schematic> group in schematics.GroupBy(x => x.name, StringComparer.OrdinalIgnoreCase))
        {
            if (group.Count() > 1)
                problems.AddRange(group.Select(x => new SchematicProblem(x, x, true, "Another schematic has the same name and one would replace the other. Rename or uncheck one of them.")));
        }

        foreach (Schematic schematic in schematics)
        {
            SchematicBlock[] blocks = schematic.GetComponentsInChildren<SchematicBlock>()
                .Where(x => x != schematic && !x.CompareTag("EditorOnly"))
                .ToArray();

            FindInTeleports(schematic, blocks.OfType<TeleportComponent>(), problems);
            FindInAnimators(schematic, blocks, problems);
            FindInSpeakers(schematic, blocks.OfType<SpeakerComponent>(), problems);
        }

        return problems;
    }

    private static void FindInTeleports(Schematic schematic, IEnumerable<TeleportComponent> teleports, List<SchematicProblem> problems)
    {
        foreach (IGrouping<string, TeleportComponent> group in teleports.GroupBy(x => x.Id))
        {
            TeleportComponent[] sameId = group.ToArray();

            // New teleports don't have an Id for a moment.
            if (sameId.Length > 1 && !string.IsNullOrEmpty(group.Key))
            {
                problems.Add(new SchematicProblem(schematic, sameId[1], true, $"{sameId.Length} teleports have the same Id ({group.Key}). " +
                                                                              "Right-click the Teleport Component of one of them in the Inspector and choose Regenerate Id."));

                // Their targets may look wrong only because of the Id.
                continue;
            }

            foreach (TeleportComponent teleport in sameId)
            {
                if (!teleport.ValidateTargets(out string error))
                    problems.Add(new SchematicProblem(schematic, teleport, true, $"The targets of the teleport \"{teleport.name}\" are invalid: {error}"));
            }
        }
    }

    private static void FindInAnimators(Schematic schematic, IEnumerable<SchematicBlock> blocks, List<SchematicProblem> problems)
    {
        Dictionary<string, RuntimeAnimatorController> controllerFromName = new(StringComparer.OrdinalIgnoreCase);

        foreach (SchematicBlock block in blocks)
        {
            if (!block.TryGetComponent(out Animator animator) || animator.runtimeAnimatorController == null)
                continue;

            RuntimeAnimatorController controller = animator.runtimeAnimatorController;

            // Unity would build an empty bundle from it.
            if (!AssetDatabase.Contains(controller))
            {
                problems.Add(new SchematicProblem(schematic, block, true, $"The controller \"{controller.name}\" on \"{block.name}\" is not saved in the project, " +
                                                                          "because it was imported from a schematic without editable animations. Assign a controller from the project or remove the Animator."));
                continue;
            }

            // Exported animations are named after their controllers.
            if (!controllerFromName.TryAdd(controller.name, controller) && controllerFromName[controller.name] != controller)
                problems.Add(new SchematicProblem(schematic, block, false, $"There are two different controllers with the name \"{controller.name}\", and only one of them will be exported. Rename one of them."));
        }

        long size = controllerFromName.Values
            .SelectMany(x => x.animationClips)
            .Where(x => x != null)
            .Select(AssetDatabase.GetAssetPath)
            .Distinct()
            .Where(File.Exists)
            .Sum(x => new FileInfo(x).Length);

        if (size > BigAnimationSize)
            problems.Add(new SchematicProblem(schematic, schematic, false, $"The animations are very big ({size / 1024 / 1024} MB). Unity may stop responding for a long time when you export or import them."));
    }

    private static void FindInSpeakers(Schematic schematic, IEnumerable<SpeakerComponent> speakers, List<SchematicProblem> problems)
    {
        Dictionary<string, AudioClip> clipFromFileName = new(StringComparer.OrdinalIgnoreCase);

        foreach (SpeakerComponent speaker in speakers)
        {
            AudioClip clip = speaker.Clip;
            if (clip == null)
            {
                problems.Add(new SchematicProblem(schematic, speaker, false, $"The speaker \"{speaker.name}\" has no sound. Set the AudioClip of its Audio Source."));
                continue;
            }

            string fileName = AudioFiles.GetName(clip);
            if (!AudioFiles.IsSupported(fileName))
            {
                problems.Add(new SchematicProblem(schematic, speaker, true, $"MER can't play the sound \"{clip.name}\" of the speaker \"{speaker.name}\". Use a .wav, .ogg or .mp3 file from the project."));
                continue;
            }

            if (!clipFromFileName.TryAdd(fileName, clip) && clipFromFileName[fileName] != clip)
                problems.Add(new SchematicProblem(schematic, speaker, true, $"There are two different sounds with the file name \"{fileName}\", and one would replace the other. Rename one of them."));
        }
    }
}
