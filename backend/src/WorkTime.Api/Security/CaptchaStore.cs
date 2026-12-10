// BR36: одноразовое хранилище заданий CAPTCHA в памяти (как UserActivityTracker — синглтон
// на процесс); просроченные записи вычищаются при выдаче.
using System.Collections.Concurrent;
using WorkTime.Application.Common;

namespace WorkTime.Api.Security;

/// <summary>
/// Реализация <see cref="ICaptchaStore"/> на <see cref="ConcurrentDictionary{TKey,TValue}"/> в памяти:
/// задание живёт не дольше TTL и гасится при первой же проверке (верной или отвергнутой),
/// поэтому повторная проверка того же идентификатора всегда отвергается.
/// </summary>
/// <returns></returns>
public sealed class CaptchaStore : ICaptchaStore
{
    // Алфавит без неоднозначных символов (0/O, 1/I): ответ человек читает без ошибок.
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    private const int ChallengeLength = 4;

    private readonly ConcurrentDictionary<Guid, Challenge> _challenges = new();

    private readonly TimeProvider _time;

    private readonly TimeSpan _ttl;

    /// <summary>Строит хранилище заданий CAPTCHA с заданной верхней границей жизни.</summary>
    /// <param name="timeProvider">Источник «сейчас» для TTL и чистки просроченных записей.</param>
    /// <param name="ttl">Верхняя граница жизни задания; просроченное задание отвергается.</param>
    /// <returns></returns>
    public CaptchaStore(TimeProvider timeProvider, TimeSpan ttl)
    {
        _time = timeProvider;
        _ttl = ttl;
    }

    /// <summary>Выдаёт новый одноразовый вопрос CAPTCHA и возвращает его открытый текст.</summary>
    /// <param name="cancellationToken">Отменяет операцию (хранилище в памяти работает синхронно).</param>
    /// <returns>Идентификатор нового задания и открытый текст ответа.</returns>
    public Task<(Guid Id, string ChallengeText)> IssueAsync(CancellationToken cancellationToken)
    {
        var now = _time.GetUtcNow();
        PruneExpired(now);

        var text = GenerateText();
        var id = Guid.NewGuid();
        _challenges[id] = new Challenge(text, now + _ttl);

        return Task.FromResult((id, text));
    }

    /// <summary>Проверяет ответ на вопрос CAPTCHA и гасит запись, поэтому повторная проверка того же идентификатора отвергается.</summary>
    /// <param name="id">Идентификатор задания; пустой Guid отвергается.</param>
    /// <param name="answer">Ответ пользователя; null отвергается.</param>
    /// <param name="cancellationToken">Отменяет операцию (хранилище в памяти работает синхронно).</param>
    /// <returns>true только если задание ещё не просрочено и ответ совпадает.</returns>
    public Task<bool> ValidateAsync(Guid id, string? answer, CancellationToken cancellationToken)
    {
        var now = _time.GetUtcNow();
        PruneExpired(now);

        // Запись гасится до сверки ответа, а не после неё: иначе повторный верный ответ прошёл бы.
        if (!_challenges.TryRemove(id, out var challenge))
        {
            return Task.FromResult(false);
        }

        if (challenge.ExpiresAt < now)
        {
            return Task.FromResult(false);
        }

        return Task.FromResult(string.Equals(challenge.Text, answer, StringComparison.Ordinal));
    }

    // Чистка просроченных записей: словарь рос бы без границ, если клиент бросает задание.
    private void PruneExpired(DateTimeOffset now)
    {
        foreach (var pair in _challenges)
        {
            if (pair.Value.ExpiresAt < now)
            {
                _challenges.TryRemove(pair.Key, out _);
            }
        }
    }

    // Ответ задания: случайные символы из алфавита без неоднозначных символов.
    private static string GenerateText()
    {
        var chars = new char[ChallengeLength];

        for (var i = 0; i < ChallengeLength; i++)
        {
            chars[i] = Alphabet[Random.Shared.Next(Alphabet.Length)];
        }

        return new string(chars);
    }

    // Запись задания: открытый текст и момент, после которого он просрочен.
    private sealed record Challenge(string Text, DateTimeOffset ExpiresAt);
}
