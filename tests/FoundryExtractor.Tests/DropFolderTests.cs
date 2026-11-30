using FactoryPlannerExtractor.Core;

namespace FactoryPlannerExtractor.Tests;

public sealed class DropFolderTests {
    private static Func<string, string?> Environment(params (string Key, string Value)[] values) =>
        key => values.Where(pair => pair.Key == key).Select(pair => pair.Value).FirstOrDefault();

    [Fact]
    public void WindowsUsesAppData() {
        var path = DropFolder.Resolve(Environment(("APPDATA", @"C:\Users\me\AppData\Roaming")));

        Assert.Equal(Path.Combine(@"C:\Users\me\AppData\Roaming", "FactoryPlanner", "local-sources"), path);
    }

    [Fact]
    public void ProtonReachesTheLinuxConfigFolderThroughTheZDrive() {
        var path = DropFolder.Resolve(Environment(("WINEPREFIX", "/x"), ("HOME", "/home/me")));

        Assert.Equal("Z:/home/me/.config/FactoryPlanner/local-sources", path);
    }

    [Fact]
    public void ProtonPrefersXdgConfigHome() {
        var path = DropFolder.Resolve(Environment(("STEAM_COMPAT_DATA_PATH", "/x"), ("HOME", "/home/me"), ("XDG_CONFIG_HOME", "/cfg")));

        Assert.Equal("Z:/cfg/FactoryPlanner/local-sources", path);
    }

    [Fact]
    public void FailsWhenTheEnvironmentOffersNoHome() {
        Assert.Throws<InvalidOperationException>(() => DropFolder.Resolve(Environment(("WINEPREFIX", "/x"))));
    }
}

public sealed class GameVersionsTests {
    [Theory]
    [InlineData("0.6.0.29402", "Update 5 (0.6.0.29402)")]
    [InlineData("0.7.0.1", "0.7.0.1")]
    [InlineData("0.60.1.1", "0.60.1.1")]
    public void NamesTheUpdateByVersionPrefix(string version, string expected) =>
        Assert.Equal(expected, GameVersions.DisplayName(version));
}
