using System.Text;
using TrialsOverlay.Core;
using Xunit;

namespace TrialsOverlay.Core.Tests;

public class LocaleFileTests
{
    // Single quotes keep the samples readable; J turns them into JSON's double quotes.
    static byte[] J(string json) => Encoding.UTF8.GetBytes(json.Replace('\'', '"'));

    const string Meta = "'meta':{'language':'Türkçe','translators':['Kadrxy','Umut']}";
    const string Valid = "{" + Meta + ",'app':{'Hello':'Merhaba','Seed':'Tohum {seed}'},"
        + "'game':{'difficulties':{'Easy':'Giriş'},'programs':{'p1':'Program'},'variators':{'Fog':'Sis'}}}";

    [Fact]
    public void Parse_Valid()
    {
        var data = LocaleFile.Parse(J(Valid));
        Assert.NotNull(data);
        Assert.Equal("Türkçe", data.LanguageName);
        Assert.Equal(new[] { "Kadrxy", "Umut" }, data.Translators);
        Assert.Equal(2, data.App.Count);
        Assert.Equal("Merhaba", data.App["Hello"]);
        Assert.Equal("Tohum {seed}", data.App["Seed"]);
        Assert.Equal("Giriş", data.Difficulties["Easy"]);
        Assert.Equal("Sis", data.Variators["Fog"]);
    }

    [Fact]
    public void Parse_AcceptsBom() => Assert.Equal("Türkçe", LocaleFile.Parse([0xEF, 0xBB, 0xBF, .. J(Valid)])?.LanguageName);

    [Fact]
    public void Parse_GameOptional()
    {
        var data = LocaleFile.Parse(J("{" + Meta + ",'app':{'Hello':'Merhaba'}}"));
        Assert.NotNull(data);
        Assert.Equal("Merhaba", data.App["Hello"]);
        Assert.Empty(data.Difficulties);
        Assert.Empty(data.Variators);
    }

    [Fact]
    public void Parse_NullValuesSkipped()
    {
        var data = LocaleFile.Parse(J("{" + Meta + ",'app':{'Hello':null,'Seed':'Tohum {seed}'},"
            + "'game':{'variators':{'Fog':null,'Gas':'Gaz'}}}"));
        Assert.NotNull(data);
        Assert.False(data.App.ContainsKey("Hello"));
        Assert.Equal("Tohum {seed}", data.App["Seed"]);
        Assert.False(data.Variators.ContainsKey("Fog"));
        Assert.Equal("Gaz", data.Variators["Gas"]);
    }

    [Fact]
    public void Parse_IgnoresProgramsAndUnknownMembers()
    {
        var data = LocaleFile.Parse(J("{'meta':{'language':'Türkçe','translators':['Kadrxy'],'note':5},"
            + "'app':{'Hello':'Merhaba'},"
            + "'game':{'programs':{'p1':5,'p2':{'a':[1,true]},'p3':null},'difficulties':{'Easy':'Giriş'},'other':[1,2]},"
            + "'extra':{'x':[false,{'y':1.5}]}}"));
        Assert.NotNull(data);
        Assert.Equal("Merhaba", data.App["Hello"]);
        Assert.Equal("Giriş", data.Difficulties["Easy"]);
        Assert.Empty(data.Variators);
    }

    public static IEnumerable<object[]> InvalidInputs()
    {
        yield return new object[] { Array.Empty<byte>() };
        yield return new object[] { J("not json") };
        yield return new object[] { new byte[] { 0xFF, 0xFE } };
        yield return new object[] { J("[" + Valid + "]") };
        yield return new object[] { J("{'app':{'Hello':'Merhaba'}}") };
        yield return new object[] { J("{" + Meta + "}") };
        yield return new object[] { J("{'meta':{'translators':['Kadrxy']},'app':{}}") };
        yield return new object[] { J("{'meta':{'language':'Türkçe','translators':'Kadrxy'},'app':{}}") };
        yield return new object[] { J("{'meta':{'language':'Türkçe','translators':['Kadrxy',5]},'app':{}}") };
        yield return new object[] { J("{" + Meta + ",'app':{'Hello':5}}") };
        yield return new object[] { J("{" + Meta + ",'app':{'Hello':{'x':'y'}}}") };
        yield return new object[] { J("{" + Meta + ",'app':{'Hello':'Merhaba','Hello':'Selam'}}") };
        yield return new object[] { J(Valid + new string(' ', LocaleFile.MaxBytes + 1 - Encoding.UTF8.GetByteCount(Valid))) };
        yield return new object[] { J("{" + Meta + ",'app':{},'extra':[[[[[[[[1]]]]]]]]}") };
    }

    [Theory, MemberData(nameof(InvalidInputs))]
    public void Parse_Invalid_ReturnsNull(byte[] bytes) => Assert.Null(LocaleFile.Parse(bytes));
}
