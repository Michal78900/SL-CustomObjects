using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class SpeakerComponent : SchematicBlock
{
    public override BlockType BlockType => BlockType.Speaker;

    public AudioClip Clip => GetComponent<AudioSource>().clip;

    /// <summary>
    /// Creates a speaker with the same default settings as speakers on maps.
    /// </summary>
    public static SpeakerComponent Create()
    {
        SpeakerComponent speaker = new GameObject("Speaker").AddComponent<SpeakerComponent>();

        AudioSource source = speaker.GetComponent<AudioSource>();
        source.loop = true;
        source.spatialBlend = 1f;
        source.minDistance = 1f;
        source.maxDistance = 15f;

        return speaker;
    }

    public override void Compile(SchematicBlockData block)
    {
        AudioSource source = GetComponent<AudioSource>();

        block.Properties = new Dictionary<string, object>
        {
            { "Volume", source.volume },
            { "Loop", source.loop },
            { "IsSpatial", source.spatialBlend >= 0.5f },
            { "MinDistance", source.minDistance },
            { "MaxDistance", source.maxDistance },
        };

        if (source.clip != null)
            block.Properties.Add("AudioFile", AudioFiles.GetName(source.clip));

        base.Compile(block);
    }

    // The sound is added by the Decompiler, because it's in a separate file.
    public override void Decompile(ref GameObject gameObject, SchematicBlockData block, Transform parent)
    {
        SpeakerComponent speaker = Create();
        gameObject = speaker.gameObject;

        AudioSource source = speaker.GetComponent<AudioSource>();
        source.volume = Convert.ToSingle(block.Properties["Volume"]);
        source.loop = Convert.ToBoolean(block.Properties["Loop"]);
        source.spatialBlend = Convert.ToBoolean(block.Properties["IsSpatial"]) ? 1f : 0f;
        source.maxDistance = Convert.ToSingle(block.Properties["MaxDistance"]);
        source.minDistance = Convert.ToSingle(block.Properties["MinDistance"]);

        base.Decompile(ref gameObject, block, parent);
    }
}
