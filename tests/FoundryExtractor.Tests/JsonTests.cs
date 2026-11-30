using FactoryPlannerExtractor.Core;

namespace FactoryPlannerExtractor.Tests;

public sealed class JsonTests {
    [Fact]
    public void RoundTripsNestedValuesAndKeepsMemberOrder() {
        var written = Json.Write(Json.Parse("""{"b":1,"a":[true,null,"x\n\"y\"",0.05],"c":{"d":2.5}}"""));

        Assert.Equal(written, Json.Write(Json.Parse(written)));
        Assert.True(written.IndexOf("\"b\"", StringComparison.Ordinal) < written.IndexOf("\"a\"", StringComparison.Ordinal));
        Assert.Contains("\"x\\n\\\"y\\\"\"", written);
    }

    [Fact]
    public void WritesWholeNumbersWithoutADecimalPoint() {
        Assert.Equal("[\n  3,\n  0.05\n]\n", Json.Write(new List<object?> { 3.0, 0.05 }));
    }

    [Fact]
    public void RejectsTrailingContent() {
        Assert.Throws<InvalidDataException>(() => Json.Parse("{} x"));
    }
}
