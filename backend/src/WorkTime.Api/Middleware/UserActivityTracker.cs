using System.Collections.Concurrent;
using WorkTime.Api.Configuration;

namespace WorkTime.Api.Middleware;

/// <summary>Память последней активности по субъекту токена (BR32): один экземпляр на процесс, просроченные записи удаляет компонент конвейера HTTP, поэтому словарь не растёт бесконечно.</summary>
public class UserActivityTracker
{
    private readonly ConcurrentDictionary<string, DateTime> _lastActivity = new();
    private readonly TimeSpan _limit;
    private readonly object _pruneLock = new();
    private DateTime _lastPruneAt = DateTime.MinValue;

    /// <summary>Трекер активности: окно неактивности совпадает со сроком жизни токенов (BR32).</summary>
    /// <param name="settings">Настройки JWT с окном неактивности.</param>
    /// <returns></returns>
    public UserActivityTracker(JwtSettings settings)
    {
        this._limit = TimeSpan.FromMinutes(settings.ExpiryMinutes);
    }

    /// <summary>Окно неактивности, после которого сессия считается просроченной (BR32).</summary>
    /// <returns>Окно неактивности BR32 — столько минут, сколько живёт токен доступа.</returns>
    public TimeSpan InactivityLimit => this._limit;

    /// <summary>Истинно, когда с последней записанной активности прошло больше окна BR32.</summary>
    /// <param name="subject">Идентификатор субъекта.</param>
    /// <param name="now">Момент, с которым сравнивается запись.</param>
    /// <returns>Истина, когда с последней активности прошло больше окна неактивности.</returns>
    public bool IsExpired(string subject, DateTime now)
    {
        if (!_lastActivity.TryGetValue(subject, out var lastActivity))
        {
            return false;
        }

        return now - lastActivity > _limit;
    }

    /// <summary>Записывает момент активности субъекта: любой аутентифицированный запрос продлевает сессию.</summary>
    /// <param name="subject">Идентификатор субъекта.</param>
    /// <param name="now">Момент активности.</param>
    /// <returns></returns>
    public void RecordActivity(string subject, DateTime now)
    {
        _lastActivity[subject] = now;

        PruneExpired(now);
    }

    private void PruneExpired(DateTime now)
    {
        lock (_pruneLock)
        {
            if (now - _lastPruneAt < _limit)
            {
                return;
            }

            _lastPruneAt = now;

            foreach (var pair in _lastActivity)
            {
                if (now - pair.Value > _limit)
                {
                    _lastActivity.TryRemove(pair.Key, out _);
                }
            }
        }
    }
}
