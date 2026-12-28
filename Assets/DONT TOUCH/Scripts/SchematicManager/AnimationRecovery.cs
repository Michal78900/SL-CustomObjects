using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Node = AssetBundleDump.Node;

/// <summary>
/// Rebuilds editable animations from schematics that don't have their <see cref="AnimationSource"/>.
/// </summary>
public class AnimationRecovery
{
    // Unity saves the target of a transition as one number: a state, or a state machine if it's 30000 or more.
    private const uint StateMachineIndex = 30000;

    private static readonly Dictionary<uint, string[]> TransformProperties = new()
    {
        { 1, new[] { "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z" } },
        { 2, new[] { "m_LocalRotation.x", "m_LocalRotation.y", "m_LocalRotation.z", "m_LocalRotation.w" } },
        { 3, new[] { "m_LocalScale.x", "m_LocalScale.y", "m_LocalScale.z" } },
        { 4, new[] { "localEulerAnglesRaw.x", "localEulerAnglesRaw.y", "localEulerAnglesRaw.z" } },
    };

    private readonly AssetBundleDump _dump;
    private readonly GameObject[] _targets;

    // The bundle stores hashes instead of names.
    private readonly Dictionary<uint, string> _names = new();
    private readonly Dictionary<uint, string> _paths = new();
    private readonly HashSet<string> _problems = new();

    private AnimationRecovery(AssetBundleDump dump, GameObject[] targets)
    {
        _dump = dump;
        _targets = targets;

        foreach (GameObject target in targets)
        {
            foreach (Transform child in target.GetComponentsInChildren<Transform>(true))
            {
                string path = AnimationUtility.CalculateTransformPath(child, target.transform);
                _paths[GetHash(path)] = path;
            }
        }
    }

