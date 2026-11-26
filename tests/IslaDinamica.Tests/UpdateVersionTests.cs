using IslaDinamica.Services;

namespace IslaDinamica.Tests;

public class UpdateVersionTests
{
    [Theory]
    [InlineData("0.1.0", "0.1.1", true)]
    [InlineData("0.1.0", "v0.2.0", true)]
    [InlineData("0.2.0", "0.1.9", false)]
    [InlineData("1.0.0", "v1.0.0", false)]
    public void SemVer_compare_matches_expectation(string current, string latest, bool expectNewer)
    {
        var currentV = Version.Parse(current);
        var latestRaw = latest.TrimStart('v', 'V');
        var latestV = Version.Parse(latestRaw);
        Assert.Equal(expectNewer, latestV > currentV);
    }

    [Fact]
    public void UpdateFeedOptions_round_trips()
    {
        var path = Path.Combine(Path.GetTempPath(), "IslaDinamicaTests", Guid.NewGuid().ToString("N"), "update-feed.json");
        var options = new UpdateFeedOptions
        {
            GitHubOwner = "diego",
            GitHubRepo = "IslaDinamica"
        };
        options.Save(path);

        var loaded = UpdateFeedOptions.Load(path);
        Assert.Equal("diego", loaded.GitHubOwner);
        Assert.Equal("IslaDinamica", loaded.GitHubRepo);
    }
}
