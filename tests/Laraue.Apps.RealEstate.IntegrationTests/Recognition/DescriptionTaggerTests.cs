using System.Text.Json;
using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.Prediction.AppServices;
using Microsoft.Extensions.Options;
using Xunit;
using Xunit.Categories;

namespace Laraue.Apps.RealEstate.IntegrationTests.Recognition;

/// <summary>
/// Needs description-tags-v3.onnx with its two json files: set TEXT_MODEL_PATH to the onnx file.
/// The fixture holds the probabilities that Python gives for made-up texts.
/// </summary>
[IntegrationTest]
public class DescriptionTaggerTests : IDisposable
{
    private sealed record Case(string Text, decimal Square, Dictionary<string, float> Probabilities);

    private readonly string _path = Environment.GetEnvironmentVariable("TEXT_MODEL_PATH")
        ?? throw new InvalidOperationException("Set TEXT_MODEL_PATH to description-tags-v3.onnx");

    private readonly DescriptionTagger _tagger;

    public DescriptionTaggerTests()
    {
        _tagger = new DescriptionTagger(Options.Create(new TextRecognitionOptions
        {
            ModelPath = _path,
            Version = 1,
            Threads = 1,
        }));
    }

    [Fact]
    public void Predict_MadeUpTexts_MatchesPython()
    {
        foreach (var testCase in ReadCases())
        {
            var actual = _tagger.Predict(testCase.Text, testCase.Square);

            if (string.IsNullOrWhiteSpace(testCase.Text))
            {
                Assert.Empty(actual);
                continue;
            }

            Assert.Equal(testCase.Probabilities.Count, actual.Count);
            foreach (var (name, expected) in testCase.Probabilities)
            {
                var tag = Enum.Parse<DescriptionTags>(name.Replace("_", ""), ignoreCase: true);
                Assert.True(
                    Math.Abs(expected - actual[tag]) < 1e-4,
                    $"{name} of \"{testCase.Text[..Math.Min(30, testCase.Text.Length)]}\": {expected} in Python, {actual[tag]} here");
            }
        }
    }

    [Fact]
    public void Tag_RussianDescriptionOfFurnishedFlat_SetsTheTagsAboveTheirThresholds()
    {
        var tags = _tagger.Tag(ReadCases()[1].Text, ReadCases()[1].Square);

        Assert.True(tags.HasFlag(DescriptionTags.UrgentSale | DescriptionTags.FurnitureIncluded));
        Assert.False(tags.HasFlag(DescriptionTags.NotBuiltYet));
    }

    [Fact]
    public void Tag_EmptyDescription_HasNoFlatInfoOnly()
    {
        Assert.Equal(DescriptionTags.NoFlatInfo, _tagger.Tag(null, 50));
        Assert.Equal(DescriptionTags.NoFlatInfo, _tagger.Tag("  ", 50));
    }

    [Fact]
    public void Predict_SameTextWithAnotherListedArea_ChangesOnlyTheTagsThatReadIt()
    {
        const string text = "Flat 61 m2 and a yard of 61 m2";

        var whole = _tagger.Predict(text, 61);
        var half = _tagger.Predict(text, 122);

        Assert.True(half[DescriptionTags.AreaNotAllLiving] > whole[DescriptionTags.AreaNotAllLiving]);
        Assert.Equal(whole[DescriptionTags.FurnitureIncluded], half[DescriptionTags.FurnitureIncluded]);
    }

    private static Case[] ReadCases()
    {
        var file = Path.Combine(AppContext.BaseDirectory, "Recognition", "description-tags-parity.json");

        return JsonSerializer.Deserialize<Case[]>(
            File.ReadAllText(file),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    }

    public void Dispose() => _tagger.Dispose();
}
