using System.Globalization;

namespace WorkTime.Api.Contracts.Validators;

/// <summary>Разбор скаляров запроса в доменные скаляры с конвертом 400 для непригодного значения; ничего не читает из хранилища — это синтаксис запроса, не бизнес-правило.</summary>
public class RequestParsers
{
    private const string DateFormat = "yyyy-MM-dd";

    /// <summary>Текст «YYYY-MM-DD» в дату с нулевой временной частью — домен хранит даты именно так.</summary>
    /// <param name="text">Текст даты в виде «YYYY-MM-DD».</param>
    /// <param name="fieldName">Имя поля для сообщения об ошибке.</param>
    /// <returns>Дата с нулевой временной частью; непригодный текст — ArgumentException с кодом 400.</returns>
    /// <exception cref="System.ArgumentException">Строка пуста или не разбирается как дата в формате <c>yyyy-MM-dd</c>.</exception>
    public static DateTime ParseDateText(string? text, string fieldName)
    {
        RequireText(text, fieldName);

        if (!DateTime.TryParseExact(text, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            throw new ArgumentException(
                "Поле «" + fieldName + "» должно быть датой в форме YYYY-MM-DD.",
                paramName: "DATE_INVALID");
        }

        return date.Date;
    }

    /// <summary>Текст «HH:mm» в время суток; секунд на проводе нет, поэтому они никогда не появляются.</summary>
    /// <param name="text">Текст времени суток в виде «HH:mm».</param>
    /// <param name="fieldName">Имя поля для сообщения об ошибке.</param>
    /// <returns>Время суток с нулевыми секундами; непригодный текст — ArgumentException с кодом 400.</returns>
    /// <exception cref="System.ArgumentException">Строка пуста или не разбирается как время дня в формате <c>HH:mm:ss</c>.</exception>
    public static TimeSpan ParseTimeOfDayText(string? text, string fieldName)
    {
        RequireText(text, fieldName);

        var parts = text!.Split(':');
        if (parts.Length != 2)
        {
            throw new ArgumentException(
                "Поле «" + fieldName + "» должно быть временем суток в форме HH:mm.",
                paramName: "TIME_INVALID");
        }

        var hours = ParseSmallIntegerOrMinusOne(parts[0]);
        var minutes = ParseSmallIntegerOrMinusOne(parts[1]);

        if (hours < 0 || hours > 23 || minutes < 0 || minutes > 59)
        {
            throw new ArgumentException(
                "Поле «" + fieldName + "» должно быть временем суток в форме HH:mm.",
                paramName: "TIME_INVALID");
        }

        return TimeSpan.FromHours(hours) + TimeSpan.FromMinutes(minutes);
    }

    /// <summary>Текстовое поле, которое эндпоинт обязан получить: пустой текст разрешён только там, где это говорит контракт.</summary>
    /// <param name="text">Полученный текст поля.</param>
    /// <param name="fieldName">Имя поля для сообщения об ошибке.</param>
    /// <returns>Тот же непустой текст; пустой — ArgumentException с кодом FIELD_MISSING.</returns>
    /// <exception cref="System.ArgumentException">Значение пустое или состоит только из пробелов.</exception>
    public static string RequireText(string? text, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException(
                "Поле «" + fieldName + "» обязательно.",
                paramName: "FIELD_MISSING");
        }

        return text!;
    }

    private static int ParseSmallIntegerOrMinusOne(string text)
    {
        return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : -1;
    }
}
