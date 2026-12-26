using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>
/// Reads the raw content of an AssetBundle with the tools that come with the Unity editor.
/// It gives access to data that Unity's API doesn't expose, like keyframes of a built animation.
/// </summary>
public class AssetBundleDump
{
    public const int AnimationClipId = 74;
    public const int AnimatorControllerId = 91;

    /// <summary>
    /// A single field. Vectors and structures have children, lists of numbers have <see cref="Numbers"/>.
    /// </summary>
    public class Node
    {
        public string Name { get; set; }

        public string Value { get; set; }

        public List<Node> Children { get; } = new List<Node>();

        public List<string> Numbers { get; } = new List<string>();

        // Elements of a vector. The actual content of an "OffsetPtr" element is one level deeper.
        public IEnumerable<Node> Items => Children.Where(x => x.Name == "data").Select(x => x.Content);

        public float Float => float.Parse(Value, NumberStyles.Float, CultureInfo.InvariantCulture);

        public int Int => int.Parse(Value, CultureInfo.InvariantCulture);

        public uint UInt => uint.Parse(Value, CultureInfo.InvariantCulture);

        public bool Bool => Value != "0";

        public Node this[string name] => Find(name) ?? throw new InvalidDataException($"Field \"{name}\" not found in \"{Name}\".");

        public Node Find(string name) => Content.Children.FirstOrDefault(x => x.Name == name);

        // A "data" with a size is a vector, which has to stay where it is.
        private Node Content => Children.Count == 1 && Children[0].Name == "data" && Children[0].Children.All(x => x.Name != "size") ? Children[0] : this;
    }

    private static readonly Regex ObjectRegex = new Regex(@"^ID: (-?\d+) \(ClassID: (\d+)\)");
    private static readonly Regex NumbersRegex = new Regex(@"^(\t*)data \([^()]+\) #\d+: (.*)$");
    private static readonly Regex FieldRegex = new Regex(@"^(\t+)(\S+) (.*?) ?\([^()]*\)$");

    private readonly List<(long Id, int ClassId, Node Node)> _objects = new List<(long, int, Node)>();

