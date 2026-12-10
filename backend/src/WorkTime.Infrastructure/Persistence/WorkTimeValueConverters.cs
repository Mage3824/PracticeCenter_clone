using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace WorkTime.Infrastructure.Persistence;

/// <summary>
/// Общие конвертеры значений контракта: колонка даты и длительность перерыва в минутах.
/// </summary>
internal static class WorkTimeValueConverters
{
    /// <summary>
    /// [EF2] Конвертер колонки даты: домен хранит DateTime, чья временная часть не имеет
    /// смысла — при записи она обнуляется, при чтении MySQL возвращает полночную дату.
    /// </summary>
    internal static readonly ValueConverter<DateTime, DateTime> DateOnly =
        new(value => value.Date, value => value);

    /// <summary>
    /// [EF4] Конвертер перерыва: TimeSpan? хранится в целых минутах, округление идёт вниз,
    /// чтобы перерыв 4 мин 59 с не считался пятиминутным (порог BR8 по фактической длительности).
    /// </summary>
    internal static readonly ValueConverter<TimeSpan?, int?> DurationMinutes =
        new(
            value => value.HasValue ? (int?)(int)Math.Floor(value.Value.TotalMinutes) : null,
            value => value.HasValue ? TimeSpan.FromMinutes(value.Value) : null);
}
