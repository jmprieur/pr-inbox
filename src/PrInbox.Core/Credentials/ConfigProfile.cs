using System.Text.Json;

namespace PrInbox.Core.Credentials;

/// <summary>
/// A lean, importable subset of <see cref="PrInboxConfig"/> that a profile file
/// (e.g. <c>profiles/microsoft.json</c>) can set — currently the identity
/// taxonomy and review-launcher settings. Keeping it lean means a profile can
/// never override sources or ADO references. Applied via
/// <c>pr-inbox config import &lt;file&gt;</c>.
/// <para>
/// SECURITY: <see cref="ReviewLauncherProfile.LaunchCommand"/> is the literal
/// executable + flags that runs on the user's desktop the next time they click
/// Review. Importing a profile from an untrusted source is therefore equivalent
/// to running an untrusted script. <c>ConfigImportCommand</c> echoes the new
/// value and requires interactive confirmation before persisting it.
/// </para>
/// </summary>
public sealed class ConfigProfile
{
    /// <summary>Replaces <see cref="PrInboxConfig.IdentityClasses"/> when set.</summary>
    public List<IdentityClass>? IdentityClasses { get; init; }

    /// <summary>Review-launcher overrides.</summary>
    public ReviewLauncherProfile? ReviewLauncher { get; init; }

    /// <summary>Web (camelCase) JSON options for reading profile files; comments allowed.</summary>
    public static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web) { ReadCommentHandling = JsonCommentHandling.Skip };

    /// <summary>
    /// Overlays the profile's set fields onto <paramref name="config"/> in place.
    /// Returns a human-readable list of what changed (empty when nothing was set).
    /// </summary>
    public IReadOnlyList<string> ApplyTo(PrInboxConfig config)
    {
        var reviewerBModel = config.ReviewLauncher.ReviewerBModel;
        var reviewerCModel = config.ReviewLauncher.ReviewerCModel;
        var reviewerModelsChanged = false;
        if (!string.IsNullOrWhiteSpace(ReviewLauncher?.ReviewerBModel))
        {
            reviewerBModel =
                ReviewLauncherSettings.NormalizeReviewerBModel(ReviewLauncher!.ReviewerBModel);
            reviewerModelsChanged = true;
        }
        if (ReviewLauncher?.ReviewerCModel is not null)
        {
            reviewerCModel =
                ReviewLauncherSettings.NormalizeOptionalReviewerModel(ReviewLauncher.ReviewerCModel);
            reviewerModelsChanged = true;
        }
        if (reviewerModelsChanged)
        {
            ReviewLauncherSettings.ValidateDistinctReviewerModels(reviewerBModel, reviewerCModel);
        }

        var changes = new List<string>();
        if (IdentityClasses is { Count: > 0 })
        {
            config.IdentityClasses.Clear();
            config.IdentityClasses.AddRange(IdentityClasses);
            changes.Add($"{IdentityClasses.Count} identity class(es)");
        }
        if (!string.IsNullOrWhiteSpace(ReviewLauncher?.LaunchCommand))
        {
            config.ReviewLauncher.LaunchCommand = ReviewLauncher!.LaunchCommand!.Trim();
            changes.Add("review launch command");
        }
        if (!string.IsNullOrWhiteSpace(ReviewLauncher?.Model))
        {
            config.ReviewLauncher.Model = ReviewLauncher!.Model!.Trim();
            changes.Add("review model");
        }
        if (!string.IsNullOrWhiteSpace(ReviewLauncher?.ReviewerBModel))
        {
            config.ReviewLauncher.ReviewerBModel = reviewerBModel;
            changes.Add("reviewer B model");
        }
        if (ReviewLauncher?.ReviewerCModel is not null)
        {
            config.ReviewLauncher.ReviewerCModel = reviewerCModel;
            changes.Add("reviewer C model");
        }
        return changes;
    }
}

/// <summary>Review-launcher fields a <see cref="ConfigProfile"/> may set.</summary>
public sealed class ReviewLauncherProfile
{
    /// <summary>Overrides <see cref="ReviewLauncherSettings.LaunchCommand"/> when set.</summary>
    public string? LaunchCommand { get; init; }

    /// <summary>Overrides <see cref="ReviewLauncherSettings.Model"/> when set.</summary>
    public string? Model { get; init; }

    /// <summary>Overrides <see cref="ReviewLauncherSettings.ReviewerBModel"/> when set.</summary>
    public string? ReviewerBModel { get; init; }

    /// <summary>Overrides or disables <see cref="ReviewLauncherSettings.ReviewerCModel"/> when set.</summary>
    public string? ReviewerCModel { get; init; }
}
