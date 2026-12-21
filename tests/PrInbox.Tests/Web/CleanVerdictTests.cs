using PrInbox.Core.Findings;
using PrInbox.Web.Services;

namespace PrInbox.Tests.Web;

/// <summary>
/// Tests for <see cref="CleanVerdict"/>. The verdict drives the inbox-row
/// tooltip and the Review-page green callout, so it has to handle the full
/// matrix: single reviewer, multi-reviewer-with-asymmetry, multi-reviewer-
/// without-asymmetry, and the no-models edge case.
/// </summary>
public class CleanVerdictTests
{
    private static readonly DateTimeOffset _now =
        new(2026, 5, 18, 4, 0, 0, TimeSpan.Zero);

    private static FindingsDocument MakeDoc(
        IReadOnlyList<string>? models = null,
        AsymmetryStats? asymmetry = null,
        TimeSpan? age = null)
    {
        return new FindingsDocument
        {
            Models = models ?? Array.Empty<string>(),
            Asymmetry = asymmetry,
            GeneratedAtUtc = _now - (age ?? TimeSpan.FromHours(2)),
            Findings = Array.Empty<Finding>(),
        };
    }

    [Fact]
    public void IsConverged_TwoModels_AllAsymmetryZero_True()
    {
        var doc = MakeDoc(
            models: new[] { "claude-opus-4.8", "gpt-5.6-terra" },
            asymmetry: new AsymmetryStats { BothFound = 0, OpusOnly = 0, GptOnly = 0 });

        Assert.True(CleanVerdict.IsConverged(doc));
    }

    [Fact]
    public void IsConverged_TwoModels_NullAsymmetry_False()
    {
        // Older findings.yaml might not emit the asymmetry block. Without
        // it we can't assert agreement — the tooltip should still mention
        // "2 reviewers" but NOT "agree".
        var doc = MakeDoc(
            models: new[] { "claude-opus-4.8", "gpt-5.6-terra" },
            asymmetry: null);

        Assert.False(CleanVerdict.IsConverged(doc));
    }

    [Fact]
    public void IsConverged_SingleModel_False()
    {
        var doc = MakeDoc(
            models: new[] { "claude-opus-4.8" },
            asymmetry: new AsymmetryStats { BothFound = 0, OpusOnly = 0, GptOnly = 0 });

        Assert.False(CleanVerdict.IsConverged(doc));
    }

    [Fact]
    public void IsConverged_BothFoundNonZero_False()
    {
        // Defensive: if a future schema lets both_found > 0 sit on a
        // zero-findings doc (e.g. agent records dropped findings), don't
        // claim convergence.
        var doc = MakeDoc(
            models: new[] { "claude-opus-4.8", "gpt-5.6-terra" },
            asymmetry: new AsymmetryStats { BothFound = 1, OpusOnly = 0, GptOnly = 0 });

        Assert.False(CleanVerdict.IsConverged(doc));
    }

    [Fact]
    public void IsConverged_UsesGenericCounts_WhenAvailable_ForTwoModels()
    {
        var doc = MakeDoc(
            models: new[] { "gpt-6.1-sol", "claude-opus-5.5" },
            asymmetry: new AsymmetryStats
            {
                BothFound = 0,
                OpusOnly = 0,
                GptOnly = 0,
                AllFound = 1,
                ModelOnly = new Dictionary<string, int>
                {
                    ["gpt-6.1-sol"] = 0,
                    ["claude-opus-5.5"] = 0,
                },
            });

        Assert.False(CleanVerdict.IsConverged(doc));
    }

    [Fact]
    public void IsConverged_DuplicateModelIdentifiers_False()
    {
        var doc = MakeDoc(
            models: new[] { "gpt-6.1-sol", "GPT-6.1-SOL" },
            asymmetry: new AsymmetryStats { BothFound = 0, OpusOnly = 0, GptOnly = 0 });

        Assert.False(CleanVerdict.IsConverged(doc));
    }

