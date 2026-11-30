using FactoryPlannerExtractor.Core;

namespace FactoryPlannerExtractor.Tests;

public sealed class ExportGateTests : IDisposable {
    private readonly string _root = Path.Combine("/tmp/opencode", $"foundry-gate-{Guid.NewGuid():N}");

    public void Dispose() {
        if (Directory.Exists(_root)) {
            Directory.Delete(_root, recursive: true);
        }
    }

    private bool IsCurrent(string stamp = "stamp", string variant = "Vanilla", string version = "1.0.0.1") =>
        ExportGate.IsCurrent(_root, "test-source", "foundry", version, variant, stamp);

    [Fact]
    public void IsNotCurrentBeforeTheFirstExport() => Assert.False(IsCurrent());

    [Fact]
    public void IsCurrentAfterAnExportWithTheSameStamp() {
        Exporter.Export(Fixtures.Request(_root, Fixtures.Data()));

        Assert.True(IsCurrent());
    }

    [Fact]
    public void IsNotCurrentWhenTheStampChanges() {
        Exporter.Export(Fixtures.Request(_root, Fixtures.Data()));

        Assert.False(IsCurrent("other"));
    }

    [Fact]
    public void IsNotCurrentForAnotherVariantOrVersion() {
        Exporter.Export(Fixtures.Request(_root, Fixtures.Data()));

        Assert.False(IsCurrent(variant: "Modded"));
        Assert.False(IsCurrent(version: "1.0.0.2"));
    }

    [Fact]
    public void IsNotCurrentWhenTheDefinitionWasDeleted() {
        var result = Exporter.Export(Fixtures.Request(_root, Fixtures.Data()));
        File.Delete(result.DefinitionPath);

        Assert.False(IsCurrent());
    }

    [Fact]
    public void IsNotCurrentWhenTheIndexLostTheEntry() {
        Exporter.Export(Fixtures.Request(_root, Fixtures.Data()));
        File.Delete(Path.Combine(_root, "test-source", "index.json"));

        Assert.False(IsCurrent());
    }

    [Fact]
    public void TreatsAnUnreadableStateAsOutdated() {
        Exporter.Export(Fixtures.Request(_root, Fixtures.Data()));
        File.WriteAllText(Path.Combine(_root, "test-source", "export-state.json"), "{ not json");

        Assert.False(IsCurrent());
    }

    [Fact]
    public void StampsDifferWhenAnyPartDiffers() {
        Assert.Equal(ExportGate.Stamp(["a", "b"]), ExportGate.Stamp(["a", "b"]));
        Assert.NotEqual(ExportGate.Stamp(["a", "b"]), ExportGate.Stamp(["a", "c"]));
    }
}
