using System;
using TwitchCraft_V1;

namespace TwitchCraft.Tests.TestInfrastructure;

internal readonly struct TokenDatabaseCleanup : IDisposable
{
    private readonly Action _close;

    private TokenDatabaseCleanup(Action close)
    {
        _close = close;
    }

    internal static TokenDatabaseCleanup For(TokenStore store) => new(store.CloseConnection);

    internal static TokenDatabaseCleanup For(TokenService tokens) => new(tokens.Close);

    public void Dispose() => _close();
}
