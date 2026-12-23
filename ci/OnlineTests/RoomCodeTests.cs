using System;
using System.Linq;
using Bubba.Online;
using Xunit;

public class RoomCodeTests
{
    [Fact]
    public void NewCodesAreFourLettersWithNoVowels()
    {
        for (int seed = 0; seed < 1000; seed++)
        {
            string code = RoomCode.New(new Random(seed));
            Assert.Equal(4, code.Length);
            Assert.All(code, c => Assert.Contains(c, RoomCode.Alphabet));
        }
        Assert.DoesNotContain(RoomCode.Alphabet, c => "AEIOUY".Contains(c));
    }

    [Fact]
    public void NewCodesVary()
    {
        var rng = new Random(7);
        Assert.True(Enumerable.Range(0, 200).Select(_ => RoomCode.New(rng)).Distinct().Count() > 150);
    }

    [Theory]
    [InlineData(" bc-df ", "BCDF")]
    [InlineData("b c d f", "BCDF")]
    [InlineData("XZWV", "XZWV")]
    public void TypedCodesAreTidied(string typed, string expected)
    {
        Assert.True(RoomCode.TryClean(typed, out var code));
        Assert.Equal(expected, code);
    }

    [Theory]
    [InlineData("BCAF")]   // a vowel is never in a code
    [InlineData("")]
    [InlineData(null)]
    [InlineData("BCD")]
    [InlineData("BCDFG")]
    [InlineData("BC1F")]
    public void WrongCodesAreRefused(string typed)
    {
        Assert.False(RoomCode.TryClean(typed, out var code));
        Assert.Null(code);
    }

    [Fact]
    public void SessionNameKeepsBuildsApart()
    {
        Assert.Equal("bfg-1-abc123-BCDF", RoomCode.SessionName("BCDF", 1, "abc123"));
        Assert.NotEqual(RoomCode.SessionName("BCDF", 1, "a"), RoomCode.SessionName("BCDF", 1, "b"));
    }
}
