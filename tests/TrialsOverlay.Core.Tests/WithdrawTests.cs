using System.Text;

namespace TrialsOverlay.Core.Tests;

// Withdrawing a contribution: the store's Removed / Cleared events and POST /api/withdraw on the wire.
public class WithdrawTests
{
    static byte[] U(string s) => Encoding.UTF8.GetBytes(s);

    static AnswerEntry E(string trial, string seed, string code) =>
        new(trial, seed, code, null, new DateTimeOffset(2026, 12, 8, 0, 0, 0, TimeSpan.Zero));

    static AnswerStore Store(string? error = null) =>
        new(AnswerTable.Empty.Put(E("A", "1001", "c1")).Put(E("B", "2002", "c2")), _ => error);

    [Fact] public void Remove_RaisesRemovedWithTheKey()
    {
        var s = Store();
        var got = new List<(string, string)>();
        s.Removed += (t, k) => got.Add((t, k));
        Assert.Null(s.Remove("A", "1001"));
        Assert.Equal(new[] { ("A", "1001") }, got);
    }

    [Fact] public void Remove_MissingKey_RaisesNothing()
    {
        var s = Store();
        var n = 0;
        s.Removed += (_, _) => n++;
        Assert.Null(s.Remove("C", "3003"));
        Assert.Equal(0, n);
    }

    [Fact] public void Remove_SaveFails_RaisesNothing()
    {
        var s = Store("locked");
        var n = 0;
        s.Removed += (_, _) => n++;
        Assert.Equal("locked", s.Remove("A", "1001"));
        Assert.Equal(0, n);
    }

    [Fact] public void Clear_RaisesCleared()
    {
        var s = Store();
        var n = 0;
        s.Cleared += () => n++;
        Assert.Null(s.Clear());
        Assert.Equal(1, n);
    }

    [Fact] public void Clear_Empty_RaisesNothing()
    {
        var s = new AnswerStore(AnswerTable.Empty, _ => null);
        var n = 0;
        s.Cleared += () => n++;
        Assert.Null(s.Clear());
        Assert.Equal(0, n);
    }

    [Fact] public void Clear_SaveFails_RaisesNothing()
    {
        var s = Store("locked");
        var n = 0;
        s.Cleared += () => n++;
        Assert.Equal("locked", s.Clear());
        Assert.Equal(0, n);
    }

    [Fact] public void Bodies() =>
        Assert.Equal(("{\"trial\":\"PF_Trial\",\"seed\":\"999999\"}", "{\"all\":true}"),
            (Encoding.UTF8.GetString(OnlineJson.WithdrawBody("PF_Trial", "999999")), Encoding.UTF8.GetString(OnlineJson.WithdrawAllBody())));

    [Fact] public void Withdraw_Ok_GivesTheCount() =>
        Assert.Equal(new WithdrawResult(true, 3), OnlineJson.Withdraw(200, U("{\"ok\":true,\"removed\":3}")));

    [Theory]
    [InlineData("{\"ok\":true}")]
    [InlineData("{\"ok\":true,\"removed\":-1}")]
    [InlineData("{\"ok\":true,\"removed\":1.5}")]
    [InlineData("{\"ok\":true,\"removed\":\"2\"}")]
    public void Withdraw_OkWithABadCount_IsOkWithZero(string body) =>
        Assert.Equal(new WithdrawResult(true, 0), OnlineJson.Withdraw(200, U(body)));

    [Theory]
    [InlineData(200, "{\"ok\":false,\"removed\":2}")]
    [InlineData(200, "{\"removed\":2}")]
    [InlineData(200, "garbage")]
    [InlineData(200, "")]
    [InlineData(200, "[]")]
    [InlineData(400, "{\"error\":\"invalid\"}")]
    [InlineData(401, "{\"ok\":true,\"removed\":1}")]
    [InlineData(403, "{\"ok\":true,\"removed\":1}")]
    [InlineData(500, "<html>boom</html>")]
    public void Withdraw_AnythingElse_Fails(int status, string body) =>
        Assert.Equal(WithdrawResult.Failed, OnlineJson.Withdraw(status, U(body)));
}