    /// <summary>
    /// Saves the controller and its clips in a new folder of the project.
    /// </summary>
    /// <param name="bundlePath">The file with the animations.</param>
    /// <param name="folder">Where to save the animations.</param>
    /// <param name="targets">Imported objects that use the controller, with all of their children.</param>
    /// <param name="controller">The new controller.</param>
    /// <returns>False if the animations couldn't be read.</returns>
    public static bool TryRecover(string bundlePath, string folder, GameObject[] targets, out RuntimeAnimatorController controller)
    {
        string name = Path.GetFileName(bundlePath);
        string workingDirectory = FileUtil.GetUniqueTempPathInProject();
        controller = null;

        try
        {
            string toolsPath = Path.Combine(EditorApplication.applicationContentsPath, "Tools");
            AssetBundleDump dump = AssetBundleDump.FromBundle(bundlePath, toolsPath, workingDirectory);
            AnimationRecovery recovery = new(dump, targets);
            controller = recovery.Recover(folder, name);

            Debug.Log($"Animations recovered in {AssetDatabase.GetAssetPath(controller)}");
            if (recovery._problems.Count > 0)
                Debug.LogWarning($"Some parts of the animations in \"{name}\" couldn't be recovered:\n- {string.Join("\n- ", recovery._problems)}");

            return true;
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Animations in \"{name}\" couldn't be recovered. They will play, but they won't be editable.\n{exception}");
            return false;
        }
        finally
        {
            if (Directory.Exists(workingDirectory))
                Directory.Delete(workingDirectory, true);
        }
    }

    private AnimatorController Recover(string folder, string name)
    {
        Node source = _dump.Get(AssetBundleDump.AnimatorControllerId) ?? throw new InvalidDataException("The file has no animator controller.");
        foreach (Node pair in source["m_TOS"].Children.Where(x => x.Name == "data"))
            _names[pair["first"].UInt] = pair["second"].Value;

        // Read all clips before saving anything.
        List<string> clipIds = source["m_AnimationClips"].Children.Where(x => x.Name == "data").Select(x => x["m_PathID"].Value).ToList();

        // A clip used in more than one place is also on the list more than once.
        Dictionary<string, AnimationClip> clipFromId = clipIds.Distinct().ToDictionary(x => x, x =>
        {
            Node clip = _dump.Get(AssetBundleDump.AnimationClipId, x);
            return clip == null ? null : CreateClip(clip);
        });
        List<AnimationClip> clips = clipIds.Select(x => clipFromId[x]).ToList();

        Directory.CreateDirectory(folder);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        foreach (AnimationClip clip in clips.Where(x => x != null).Distinct())
        {
            string fileName = string.Concat(clip.name.Split("\\/:*?\"<>|".ToCharArray()));
            AssetDatabase.CreateAsset(clip, AssetDatabase.GenerateUniqueAssetPath($"{folder}/{fileName}.anim"));
        }

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath($"{folder}/{name}.controller");
        AddParameters(controller, source["m_Controller"]);
        AddLayers(controller, source["m_Controller"], clips);

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssetIfDirty(controller);
        return controller;
    }

    private AnimationClip CreateClip(Node source)
    {
        AnimationClip clip = new()
        {
            name = source["m_Name"].Value,
            frameRate = source["m_SampleRate"].Float,
            wrapMode = (WrapMode)source["m_WrapMode"].Int,
        };

        List<Keyframe>[] curves = AssetBundleDump.ReadCurves(source);
        Dictionary<EditorCurveBinding, AnimationCurve> newCurves = new();
        int index = 0;

        foreach (Node binding in source["m_ClipBindingConstant"]["genericBindings"].Children.Where(x => x.Name == "data"))
        {
            if (binding["isPPtrCurve"].Bool)
            {
                _problems.Add($"{clip.name}: a changed reference to an asset");
                continue;
            }

            bool isTransform = binding["typeID"].Int == 4;
            string[] properties = isTransform ? TransformProperties[binding["attribute"].UInt] : null;
            int curveCount = isTransform ? properties.Length : 1;

            if (!_paths.TryGetValue(binding["path"].UInt, out string path))
            {
                _problems.Add($"{clip.name}: movement of an object that isn't in the schematic");
            }
            else if (isTransform)
            {
                for (int i = 0; i < curveCount; i++)
                    newCurves[EditorCurveBinding.FloatCurve(path, typeof(Transform), properties[i])] = CreateCurve(curves[index + i]);
            }
            else if (TryGetProperty(path, binding, out EditorCurveBinding property))
            {
                newCurves[property] = CreateCurve(curves[index]);
            }
            else
            {
                _problems.Add($"{clip.name}: a property of \"{path}\" other than its transform");
            }

            index += curveCount;
        }

        // Adding curves one by one is slow in big animations.
        AnimationUtility.SetEditorCurves(clip, newCurves.Keys.ToArray(), newCurves.Values.ToArray());

        Node muscleClip = source["m_MuscleClip"];
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.startTime = muscleClip["m_StartTime"].Float;
        settings.stopTime = muscleClip["m_StopTime"].Float;
        settings.cycleOffset = muscleClip["m_CycleOffset"].Float;
        settings.loopTime = muscleClip["m_LoopTime"].Bool;
        settings.loopBlend = muscleClip["m_LoopBlend"].Bool;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        if (source["m_Events"].Children.Any(x => x.Name == "data"))
            _problems.Add($"{clip.name}: animation events");

        return clip;
    }

    private static AnimationCurve CreateCurve(List<Keyframe> keys)
    {
        AnimationCurve curve = new(keys.ToArray());
        for (int i = 0; i < keys.Count; i++)
        {
            // Otherwise the editor would smooth the key after changing it.
            if (keys[i].inTangent != keys[i].outTangent)
                AnimationUtility.SetKeyBroken(curve, i, true);

            if (float.IsInfinity(keys[i].inTangent))
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Constant);

            if (float.IsInfinity(keys[i].outTangent))
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Constant);
        }

        return curve;
    }

    // Finds a property with the same hash among everything that can be animated on the object.
    private bool TryGetProperty(string path, Node binding, out EditorCurveBinding property)
    {
        int typeId = binding["typeID"].Int;
        uint attribute = binding["attribute"].UInt;

        foreach (GameObject target in _targets)
        {
            Transform child = target.transform.Find(path);
            if (path.Length == 0)
                child = target.transform;

            if (child == null)
                continue;

            string primitiveProperty = child.TryGetComponent(out PrimitiveComponent _) ? GetPrimitiveProperty(typeId, attribute) : null;

            foreach (EditorCurveBinding candidate in AnimationUtility.GetAnimatableBindings(child.gameObject, target))
            {
                bool isSame = primitiveProperty != null
                    ? candidate.type == typeof(PrimitiveComponent) && candidate.propertyName == primitiveProperty
                    : GetTypeId(candidate.type) == typeId && GetHash(candidate.propertyName) == attribute;

                if (!isSame)
                    continue;

                property = candidate;
                return true;
            }
        }

        property = default;
        return false;
    }

    // The exported animation changes components of the game, so find out which property of PrimitiveComponent it was.
    private static string GetPrimitiveProperty(int typeId, uint attribute) =>
        AnimationConverter.Properties.FirstOrDefault(x => x.Value.Any(y => GetTypeId(y.Type) == typeId && GetHash(y.Name) == attribute)).Key;

    private static int GetTypeId(Type type)
    {
        if (type == typeof(GameObject))
            return 1;

        if (type == typeof(MeshRenderer))
            return 23;

        if (type == typeof(MeshCollider))
            return 64;

        if (type == typeof(BoxCollider))
            return 65;

        if (type == typeof(Light))
            return 108;

        return typeof(MonoBehaviour).IsAssignableFrom(type) ? 114 : -1;
    }

    private void AddParameters(AnimatorController controller, Node source)
    {
        Node defaults = source["m_DefaultValues"];

        foreach (Node value in source["m_Values"]["m_ValueArray"].Children.Where(x => x.Name == "data"))
        {
            int index = value["m_Index"].Int;
            AnimatorControllerParameter parameter = new()
            {
                name = GetName(value["m_ID"].UInt),
                type = (AnimatorControllerParameterType)value["m_Type"].Int,
            };

            switch (parameter.type)
            {
                case AnimatorControllerParameterType.Float:
                    parameter.defaultFloat = float.Parse(defaults["m_FloatValues"].Numbers[index], CultureInfo.InvariantCulture);
                    break;

                case AnimatorControllerParameterType.Int:
                    parameter.defaultInt = int.Parse(defaults["m_IntValues"].Numbers[index]);
                    break;

                default:
                    parameter.defaultBool = defaults["m_BoolValues"].Numbers[index] != "0";
                    break;
            }

            controller.AddParameter(parameter);
        }
    }

    private void AddLayers(AnimatorController controller, Node source, List<AnimationClip> clips)
    {
        List<Node> layers = source["m_LayerArray"].Items.ToList();
        List<Node> stateMachines = source["m_StateMachineArray"].Items.ToList();

        // The new controller already has one layer.
        foreach (Node layer in layers.Skip(1))
            controller.AddLayer(GetName(layer["m_Binding"].UInt));

        AnimatorControllerLayer[] newLayers = controller.layers;
        for (int i = 0; i < layers.Count; i++)
        {
            string name = GetName(layers[i]["m_Binding"].UInt);
            newLayers[i].name = name;
            newLayers[i].stateMachine.name = name;
            newLayers[i].defaultWeight = layers[i]["m_DefaultWeight"].Float;
            newLayers[i].blendingMode = (AnimatorLayerBlendingMode)(layers[i].Find("(int&)m_LayerBlendingMode") ?? layers[i]["m_LayerBlendingMode"]).Int;

            if (layers[i]["m_StateMachineSynchronizedLayerIndex"].Int != 0)
                _problems.Add($"the synced layer \"{name}\"");
            else
                AddStates(newLayers[i].stateMachine, name, stateMachines[layers[i]["m_StateMachineIndex"].Int], clips);
        }

        controller.layers = newLayers;
    }

    private void AddStates(AnimatorStateMachine root, string rootPath, Node source, List<AnimationClip> clips)
    {
        Dictionary<string, AnimatorStateMachine> stateMachines = new() { { rootPath, root } };
        List<Node> stateNodes = source["m_StateConstantArray"].Items.ToList();
        List<Node> selectors = source["m_SelectorStateConstantArray"].Items.ToList();
        List<(AnimatorState State, AnimatorStateMachine Parent)> states = new();

        AnimatorStateMachine GetStateMachine(string path)
        {
            if (stateMachines.TryGetValue(path, out AnimatorStateMachine stateMachine))
                return stateMachine;

            int dot = path.LastIndexOf('.');
            if (dot == -1)
                return root;

            return stateMachines[path] = GetStateMachine(path.Substring(0, dot)).AddStateMachine(path.Substring(dot + 1));
        }

        foreach (Node node in stateNodes)
        {
            string name = GetName(node["m_NameID"].UInt);
            string path = GetName(node["m_FullPathID"].UInt);
            AnimatorStateMachine parent = path.EndsWith($".{name}") ? GetStateMachine(path.Substring(0, path.Length - name.Length - 1)) : root;

            AnimatorState state = parent.AddState(name);
            state.motion = GetMotion(node, name, clips);
            state.speed = node["m_Speed"].Float;
            state.cycleOffset = node["m_CycleOffset"].Float;
            state.mirror = node["m_Mirror"].Bool;
            state.iKOnFeet = node["m_IKOnFeet"].Bool;
            state.writeDefaultValues = node["m_WriteDefaultValues"].Bool;
            state.tag = node["m_TagID"].UInt == 0 ? string.Empty : GetName(node["m_TagID"].UInt);

            if (node["m_SpeedParamID"].UInt != 0)
            {
                state.speedParameterActive = true;
                state.speedParameter = GetName(node["m_SpeedParamID"].UInt);
            }

            if (node["m_TimeParamID"].UInt != 0)
            {
                state.timeParameterActive = true;
                state.timeParameter = GetName(node["m_TimeParamID"].UInt);
            }

            states.Add((state, parent));
        }

        for (int i = 0; i < stateNodes.Count; i++)
        {
            (AnimatorState state, AnimatorStateMachine parent) = states[i];

            foreach (Node node in stateNodes[i]["m_TransitionConstantArray"].Items)
            {
                uint destination = node["m_DestinationState"].UInt;
                AnimatorStateTransition transition;

                if (destination < StateMachineIndex)
                {
                    transition = state.AddTransition(states[(int)destination].State);
                }
                else
                {
                    Node selector = selectors[(int)(destination - StateMachineIndex)];
                    AnimatorStateMachine stateMachine = GetStateMachine(GetName(selector["m_FullPathID"].UInt));

                    if (selector["m_IsEntry"].Bool)
                    {
                        transition = state.AddTransition(stateMachine);
                    }
                    else if (stateMachine == parent)
                    {
                        transition = state.AddExitTransition();
                    }
                    else
                    {
                        _problems.Add($"a transition from \"{state.name}\"");
                        continue;
                    }
                }

                SetTransition(transition, node);
            }
        }

        foreach (Node node in source["m_AnyStateTransitionConstantArray"].Items)
        {
            uint destination = node["m_DestinationState"].UInt;
            if (destination < StateMachineIndex)
                SetTransition(root.AddAnyStateTransition(states[(int)destination].State), node);
            else
                SetTransition(root.AddAnyStateTransition(GetStateMachine(GetName(selectors[(int)(destination - StateMachineIndex)]["m_FullPathID"].UInt))), node);
        }

        foreach (Node selector in selectors)
        {
            AnimatorStateMachine stateMachine = GetStateMachine(GetName(selector["m_FullPathID"].UInt));

            foreach (Node node in selector["m_TransitionConstantArray"].Items)
            {
                uint destination = node["m_Destination"].UInt;
                bool hasConditions = node["m_ConditionConstantArray"].Items.Any();

                // Without conditions it's not a real transition, but the default state or going back to the start.
                if (destination < StateMachineIndex && selector["m_IsEntry"].Bool)
                {
                    if (hasConditions)
                        AddConditions(stateMachine.AddEntryTransition(states[(int)destination].State), node);
                    else
                        stateMachine.defaultState = states[(int)destination].State;
                }
                else if (hasConditions || destination < StateMachineIndex)
                {
                    _problems.Add($"a transition of the state machine \"{stateMachine.name}\"");
                }
            }
        }
    }

    private AnimationClip GetMotion(Node state, string stateName, List<AnimationClip> clips)
    {
        List<Node> blendTrees = state["m_BlendTreeConstantArray"].Items.ToList();
        if (blendTrees.Count == 0)
            return null;

        List<Node> nodes = blendTrees[0]["m_NodeArray"].Items.ToList();
        if (nodes.Count > 1)
            _problems.Add($"the blend tree of \"{stateName}\"");

        if (nodes.Count != 1)
            return null;

        uint clip = nodes[0]["m_ClipID"].UInt;
        return clip < clips.Count ? clips[(int)clip] : null;
    }

    private void SetTransition(AnimatorStateTransition transition, Node source)
    {
        transition.duration = source["m_TransitionDuration"].Float;
        transition.offset = source["m_TransitionOffset"].Float;
        transition.exitTime = source["m_ExitTime"].Float;
        transition.hasExitTime = source["m_HasExitTime"].Bool;
        transition.hasFixedDuration = source["m_HasFixedDuration"].Bool;
        transition.interruptionSource = (TransitionInterruptionSource)source["m_InterruptionSource"].Int;
        transition.orderedInterruption = source["m_OrderedInterruption"].Bool;
        transition.canTransitionToSelf = source["m_CanTransitionToSelf"].Bool;
        AddConditions(transition, source);
    }

    private void AddConditions(AnimatorTransitionBase transition, Node source)
    {
        foreach (Node condition in source["m_ConditionConstantArray"].Items)
            transition.AddCondition((AnimatorConditionMode)condition["m_ConditionMode"].Int, condition["m_EventThreshold"].Float, GetName(condition["m_EventID"].UInt));
    }

    private string GetName(uint hash) => _names.TryGetValue(hash, out string name) ? name : hash.ToString();

    // CRC32, the hash that Unity uses for names in animations.
    private static uint GetHash(string text)
    {
        uint hash = uint.MaxValue;
        foreach (byte value in Encoding.UTF8.GetBytes(text))
        {
            hash ^= value;
            for (int i = 0; i < 8; i++)
                hash = (hash & 1) == 1 ? (hash >> 1) ^ 0xEDB88320 : hash >> 1;
        }

        return ~hash;
    }
}
