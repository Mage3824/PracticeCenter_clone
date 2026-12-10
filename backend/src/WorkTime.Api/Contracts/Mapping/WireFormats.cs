using System.Globalization;

namespace WorkTime.Api.Contracts.Mapping;

// Перегрузка «или null» отдаёт половину соответствующей ячейки контракта; без null она
// применяется там, где контракт null не допускает.
/// <summary>Одно место решений по скалярным типам: доменное значение становится текстом провода, и все контроллеры используют один и тот же конверт.</summary>
public class WireFormats
{
    private const string DateFormat = "yyyy-MM-dd";

    private const string TimestampFormat = "yyyy-MM-dd'T'HH:mm:ss";

    // Политика BR32/часовых зон — этап 4.
    /// <summary>Дата «YYYY-MM-DD» без временной части: шум полуночи не пересекает провод.</summary>
    /// <param name="date">Дата с любой временной частью.</param>
    /// <returns>Текст даты «YYYY-MM-DD».</returns>
    public static string FormatDate(DateTime date)
    {
        return date.Date.ToString(DateFormat, CultureInfo.InvariantCulture);
    }

    /// <summary>Серверное время без суффикса часовой зоны.</summary>
    /// <param name="timestamp">Серверная дата и время.</param>
    /// <returns>Текст «YYYY-MM-DD HH:mm:ss» без суффикса часовой зоны.</returns>
    public static string FormatTimestamp(DateTime timestamp)
    {
        return timestamp.ToString(TimestampFormat, CultureInfo.InvariantCulture);
    }

    /// <summary>Серверное время без суффикса часовой зоны; null остаётся null.</summary>
    /// <param name="timestamp">Серверная дата и время или null.</param>
    /// <returns>Текст «YYYY-MM-DD HH:mm:ss»; null остаётся null.</returns>
    public static string? FormatTimestamp(DateTime? timestamp)
    {
        if (timestamp == null)
        {
            return null;
        }

        return timestamp.Value.ToString(TimestampFormat, CultureInfo.InvariantCulture);
    }

    /// <summary>Время суток «HH:mm», 24 часа, минуты — секунды для часов никогда не важны.</summary>
    /// <param name="timeOfDay">Время суток.</param>
    /// <returns>Текст «HH:mm» в 24-часовой форме.</returns>
    public static string FormatTimeOfDay(TimeSpan timeOfDay)
    {
        return PadTwo(timeOfDay.Hours) + ":" + PadTwo(timeOfDay.Minutes);
    }

    /// <summary>Время суток «HH:mm»; null означает «ещё открыто» (BR2, BR10, BR15).</summary>
    /// <param name="timeOfDay">Время суток или null для ещё открытого интервала.</param>
    /// <returns>Текст «HH:mm»; null означает «ещё открыто».</returns>
    public static string? FormatTimeOfDay(TimeSpan? timeOfDay)
    {
        if (timeOfDay == null)
        {
            return null;
        }

        return FormatTimeOfDay(timeOfDay.Value);
    }

    /// <summary>Длительность как целые минуты; null означает «ещё открыто».</summary>
    /// <param name="duration">Длительность или null для открытого интервала.</param>
    /// <returns>Целое число минут; null означает «ещё открыто».</returns>
    public static long? GetMinutesOfDuration(TimeSpan? duration)
    {
        if (duration == null)
        {
            return null;
        }

        return GetMinutesOfSpan(duration.Value);
    }

    // TimeSpan считает целые тики, поэтому округление гасит погрешность TotalMinutes, а не реальную дробь.
    /// <summary>Длительность значения, которое всегда присутствует (итог отчёта); округление гасит только погрешность минутного представления.</summary>
    /// <param name="duration">Длительность, которая всегда присутствует.</param>
    /// <returns>Целое число минут округлённой длительности.</returns>
    public static long GetMinutesOfSpan(TimeSpan duration)
    {
        return (long)Math.Round(duration.TotalMinutes, MidpointRounding.AwayFromZero);
    }

    /// <summary>Guid как канонический текст идентификатора; null для незаполненной ссылки.</summary>
    /// <param name="id">Идентификатор или null для незаполненной ссылки.</param>
    /// <returns>Канонический текст идентификатора; null для незаполненной ссылки.</returns>
    public static string? FormatGuid(Guid? id)
    {
        if (id == null || id.Value == Guid.Empty)
        {
            return null;
        }

        return id.Value.ToString("D", CultureInfo.InvariantCulture);
    }

    private static string PadTwo(int value)
    {
        return value.ToString("D2", CultureInfo.InvariantCulture);
    }
}