    private AssetBundleDump(IEnumerable<string> lines)
    {
        List<Node> parents = new List<Node>();

        foreach (string line in lines)
        {
            Match match = ObjectRegex.Match(line);
            if (match.Success)
            {
                parents = new List<Node> { new Node { Name = line } };
                _objects.Add((long.Parse(match.Groups[1].Value), int.Parse(match.Groups[2].Value), parents[0]));
                continue;
            }

            bool isNumbers = (match = NumbersRegex.Match(line)).Success;
            if (!isNumbers && !(match = FieldRegex.Match(line)).Success)
                continue;

            int depth = match.Groups[1].Length;
            if (depth == 0 || depth > parents.Count)
                continue;

            Node parent = parents[depth - 1];
            if (isNumbers)
            {
                parent.Numbers.AddRange(match.Groups[2].Value.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
                continue;
            }

            string value = match.Groups[3].Value;
            if (value.Length >= 2 && value[0] == '"' && value[value.Length - 1] == '"')
                value = value.Substring(1, value.Length - 2);

            Node node = new Node { Name = match.Groups[2].Value, Value = value };
            parent.Children.Add(node);

            parents.RemoveRange(depth, parents.Count - depth);
            parents.Add(node);
        }
    }

    public Node Get(int classId) => _objects.FirstOrDefault(x => x.ClassId == classId).Node;

    public Node Get(int classId, string id) => _objects.FirstOrDefault(x => x.ClassId == classId && x.Id.ToString() == id).Node;

    public static AssetBundleDump FromText(string path) => new AssetBundleDump(File.ReadLines(path));

    /// <param name="bundlePath">The bundle to read. It isn't changed.</param>
    /// <param name="toolsPath">The folder with WebExtract and binary2text.</param>
    /// <param name="workingDirectory">A folder for temporary files. It must not exist, and the caller deletes it.</param>
    public static AssetBundleDump FromBundle(string bundlePath, string toolsPath, string workingDirectory)
    {
        Directory.CreateDirectory(workingDirectory);

        string bundle = Path.GetFullPath(Path.Combine(workingDirectory, "bundle"));
        File.Copy(bundlePath, bundle);
        Run(toolsPath, "WebExtract", $"\"{bundle}\"");

        // The other files (.resS, .resource) have only textures and sounds.
        string file = Directory.GetFiles($"{bundle}_data").First(x => !Path.HasExtension(x));
        string output = $"{bundle}.txt";
        Run(toolsPath, "binary2text", $"\"{file}\" \"{output}\"");

        return FromText(output);
    }

    private static void Run(string toolsPath, string name, string arguments)
    {
        string path = Path.Combine(toolsPath, name);
        if (File.Exists($"{path}.exe"))
            path += ".exe";

        using (Process process = Process.Start(new ProcessStartInfo(path, arguments) { UseShellExecute = false, CreateNoWindow = true }))
        {
            if (!process.WaitForExit(30000))
            {
                process.Kill();
                throw new TimeoutException($"{name} didn't finish in time.");
            }

            if (process.ExitCode != 0)
                throw new InvalidOperationException($"{name} failed with code {process.ExitCode}.");
        }
    }

    /// <summary>
    /// Gets the keyframes of all curves of a clip, in the order of its bindings.
    /// </summary>
    public static List<Keyframe>[] ReadCurves(Node clip)
    {
        Node muscleClip = clip["m_MuscleClip"];
        Node data = muscleClip["m_Clip"];

        List<Keyframe>[] streamed = ReadStreamedCurves(data["m_StreamedClip"]);
        List<Keyframe>[] dense = ReadDenseCurves(data["m_DenseClip"], muscleClip["m_StopTime"].Float);

        float start = muscleClip["m_StartTime"].Float;
        float stop = muscleClip["m_StopTime"].Float;
        IEnumerable<List<Keyframe>> constant = data["m_ConstantClip"]["data"].Numbers
            .Select(ParseFloat)
            .Select(x => new List<Keyframe> { new Keyframe(start, x, 0f, 0f), new Keyframe(stop, x, 0f, 0f) });

        return streamed.Concat(dense).Concat(constant).ToArray();
    }

    // Every frame has a time, a number of keys, and for each key the index of its curve and the polynomial used until the next key.
    private static List<Keyframe>[] ReadStreamedCurves(Node clip)
    {
        uint[] data = clip["data"].Numbers.Select(x => uint.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        List<Keyframe>[] curves = CreateCurves(clip["curveCount"].Int);
        float[][] polynomials = new float[curves.Length][];
        float[] startValues = new float[curves.Length];

        for (int i = 0; i < data.Length;)
        {
            float time = ToFloat(data[i++]);
            uint count = data[i++];

            for (; count > 0; count--, i += 5)
            {
                // The first frame only has the values used before the first key.
                if (time == float.MinValue)
                {
                    startValues[data[i]] = ToFloat(data[i + 4]);
                    continue;
                }

                List<Keyframe> curve = curves[data[i]];
                float[] polynomial = { ToFloat(data[i + 1]), ToFloat(data[i + 2]), ToFloat(data[i + 3]), ToFloat(data[i + 4]) };

                float inSlope = polynomial[2];
                if (curve.Count > 0)
                {
                    float[] previous = polynomials[data[i]];
                    Keyframe previousKey = curve[curve.Count - 1];
                    float length = time - previousKey.time;
                    bool isFlat = previous[0] == 0f && previous[1] == 0f && previous[2] == 0f;

                    // A flat line that doesn't reach the next key is a "constant" tangent.
                    if (isFlat && previous[3] != polynomial[3])
                    {
                        inSlope = float.PositiveInfinity;
                        previousKey.outTangent = float.PositiveInfinity;
                        curve[curve.Count - 1] = previousKey;
                    }
                    else
                    {
                        inSlope = (3f * previous[0] * length + 2f * previous[1]) * length + previous[2];

                        // Remove the rounding error, so that both sides of a smooth key are equal.
                        if (Mathf.Abs(inSlope - polynomial[2]) < 0.001f * (1f + Mathf.Abs(polynomial[2])))
                            inSlope = polynomial[2];
                    }
                }

                curve.Add(new Keyframe(time, polynomial[3], inSlope, polynomial[2]));
                polynomials[data[i]] = polynomial;
            }
        }

        // Nothing is stored about what happens after the last key.
        for (int i = 0; i < curves.Length; i++)
        {
            List<Keyframe> curve = curves[i];
            if (curve.Count == 0)
            {
                curve.Add(new Keyframe(0f, startValues[i], 0f, 0f));
                continue;
            }

            Keyframe key = curve[curve.Count - 1];
            key.outTangent = key.inTangent;
            curve[curve.Count - 1] = key;
        }

        return curves;
    }

    // Has a value for every frame, connected with straight lines.
    private static List<Keyframe>[] ReadDenseCurves(Node clip, float stopTime)
    {
        List<Keyframe>[] curves = CreateCurves(clip["m_CurveCount"].Int);
        if (curves.Length == 0)
            return curves;

        float[] samples = clip["m_SampleArray"].Numbers.Select(ParseFloat).ToArray();
        float sampleRate = clip["m_SampleRate"].Float;
        float beginTime = clip["m_BeginTime"].Float;
        int frameCount = samples.Length / curves.Length;

        for (int i = 0; i < curves.Length; i++)
        {
            for (int frame = 0; frame < frameCount; frame++)
            {
                float time = beginTime + frame / sampleRate;
                if (time > stopTime + 0.5f / sampleRate)
                    break;

                float GetValue(int x) => samples[x * curves.Length + i];
                float inSlope = frame > 0 ? (GetValue(frame) - GetValue(frame - 1)) * sampleRate : 0f;
                float outSlope = frame < frameCount - 1 ? (GetValue(frame + 1) - GetValue(frame)) * sampleRate : inSlope;
                curves[i].Add(new Keyframe(time, GetValue(frame), inSlope, outSlope));
            }
        }

        return curves;
    }

    private static List<Keyframe>[] CreateCurves(int count) => Enumerable.Range(0, count).Select(_ => new List<Keyframe>()).ToArray();

    private static float ParseFloat(string value) => float.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);

    private static float ToFloat(uint value) => BitConverter.ToSingle(BitConverter.GetBytes(value), 0);
}
