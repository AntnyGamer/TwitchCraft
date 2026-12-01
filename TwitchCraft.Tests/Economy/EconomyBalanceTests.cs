using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Data.Sqlite;
using TwitchCraft.Tests.TestInfrastructure;
using TwitchCraft_V1;
using Xunit;

namespace TwitchCraft.Tests.Economy;

[Collection(EconomyDatabaseCollection.Name)]
public sealed class EconomyBalanceTests
{
    [Fact]
    public void AdjustBalances_HandlesSingleAndDuplicateNormalizedUsers()
    {
        using TemporaryDirectory directory = new();
        TokenStore store = new(Path.Combine(directory.Path, "viewer_tokens.db"));

        using (TokenDatabaseCleanup.For(store))
        {
            Assert.True(store.AdjustBalances([new KeyValuePair<string, int>(" Solo ", 4)]));
            Assert.Equal(4, store.GetBalance("solo"));

            int adjustedCount = store.AdjustBalances(["Alice", " alice ", "@BOB", "bob"], 3);
            Assert.Equal(2, adjustedCount);
            Assert.Equal(6, store.GetBalance("alice"));
            Assert.Equal(6, store.GetBalance("BOB"));
        }
    }

    [Fact]
    public void BalanceWrites_PersistRosterAndNormalizedUserEdits()
    {
        using TemporaryDirectory directory = new();
        string databasePath = Path.Combine(directory.Path, "viewer_tokens.db");
        TokenStore store = new(databasePath);
        List<string> liveRoster = Enumerable.Range(0, 600)
            .Select(index => $"viewer_{index:D4}")
            .ToList();
        liveRoster.Insert(317, "randomdudereincarnatedx3");

        using (TokenDatabaseCleanup.For(store))
        {
            int adjustedCount = store.AdjustBalances(liveRoster, 25);

            Assert.Equal(liveRoster.Count, adjustedCount);
            foreach (string viewer in liveRoster)
            {
                Assert.Equal(25, store.GetBalance(viewer));
            }

            Assert.Equal(5, store.AdjustBalance(" @RandomDudeReincarnatedX3 ", 5));
            Assert.Equal(30, store.GetBalance("randomdudereincarnatedx3"));
        }

        TokenStore reopened = new(databasePath);
        using (TokenDatabaseCleanup.For(reopened))
        {
            foreach (string viewer in liveRoster)
            {
                Assert.Equal(viewer == "randomdudereincarnatedx3" ? 30 : 25, reopened.GetBalance(viewer.ToUpperInvariant()));
            }
        }
    }

    [Fact]
    public void PositiveAwards_RespectMaximumBalanceAndPreserveSpending()
    {
        using TemporaryDirectory directory = new();
        TokenStore store = new(Path.Combine(directory.Path, "viewer_tokens.db"));

        using (TokenDatabaseCleanup.For(store))
        {
            store.AdjustBalance("viewer", 90);
            store.AdjustBalance("viewer", 25, maximumBalance: 100);
            Assert.Equal(100, store.GetBalance("viewer"));

            Assert.True(store.TrySpend("viewer", 30));
            Assert.Equal(70, store.GetBalance("viewer"));
            store.AdjustBalance("viewer", 50, maximumBalance: 100);
            Assert.Equal(100, store.GetBalance("viewer"));
        }
    }

    [Fact]
    public void Adjust_UsesLiveBalanceLimitAndInvalidatesCachedBalancesWhenLowered()
    {
        using TemporaryDirectory directory = new();
        int maximumBalance = 100;
        TokenService tokens = new(Path.Combine(directory.Path, "viewer_tokens.db"), () => maximumBalance);
        using (TokenDatabaseCleanup.For(tokens))
        {
            Assert.Equal(90, tokens.Adjust("alice", 90));
            Assert.Equal(0, tokens.Adjust("alice", 0));
            Assert.Equal(2, tokens.Adjust(["alice", "bob"], 20));
            Assert.Equal(100, tokens.GetBalance("alice"));
            Assert.Equal(20, tokens.GetBalance("bob"));
            Assert.True(tokens.Adjust([new KeyValuePair<string, int>("alice", -25), new("bob", 100)]));
            Assert.Equal(75, tokens.GetBalance("alice"));
            Assert.Equal(100, tokens.GetBalance("bob"));

            Assert.Equal(0, tokens.Adjust(Array.Empty<string>(), 10));
            Assert.True(tokens.Adjust(Array.Empty<KeyValuePair<string, int>>()));
            maximumBalance = 50;
            tokens.ApplyMaximumBalance(maximumBalance);
            Assert.Equal(50, tokens.GetBalance("alice"));
            Assert.Equal(50, tokens.GetBalance("bob"));
            Assert.Equal(0, tokens.Adjust("alice", 10));
        }
    }

