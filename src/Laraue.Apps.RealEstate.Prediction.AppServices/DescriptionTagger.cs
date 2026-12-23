using System.Globalization;
using System.Text;
using System.Text.Json;
using Laraue.Apps.RealEstate.Contracts;
using Microsoft.Extensions.Options;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace Laraue.Apps.RealEstate.Prediction.AppServices;

public interface IDescriptionTagger
{
    /// <summary>
    /// The version of the model file, as it is set in the options.
    /// </summary>
    int Version { get; }

    /// <summary>
    /// The facts a description states. An empty description says nothing about the flat, so it gets
    /// <see cref="DescriptionTags.NoFlatInfo"/> alone.
    /// </summary>
    /// <param name="description">The text of the advertisement.</param>
    /// <param name="square">The listed area in square meters, which the sizes in the text are compared with.</param>
    DescriptionTags Tag(string? description, decimal square);
}

/// <summary>
/// Runs description-tags.onnx on CPU. Register as a singleton.
/// </summary>
public sealed class DescriptionTagger : IDescriptionTagger, IDisposable
{
    private const int MaxCharacters = 2000;
    private const string TextInput = "text";
    private const string HintsInput = "hints";

    private readonly InferenceSession _session;
    private readonly DescriptionTags[] _tags;
    private readonly float[] _thresholds;

    public DescriptionTagger(IOptions<TextRecognitionOptions> options)
    {
        var path = options.Value.ModelPath;
        Version = options.Value.Version;

        var names = ReadJson<string[]>(Path.ChangeExtension(path, ".tags.json"));
        var thresholds = ReadJson<Dictionary<string, float>>(Path.ChangeExtension(path, ".thresholds.json"));
        _tags = names.Select(ParseTag).ToArray();
        _thresholds = names.Select(name => thresholds.TryGetValue(name, out var value)
            ? value
            : throw new InvalidOperationException($"The threshold of the tag {name} is not set")).ToArray();

        using var sessionOptions = new SessionOptions
        {
            IntraOpNumThreads = options.Value.Threads,
            InterOpNumThreads = 1,
            // the arena keeps the peak memory reserved, the server has little of it
            EnableCpuMemArena = false,
        };

        _session = new InferenceSession(path, sessionOptions);
    }

    public int Version { get; }

    public DescriptionTags Tag(string? description, decimal square)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return DescriptionTags.NoFlatInfo;
        }

        var result = DescriptionTags.None;
        foreach (var (tag, probability) in Predict(description, square))
        {
            if (probability >= _thresholds[Array.IndexOf(_tags, tag)])
            {
                result |= tag;
            }
        }

        return result;
    }

    /// <summary>
    /// The probability of each tag the model knows. An empty description gets none.
    /// </summary>
    public IReadOnlyDictionary<DescriptionTags, float> Predict(string? description, decimal square)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return new Dictionary<DescriptionTags, float>();
        }

        var text = Normalize(description);
        var inputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor(TextInput, new DenseTensor<string>(new[] { text }, [1, 1])),
        };

        // the first model file reads the text only
        if (_session.InputMetadata.ContainsKey(HintsInput))
        {
            inputs.Add(NamedOnnxValue.CreateFromTensor(
                HintsInput, new DenseTensor<float>(SizeHints.Calculate(text, square), [1, SizeHints.Count])));
        }

        using var outputs = _session.Run(inputs, ["probabilities"]);

        // one tensor [1, 2] for each tag: the probability of no and of yes
        var tensors = outputs.Single().AsEnumerable<NamedOnnxValue>().ToArray();

        return _tags
            .Select((tag, i) => (tag, probability: tensors[i].AsTensor<float>()[0, 1]))
            .ToDictionary(x => x.tag, x => x.probability);
    }

    /// <summary>
    /// The text as the model was trained on it: any run of whitespace is one space, then the first 2000 characters.
    /// The model file does not do this itself. A different rule changes the probabilities.
    /// </summary>
    public static string Normalize(string text)
    {
        var builder = new StringBuilder(Math.Min(text.Length, MaxCharacters));
        var count = 0;
        var wasSpace = false;
        foreach (var rune in text.EnumerateRunes())
        {
            if (count == MaxCharacters)
            {
                break;
            }

            var isSpace = Rune.IsWhiteSpace(rune);
            if (isSpace && wasSpace)
            {
                continue;
            }

            builder.Append(isSpace ? " " : rune.ToString());
            wasSpace = isSpace;
            count++;
        }

        return builder.ToString();
    }

    public void Dispose() => _session.Dispose();

    private static DescriptionTags ParseTag(string name)
    {
        var pascal = string.Concat(name.Split('_').Select(x => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(x)));

        return Enum.TryParse<DescriptionTags>(pascal, out var tag) && tag != DescriptionTags.None
            ? tag
            : throw new InvalidOperationException($"The tag {name} of the model is not a DescriptionTags value");
    }

    private static T ReadJson<T>(string path)
    {
        return JsonSerializer.Deserialize<T>(File.ReadAllText(path))
            ?? throw new InvalidOperationException($"{path} is empty");
    }
}
