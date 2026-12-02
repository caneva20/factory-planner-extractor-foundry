using FactoryPlannerExtractor.Core;

namespace FactoryPlannerExtractor.Tests;

public sealed class ExporterTests : IDisposable {
    private readonly string _root = Path.Combine("/tmp/opencode", $"foundry-extractor-{Guid.NewGuid():N}");

    public void Dispose() {
        if (Directory.Exists(_root)) {
            Directory.Delete(_root, recursive: true);
        }
    }

    private string Index => Path.Combine(_root, "test-source", "index.json");

    [Fact]
    public void WritesDefinitionIconsAndIndexInTheDocumentedLayout() {
        var result = Exporter.Export(Fixtures.Request(_root, Fixtures.Data()));

        Assert.True(File.Exists(Path.Combine(_root, "test-source", "foundry", "1.0.0.1", "vanilla.json")));
        Assert.True(File.Exists(Path.Combine(_root, "test-source", "foundry", "1.0.0.1", "icons", "vanilla", "items", "base-iron-plate.png")));
        Assert.Equal(1, result.Revision);

        var index = (JsonObject) Json.Parse(File.ReadAllText(Index))!;
        Assert.Equal("test-source", index["id"]);
        Assert.Equal(ExtractorInfo.Version, ((JsonObject) index["extractor"]!)["version"]);
        var entry = SourceIndex.FindEntry(Index, "foundry", "1.0.0.1", "vanilla");
        Assert.Equal(result.Sha256, entry!.Sha256);
    }

    [Fact]
    public void KeepsTheRevisionWhileTheDefinitionIsUnchanged() {
        Exporter.Export(Fixtures.Request(_root, Fixtures.Data()));
        var second = Exporter.Export(Fixtures.Request(_root, Fixtures.Data()));

        Assert.False(second.Changed);
        Assert.Equal(1, second.Revision);
    }

    [Fact]
    public void RaisesTheRevisionWhenTheDefinitionChanges() {
        Exporter.Export(Fixtures.Request(_root, Fixtures.Data()));
        var second = Exporter.Export(Fixtures.Request(_root, Fixtures.Data(plateTimeMs: 4000)));

        Assert.True(second.Changed);
        Assert.Equal(2, second.Revision);
        Assert.Equal(2, SourceIndex.FindEntry(Index, "foundry", "1.0.0.1", "vanilla")!.Revision);
        Assert.Contains("\"revision\": 2", File.ReadAllText(second.DefinitionPath));
    }

    [Fact]
    public void ReplacesOnlyTheExportedVariantInTheIndex() {
        Exporter.Export(Fixtures.Request(_root, Fixtures.Data("1.0.0.1")));
        Exporter.Export(Fixtures.Request(_root, Fixtures.Data("1.0.0.1"), "Modded Pack"));
        Exporter.Export(Fixtures.Request(_root, Fixtures.Data("1.0.0.2")));

        Assert.NotNull(SourceIndex.FindEntry(Index, "foundry", "1.0.0.1", "vanilla"));
        Assert.NotNull(SourceIndex.FindEntry(Index, "foundry", "1.0.0.1", "modded-pack"));
        Assert.NotNull(SourceIndex.FindEntry(Index, "foundry", "1.0.0.2", "vanilla"));
    }

    [Fact]
    public void RemovesIconsTheVariantNoLongerUses() {
        Exporter.Export(Fixtures.Request(_root, Fixtures.Data()));
        var stale = Path.Combine(_root, "test-source", "foundry", "1.0.0.1", "icons", "vanilla", "items", "old.png");
        File.WriteAllBytes(stale, [1]);

        Exporter.Export(Fixtures.Request(_root, Fixtures.Data()));

        Assert.False(File.Exists(stale));
    }

    [Fact]
    public void RefusesAnIndexThatBelongsToAnotherSource() {
        Directory.CreateDirectory(Path.GetDirectoryName(Index)!);
        File.WriteAllText(Index, """{"schemaVersion":1,"id":"other","name":"Other","games":[]}""");

        Assert.Throws<InvalidDataException>(() => Exporter.Export(Fixtures.Request(_root, Fixtures.Data())));
    }

    [Fact]
    public void LeavesNoTemporaryFilesBehind() {
        Exporter.Export(Fixtures.Request(_root, Fixtures.Data()));

        Assert.Empty(Directory.EnumerateFiles(_root, "*.tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public void RefreshesVersionAndVariantNamesInAnExistingIndex() {
        Exporter.Export(Fixtures.Request(_root, Fixtures.Data()));
        Exporter.Export(Fixtures.Request(_root, Fixtures.Data()) with { VersionName = "Update 1 (1.0.0.1)" });

        var text = File.ReadAllText(Index);
        Assert.Contains("\"name\": \"Update 1 (1.0.0.1)\"", text);
        Assert.DoesNotContain("Version 1.0.0.1", text);
    }
}