    [Fact]
    public void FollowReward_ReportsActualAwardAtBalanceLimit()
    {
        using TemporaryDirectory directory = new();
        TokenStore store = new(Path.Combine(directory.Path, "viewer_tokens.db"));

        using (TokenDatabaseCleanup.For(store))
        {
            store.AdjustBalance("viewer", 90);
            FollowRewardResult result = store.TryRewardFollower(
                "123456",
                "viewer",
                new DateTimeOffset(2026, 8, 27, 1, 2, 3, TimeSpan.Zero),
                100,
                out int awarded,
                maximumBalance: 100);

            Assert.Equal(FollowRewardResult.Rewarded, result);
            Assert.Equal(10, awarded);
            Assert.Equal(100, store.GetBalance("viewer"));
            Assert.True(store.TrySpend("viewer", 20));
            Assert.Equal(FollowRewardResult.AlreadyRewarded, store.TryRewardFollower(
                "123456", "viewer", new DateTimeOffset(2026, 8, 27, 2, 2, 3, TimeSpan.Zero),
                100, out int repeatedAward, maximumBalance: 100));
            Assert.Equal(0, repeatedAward);
            Assert.Equal(80, store.GetBalance("viewer"));
        }
    }

    [Fact]
    public void LeaderboardAndRank_AgreeOnNormalizedUsersTieBreaksAndLimits()
    {
        using TemporaryDirectory directory = new();
        TokenService tokens = new(Path.Combine(directory.Path, "viewer_tokens.db"), static () => 0);

        using (TokenDatabaseCleanup.For(tokens))
        {
            tokens.Award("charlie", 25);
            tokens.Award("Bob", 50);
            tokens.Award("alice", 50);
            tokens.Award("delta", 10);

            Assert.True(tokens.TryGetTopBalances(3, out IReadOnlyList<KeyValuePair<string, int>> leaders));
            Assert.Equal(["alice", "bob", "charlie"], leaders.Select(entry => entry.Key));
            Assert.Equal([50, 50, 25], leaders.Select(entry => entry.Value));

            Assert.True(tokens.TryGetTopBalances(2, out IReadOnlyList<KeyValuePair<string, int>> limited));
            Assert.Equal(["alice", "bob"], limited.Select(entry => entry.Key));

            Assert.True(tokens.TryGetRank("@ALICE", out TokenRankResult? alice));
            Assert.True(tokens.TryGetRank("bob", out TokenRankResult? bob));
            Assert.True(tokens.TryGetRank("Charlie", out TokenRankResult? charlie));
            Assert.True(tokens.TryGetRank("not_ranked", out TokenRankResult? missing));
            Assert.Null(missing);

            Assert.Equal(new TokenRankResult("alice", 50, 1), alice);
            Assert.Equal(new TokenRankResult("bob", 50, 2), bob);
            Assert.Equal(new TokenRankResult("charlie", 25, 3), charlie);
        }
    }

    [Fact]
    public void BalanceClampsAtValidLimitsAndDeletesZeroRows()
    {
        using TemporaryDirectory directory = new();
        string databasePath = Path.Combine(directory.Path, "viewer_tokens.db");
        TokenStore store = new(databasePath);

        using (TokenDatabaseCleanup.For(store))
        {
            store.AdjustBalance("viewer", int.MaxValue);
            store.AdjustBalance("viewer", 1);
            Assert.Equal(int.MaxValue, store.GetBalance("viewer"));

            store.AdjustBalance("viewer", -int.MaxValue);
            Assert.Equal(0, store.GetBalance("viewer"));
        }

        using (SqliteConnection connection = new($"Data Source={databasePath}"))
        {
            connection.Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM TokenBalances WHERE Username = 'viewer';";
            Assert.Equal(0L, (long)command.ExecuteScalar()!);
        }

        TokenStore reader = new(databasePath);
        using (TokenDatabaseCleanup.For(reader))
        {
            Assert.Equal(0, reader.GetBalance("viewer"));
        }
    }
}
