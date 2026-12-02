using AgentBridge.Core;
using Xunit;

public class JsonTests
{
    [Fact]
    public void ReadsAndWritesEveryKind()
    {
        string text = "{\"a\":1,\"b\":-2.5,\"c\":true,\"d\":false,\"e\":null,\"f\":\"hi\",\"g\":[1,[2]],\"h\":{}}";

        Json value = JsonReader.Parse(text);

        Assert.Equal(text, JsonWriter.Write(value));
        Assert.Equal(-2.5, value.Get("b")!.AsNumber);
        Assert.Equal(JsonKind.Null, value.Get("e")!.Kind);
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData("-0.5", -0.5)]
    [InlineData("1e3", 1000)]
    [InlineData("2.5E-1", 0.25)]
    [InlineData("4135246", 4135246)]
    public void ReadsNumbers(string text, double expected)
    {
        Assert.Equal(expected, JsonReader.Parse(text).AsNumber);
    }

    [Fact]
    public void WritesWholeNumbersWithoutAPoint()
    {
        Assert.Equal("[7,3.53,4135246,null]", JsonWriter.Write(Json.List(7, 3.53, 4135246L, double.NaN)));
    }

    [Fact]
    public void ReadsEscapes()
    {
        Json value = JsonReader.Parse("\"a\\\"b\\\\c\\/d\\n\\t\\u00e9\\ud83d\\ude00\"");

        Assert.Equal("a\"b\\c/d\n\té\U0001F600", value.AsText);
    }

    [Fact]
    public void WritesEscapes()
    {
        Assert.Equal("\"q\\\"b\\\\n\\nt\\tc\\u0001\"", JsonWriter.Write(Json.Text("q\"b\\n\nt\tc\u0001")));
    }

    [Fact]
    public void StripsUnityRichTextTagsFromStrings()
    {
        Json value = Json.Object(("label", "Smith<color=#999999FF>, Computer</color> <b>now</b>"));

        Assert.Equal("{\"label\":\"Smith, Computer now\"}", JsonWriter.Write(value));
    }

    [Fact]
    public void KeepsAngleBracketsThatAreNotRichText()
    {
        Assert.Equal("\"a < b > c\"", JsonWriter.Write(Json.Text("a < b > c")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("{\"a\" 1}")]
    [InlineData("[1,]")]
    [InlineData("01")]
    [InlineData("1.")]
    [InlineData("\"abc")]
    [InlineData("\"a\nb\"")]
    [InlineData("tru")]
    [InlineData("{} {}")]
    [InlineData("\"\\x\"")]
    public void RefusesBadJson(string text)
    {
        Assert.Throws<JsonParseError>(() => JsonReader.Parse(text));
    }

    [Fact]
    public void RefusesDeepNesting()
    {
        string deep = new string('[', 100) + new string(']', 100);

        Assert.Throws<JsonParseError>(() => JsonReader.Parse(deep));
    }

    [Fact]
    public void KeepsTheLastValueOfARepeatedKey()
    {
        Assert.Equal(2, JsonReader.Parse("{\"a\":1,\"a\":2}").Get("a")!.AsNumber);
    }
}
