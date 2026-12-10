// Только для тестов: не входит в поставку.
namespace WorkTime.Tests.UnitTests.Fakes;

/// <summary>
/// <see cref="TimeProvider"/> с задаваемым моментом: тесты фиксируют «сейчас», чтобы метки
/// журнала и граница ретенции (BR29) были предсказуемы.
/// </summary>
public sealed class FixedTimeProvider : TimeProvider
{
    private DateTimeOffset _utcNow;

    private readonly TimeSpan? _localOffset;

    /// <summary>Задаёт момент «сейчас» для этого провайдера; локальное смещение — offset переданного момента.</summary>
    /// <param name="utcNow">Момент UTC, который вернёт <see cref="GetUtcNow"/>.</param>
    public FixedTimeProvider(DateTimeOffset utcNow)
    {
        _utcNow = utcNow;
    }

    /// <summary>
    /// Задаёт момент «сейчас» и фиксированное локальное смещение: суточная граница BR35 считается
    /// по локальной дате сервера, поэтому тесты задают смещение напрямую и не зависят от часовой зоны машины.
    /// </summary>
    /// <param name="utcNow">Момент UTC, который вернёт <see cref="GetUtcNow"/>.</param>
    /// <param name="localOffset">Смещение локального времени сервера относительно UTC (например +3 часа для московского времени).</param>
    public FixedTimeProvider(DateTimeOffset utcNow, TimeSpan localOffset)
    {
        _utcNow = utcNow;
        _localOffset = localOffset;
    }

    /// <summary>Меняет «сейчас» между шагами теста (например для ретенции BR29).</summary>
    /// <param name="utcNow">Новый момент UTC.</param>
    public void SetUtcNow(DateTimeOffset utcNow)
    {
        _utcNow = utcNow;
    }

    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow() =>
        _localOffset.HasValue ? _utcNow.ToOffset(_localOffset.Value) : _utcNow;
}