using WorkTime.Application.Dto;

namespace WorkTime.Api.Contracts.Mapping;

/// <summary>Конвертеры строки диапазона отсутствий из прикладного слоя в проводную форму.</summary>
public static class AbsenceRangeWireConversion
{
    /// <summary>Строка диапазона отсутствий из прикладного слоя в проводную форму.</summary>
    /// <param name="row">Строка диапазона отсутствий из прикладного слоя.</param>
    /// <returns>Проводная форма той же строки.</returns>
    private static AbsenceRangeWire FromRow(AbsenceRangeRowDto row)
    {
        var wire = new AbsenceRangeWire();
        wire.EmployeeId = row.EmployeeId;
        wire.EmployeeName = row.EmployeeName;
        wire.Date = row.Date;
        wire.Reason = row.Reason;
        return wire;
    }

    /// <summary>Список строк диапазона отсутствий в массив проводных форм; порядок сохраняется.</summary>
    /// <param name="rows">Строки диапазона отсутствий.</param>
    /// <returns>Массив проводных форм в том же порядке.</returns>
    public static AbsenceRangeWire[] FromRows(IEnumerable<AbsenceRangeRowDto> rows)
    {
        var result = new List<AbsenceRangeWire>();

        foreach (var row in rows)
        {
            result.Add(FromRow(row));
        }

        return result.ToArray();
    }
}
