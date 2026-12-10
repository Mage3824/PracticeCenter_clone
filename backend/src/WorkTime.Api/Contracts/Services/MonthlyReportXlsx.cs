using ClosedXML.Excel;

namespace WorkTime.Api.Contracts.Services;

// BR17/BR18: Excel построен на этапе 4 поверх той же сводки, что отдаёт CSV (MonthlyReportCsv),
// поэтому набор строк и порядок колонок дней совпадают с CSV.
/// <summary>Месячная сводка как XLSX (BR17, BR18): лист «Месячный отчёт», колонки дней по ключу «YYYY-MM-DD» в порядке StringComparer.Ordinal, «Всего» в часах и колонка «Отсутствия» по BR26.</summary>
/// <returns></returns>
public static class MonthlyReportXlsx
{
    /// <summary>Имя листа рабочей книги, которое видит человек в Excel.</summary>
    /// <returns>Строка «Месячный отчёт».</returns>
    public const string SheetName = "Месячный отчёт";

    /// <summary>Имя файла в заголовке Content-Disposition ответа экспорта.</summary>
    /// <returns>Имя файла «monthly-report.xlsx».</returns>
    public const string FileName = "monthly-report.xlsx";

    /// <summary>Медиа-тип XLSX, который отдаёт эндпоинт экспорта.</summary>
    /// <returns>Значение «application/vnd.openxmlformats-officedocument.spreadsheetml.sheet».</returns>
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    /// <summary>Формат часовых ячеек: ровно два знака после разделителя, даже когда дробная часть нулевая.</summary>
    private const string HoursFormat = "0.00";

    /// <summary>Строит байты XLSX из месячных сводок (BR17, BR18): единицы часовых колонок и «Всего» — часы, «Отсутствия» — даты через «|» (BR26).</summary>
    /// <param name="reports">Месячные сводки в проводной форме; минуты в целых числах.</param>
    /// <returns>Байты XLSX; сводок нет — рабочая книга с листом и одними заголовками, без строк данных.</returns>
    public static byte[] Build(MonthlyReportWire[] reports)
    {
        var dayKeys = CollectDayKeys(reports);

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(SheetName);

        // Заголовки колонок — русские: файл читает человек, а не парсер (BR17).
        sheet.Cell(1, 1).SetValue("Сотрудник");
        for (var index = 0; index < dayKeys.Count; index++)
        {
            sheet.Cell(1, index + 2).SetValue(dayKeys[index]);
        }

        sheet.Cell(1, dayKeys.Count + 2).SetValue("Всего");
        sheet.Cell(1, dayKeys.Count + 3).SetValue("Отсутствия");
        sheet.Row(1).Style.Font.Bold = true;

        var rowNumber = 2;
        foreach (var report in reports)
        {
            sheet.Cell(rowNumber, 1).SetValue(report.EmployeeName);

            for (var index = 0; index < dayKeys.Count; index++)
            {
                var minutes = report.HoursByDay.TryGetValue(dayKeys[index], out var value) ? value : 0L;
                WriteHours(sheet.Cell(rowNumber, index + 2), minutes);
            }

            WriteHours(sheet.Cell(rowNumber, dayKeys.Count + 2), report.TotalMinutes);
            sheet.Cell(rowNumber, dayKeys.Count + 3).SetValue(string.Join("|", report.AbsenceDays));
            rowNumber++;
        }

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);

        return stream.ToArray();
    }

    /// <summary>Записывает минуты как часы (минуты/60, округление AwayFromZero до двух знаков) с форматом «0.00».</summary>
    /// <param name="cell">Ячейка строки отчёта.</param>
    /// <param name="minutes">Целые минуты из проводной сводки.</param>
    private static void WriteHours(IXLCell cell, long minutes)
    {
        cell.SetValue(Math.Round(minutes / 60m, 2, MidpointRounding.AwayFromZero));
        cell.Style.NumberFormat.Format = HoursFormat;
    }

    /// <summary>Уникальные ключи дней всех сводок в порядке StringComparer.Ordinal — тот же порядок колонок, что у CSV.</summary>
    /// <param name="reports">Месячные сводки в проводной форме.</param>
    /// <returns>Ключи дней «YYYY-MM-DD» без повторений, отсортированные Ordinal.</returns>
    private static List<string> CollectDayKeys(MonthlyReportWire[] reports)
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

        return dayKeys;
    }
}
