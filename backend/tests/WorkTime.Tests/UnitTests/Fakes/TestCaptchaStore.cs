// Только для тестов: не входит в поставку. ICaptchaStore с детерминированным текстом и той же
// одноразовостью, что у боевого CaptchaStore: любая проверка гасит запись.
using WorkTime.Application.Common;

namespace WorkTime.Tests.UnitTests.Fakes;

public class TestCaptchaStore : ICaptchaStore
{
    private readonly HashSet<Guid> _live = new();

    /// <summary>Текст challenge, который тесты называют при проверке.</summary>
    public string Text { get; } = "ABCD";

    /// <summary>Сколько challenge было выдано (BR36: новый challenge при отказе).</summary>
    public int IssuedCount { get; private set; }

    public Task<(Guid Id, string ChallengeText)> IssueAsync(CancellationToken cancellationToken)
    {
        var id = Guid.NewGuid();
        _live.Add(id);
        IssuedCount++;

        return Task.FromResult((id, Text));
    }

    public Task<bool> ValidateAsync(Guid id, string? answer, CancellationToken cancellationToken)
    {
        var wasLive = _live.Remove(id);

        return Task.FromResult(wasLive && answer == Text);
    }
}
