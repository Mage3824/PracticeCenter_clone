using System.Globalization;
using System.Text;

namespace WorkTime.Api.Contracts.Services;

// BR17: Excel из этапа 4 ещё не построен, поэтому экспорт отдаётся как CSV.
/// <summary>Месячная сводка как CSV: UTF-8 с BOM и разделитель «;», чтобы файл открывался в Excel на русской локали.</summary>
public static class MonthlyReportCsv
{
    /// <summary>Строит байты CSV из месячных сводок; сводок нет — файл остаётся пустым.</summary>
    /// <param name="reports">Месячные сводки в проводной форме.</param>
    /// <returns>Байты CSV в UTF-8 с BOM; при отсутствии сводок — пустой массив.</returns>
    public static byte[] Build(MonthlyReportWire[] reports)
    {
        var dayKeys = new List<string>();
        foreach (var report in reports)
        {
            foreach (var key in report.HoursByDay.Keys)
            {
                if (!dayKeys.Contains(key))
                {
                    dayKeys.Add(key);
                }
            }
        }

        dayKeys.Sort(StringComparer.Ordinal);

        var builder = new StringBuilder();
        builder.Append('\uFEFF');
        // Заголовки колонок — русские: файл читает человек, а не парсер (BR17).
        builder.Append("Сотрудник;").Append(string.Join(";", dayKeys)).Append(";Итого минут;Отсутствия");
        builder.Append("\r\n");

        foreach (var report in reports)
        {
            builder.Append(Escape(report.EmployeeName));

            foreach (var key in dayKeys)
            {
                var minutes = report.HoursByDay.TryGetValue(key, out var value) ? value : 0L;
                builder.Append(';').Append(minutes.ToString(CultureInfo.InvariantCulture));
            }

            builder.Append(';').Append(report.TotalMinutes.ToString(CultureInfo.InvariantCulture));
            builder.Append(';').Append(Escape(string.Join("|", report.AbsenceDays)));
            builder.Append("\r\n");
        }

        return Encoding.UTF8.GetBytes(builder.ToString());
    }

    private static string Escape(string text)
    {
        if (!text.Contains(';') && !text.Contains('"') && !text.Contains('\r') && !text.Contains('\n'))
        {
            return text;
        }

        return "\"" + text.Replace("\"", "\"\"") + "\"";
    }
}
