using System.Collections.Concurrent;

namespace MarketDunas.Api.Modules.Access;

/// <summary>Pausa temporal por cuenta tras varios intentos fallidos seguidos. En memoria: se reinicia con la API.</summary>
public sealed class LoginThrottle(TimeProvider clock)
{
    public const int MaxFailures = 5;
    public static readonly TimeSpan Pause = TimeSpan.FromMinutes(5);
    private const int MaxTracked = 10_000;

    private readonly ConcurrentDictionary<string, (int Count, DateTimeOffset Last)> _failures = new(StringComparer.OrdinalIgnoreCase);

    public bool IsPaused(string userName) =>
        _failures.TryGetValue(userName, out var entry) && entry.Count >= MaxFailures && clock.GetUtcNow() - entry.Last < Pause;

    public void Failed(string userName)
    {
        var now = clock.GetUtcNow();
        if (_failures.Count >= MaxTracked)
        {
            foreach (var (name, entry) in _failures)
            {
                if (now - entry.Last >= Pause)
                {
                    _failures.TryRemove(name, out _);
                }
            }
        }

        _failures.AddOrUpdate(userName, (1, now), (_, entry) => (now - entry.Last >= Pause ? 1 : entry.Count + 1, now));
    }

    public void Succeeded(string userName) => _failures.TryRemove(userName, out _);
}