    [Fact]
    public void BuildTooltip_Converged_TwoReviewers_FullVerdict()
    {
        var doc = MakeDoc(
            models: new[] { "claude-opus-4.8", "gpt-5.6-terra" },
            asymmetry: new AsymmetryStats { BothFound = 0, OpusOnly = 0, GptOnly = 0 },
            age: TimeSpan.FromHours(2));

        var s = CleanVerdict.BuildTooltip(doc, _now);

        Assert.Equal(
            "Reviewed clean 2h ago · 2 reviewers agree · claude-opus-4.8 + gpt-5.6-terra",
            s);
    }

    [Fact]
    public void BuildTooltip_TwoReviewers_NoAsymmetry_NoAgreeWord()
    {
        // No asymmetry block → mention "2 reviewers" but NOT "agree".
        var doc = MakeDoc(
            models: new[] { "claude-opus-4.8", "gpt-5.6-terra" },
            asymmetry: null,
            age: TimeSpan.FromMinutes(45));

        var s = CleanVerdict.BuildTooltip(doc, _now);

        Assert.Equal(
            "Reviewed clean 45m ago · 2 reviewers · claude-opus-4.8 + gpt-5.6-terra",
            s);
    }

    [Fact]
    public void BuildTooltip_SingleReviewer_NoAgreeWord()
    {
        var doc = MakeDoc(
            models: new[] { "claude-opus-4.8" },
            asymmetry: null,
            age: TimeSpan.FromMinutes(30));

        var s = CleanVerdict.BuildTooltip(doc, _now);

        Assert.Equal("Reviewed clean 30m ago · claude-opus-4.8", s);
    }

    [Fact]
    public void BuildTooltip_NoModelsDeclared_TimeOnly()
    {
        var doc = MakeDoc(
            models: Array.Empty<string>(),
            asymmetry: null,
            age: TimeSpan.FromSeconds(15));

        var s = CleanVerdict.BuildTooltip(doc, _now);

        Assert.Equal("Reviewed clean just now", s);
    }

    [Fact]
    public void BuildTooltip_DaysAgo_RendersDayUnit()
    {
        var doc = MakeDoc(
            models: new[] { "claude-opus-4.8" },
            age: TimeSpan.FromDays(3));

        var s = CleanVerdict.BuildTooltip(doc, _now);

        Assert.Equal("Reviewed clean 3d ago · claude-opus-4.8", s);
    }

    [Fact]
    public void BuildTooltip_ThreeOrMoreModels_CountReflectsModelsCount()
    {
        // The optional third reviewer is counted by the declared model list.
        var doc = MakeDoc(
            models: new[] { "claude-opus-4.8", "gpt-5.6-terra", "gemini-3.0" },
            asymmetry: new AsymmetryStats
            {
                AllFound = 0,
                ModelOnly = new Dictionary<string, int>
                {
                    ["claude-opus-4.8"] = 0,
                    ["gpt-5.6-terra"] = 0,
                    ["gemini-3.0"] = 0,
                },
            },
            age: TimeSpan.FromHours(1));

        var s = CleanVerdict.BuildTooltip(doc, _now);

        Assert.Equal(
            "Reviewed clean 1h ago · 3 reviewers agree · claude-opus-4.8 + gpt-5.6-terra + gemini-3.0",
            s);
    }

    [Fact]
    public void IsConverged_ThreeModels_CounterShowsUniqueFinding_False()
    {
        var doc = MakeDoc(
            models: new[] { "gpt-6.1-sol", "claude-opus-5.5", "mai-code-2" },
            asymmetry: new AsymmetryStats
            {
                AllFound = 0,
                ModelOnly = new Dictionary<string, int>
                {
                    ["gpt-6.1-sol"] = 0,
                    ["claude-opus-5.5"] = 0,
                    ["mai-code-2"] = 1,
                },
            });

        Assert.False(CleanVerdict.IsConverged(doc));
    }
}
