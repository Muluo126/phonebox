using System.Text.Json;
using PhoneBox.Agent;
using Xunit;

public class ForkUpdateTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EmbeddedAssetNeverWinsOverSystemAssetRegardlessOfOrder(bool reverse)
    {
        var assets = new[] { "PhoneBox-0.10.15.apk", "PhoneBox-0.10.15-gecko128-armv7.apk" };
        if (reverse) Array.Reverse(assets);
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(new
        {
            tag_name = "v0.10.15", html_url = "https://github.com/Muluo126/phonebox/releases/tag/v0.10.15",
            assets = assets.Select(name => new { name, browser_download_url = "https://example.test/" + name })
        }));
        Assert.Equal("https://example.test/PhoneBox-0.10.15.apk", UpdateService.SelectAssets(doc.RootElement, "win-x64").Apk);
    }

    [Theory]
    [InlineData("0.10.15-gecko128", true)]
    [InlineData("0.10.15", false)]
    [InlineData(null, false)]
    public void EmbeddedBuildIsIdentifiedForManualUpdates(string? version, bool expected) =>
        Assert.Equal(expected, UpdateService.IsEmbeddedApp(version));

    [Fact]
    public void NewConfigurationsUseTheFork() => Assert.Equal("Muluo126/phonebox", new UpdateConfig().Repo);
}
