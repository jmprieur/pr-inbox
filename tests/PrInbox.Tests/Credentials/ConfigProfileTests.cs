using PrInbox.Core.Credentials;

namespace PrInbox.Tests.Credentials;

public class ConfigProfileTests
{
    [Fact]
    public void ApplyTo_OverlaysClassesAndLaunchCommand()
    {
        var config = new PrInboxConfig();
        config.IdentityClasses.Should().ContainSingle(c => c.Name == "Public"); // shipped default

        var profile = new ConfigProfile
        {
            IdentityClasses = new()
            {
                new IdentityClass { Name = "EMU", Host = "github.com", AliasSuffix = "_microsoft" },
                new IdentityClass { Name = "Public", Host = "github.com", AliasSuffix = "" },
            },
            ReviewLauncher = new ReviewLauncherProfile
            {
                LaunchCommand = "agency copilot --plugin {plugin} --model {model} --agent {agent}",
                Model = "gpt-5.6-sol",
                ReviewerBModel = "claude-opus-5.5",
                ReviewerCModel = "mai-code-2",
            },
        };

        var changes = profile.ApplyTo(config);

        changes.Should().HaveCount(5);
        config.IdentityClasses.Should().HaveCount(2);
        config.IdentityClasses[0].Name.Should().Be("EMU");
        config.ReviewLauncher.LaunchCommand
            .Should().Be("agency copilot --plugin {plugin} --model {model} --agent {agent}");
        config.ReviewLauncher.Model.Should().Be("gpt-5.6-sol");
        config.ReviewLauncher.ReviewerBModel.Should().Be("claude-opus-5.5");
        config.ReviewLauncher.ReviewerCModel.Should().Be("mai-code-2");
    }

    [Fact]
    public void ApplyTo_EmptyProfile_MakesNoChanges()
    {
        var config = new PrInboxConfig();
        new ConfigProfile().ApplyTo(config).Should().BeEmpty();
        config.IdentityClasses.Should().ContainSingle(c => c.Name == "Public");
    }

    [Fact]
    public void ApplyTo_Rejects_Duplicate_Reviewer_Models()
    {
        var config = new PrInboxConfig();
        var profile = new ConfigProfile
        {
            ReviewLauncher = new ReviewLauncherProfile
            {
                ReviewerBModel = "gpt-6.1-sol",
            },
        };

        var act = () => profile.ApplyTo(config);

        act.Should().Throw<ArgumentException>();
        config.ReviewLauncher.ReviewerBModel.Should().Be(ReviewLauncherSettings.DefaultReviewerBModel);
    }

    [Fact]
    public void Deserialize_MicrosoftProfileShape()
    {
        const string json = """
        {
          "identityClasses": [
            { "name": "EMU", "host": "github.com", "aliasSuffix": "_microsoft" }
          ],
          "reviewLauncher": { "launchCommand": "agency copilot", "reviewerCModel": "mai-code-2" }
        }
        """;

        var profile = System.Text.Json.JsonSerializer.Deserialize<ConfigProfile>(json, ConfigProfile.JsonOptions);

        profile.Should().NotBeNull();
        profile!.IdentityClasses.Should().ContainSingle(c => c.Name == "EMU" && c.AliasSuffix == "_microsoft");
        profile.ReviewLauncher!.LaunchCommand.Should().Be("agency copilot");
        profile.ReviewLauncher.ReviewerCModel.Should().Be("mai-code-2");
    }
}
