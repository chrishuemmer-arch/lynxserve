using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace LynxServe.Services;

public sealed class AdminSessionRegistry
{
    private static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(12);
    private readonly ConcurrentDictionary<string, DateTimeOffset> sessions = new();

    public string Create()
    {
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        sessions[token] = DateTimeOffset.UtcNow.Add(SessionLifetime);
        return token;
    }

    public bool IsValid(string token)
    {
        if (!sessions.TryGetValue(token, out var expiresAt))
        {
            return false;
        }

        if (expiresAt > DateTimeOffset.UtcNow)
        {
            return true;
        }

        sessions.TryRemove(token, out _);
        return false;
    }

    public void Revoke(string token) => sessions.TryRemove(token, out _);
}
