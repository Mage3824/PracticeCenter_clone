// Защитный тест контракта Swagger (аудит 9, пункт 6): для фронта контракт — пара «HTTP-метод + путь»,
// потому что Swashbuckle.AspNetCore 11.0.1 operationId не выдаёт; смена маршрутов роняет тест до коммита.
using System.Text.Json;

namespace WorkTime.Tests.IntegrationTests;

/// <summary>Контракт Swagger: фиксированный набор эндпоинтов и operationId эталонного снимка.</summary>
public class SwaggerContractTests
{
    // Эталон: 39 операций (снимок снят из репозитория Git до переименования Try…-действий,
    // .dsh-switchman/swagger-baseline.json). Формат записи — «МЕТОД путь».
    private static readonly string[] FixedEndpoints = new[]
    {
        "GET /api/absences",
        "GET /api/absences/{employeeId}",
        "POST /api/absences/{employeeId}",
        "PUT /api/absences/{employeeId}",
        "GET /api/attendance/summary",
        "GET /api/audit-logs",
        "POST /api/auth/login",
        "POST /api/breaks/{breakId}/finish",
        "GET /api/departments",
        "POST /api/departments",
        "DELETE /api/departments/{departmentId}",
        "GET /api/departments/{departmentId}",
        "PUT /api/departments/{departmentId}",
        "GET /api/departments/{departmentId}/children",
        "POST /api/period-closures/{periodClosureId}/close",
        "POST /api/period-closures/{periodClosureId}/reopen",
        "POST /api/reports/{workDayId}",
        "GET /api/reports/{workDayId}/comments",
        "POST /api/reports/{workDayId}/comments",
        "GET /api/reports/daily/{workDayId}",
        "GET /api/reports/monthly",
        "GET /api/reports/monthly/export",
        "GET /api/reports/monthly/export.xlsx",
        "GET /api/reports/search",
        "GET /api/users",
        "POST /api/users",
        "DELETE /api/users/{userId}",
        "GET /api/users/{userId}",
        "PUT /api/users/{userId}",
        "POST /api/users/{userId}/deactivate",
        "POST /api/users/{userId}/unlock",
        "GET /api/work-days/{employeeId}/can-start",
        "POST /api/work-days/{workDayId}/auto-finish",
        "GET /api/work-days/{workDayId}/breaks",
        "POST /api/work-days/{workDayId}/breaks/start",
        "POST /api/work-days/{workDayId}/finish",
        "GET /api/work-days/current",
        "GET /api/work-days/history",
        "POST /api/work-days/start",
    };

    // В эталонном снимке operationId отсутствуют. Если генератор начнёт их выдавать, список нужно
    // зафиксировать здесь осознанно, а не молча принять новые имена.
    private static readonly string[] FixedOperationIds = Array.Empty<string>();

    // Эталон свойств AbsenceRangeWire (аудит 3.4): лишнее поле — утечка на провод, удалённое —
    // поломка фронта; оба случая роняют этот тест до коммита.
    private static readonly string[] AbsenceRangeWireProperties = new[]
    {
        "employeeId",
        "employeeName",
        "date",
        "reason",
    };

    [Fact]
    public async Task SwaggerDocument_Matches_Fixed_OperationId_And_Endpoint_Contract()
    {
        using var harness = await ApiHarness.CreateAsync();

        var response = await harness.GetAsync("/swagger/v1/swagger.json");
        response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);

        var endpoints = new List<string>();
        var operationIds = new List<string>();

        var paths = doc.RootElement.GetProperty("paths");
        foreach (var path in paths.EnumerateObject())
        {
            foreach (var operation in path.Value.EnumerateObject())
            {
                endpoints.Add($"{operation.Name.ToUpperInvariant()} {path.Name}");

                if (operation.Value.ValueKind == JsonValueKind.Object
                    && operation.Value.TryGetProperty("operationId", out var id))
                {
                    operationIds.Add(id.GetString() ?? string.Empty);
                }
            }
        }

        Assert.Equal(
            FixedEndpoints.OrderBy(x => x, StringComparer.Ordinal),
            endpoints.OrderBy(x => x, StringComparer.Ordinal));

        Assert.Equal(
            FixedOperationIds.OrderBy(x => x, StringComparer.Ordinal),
            operationIds.OrderBy(x => x, StringComparer.Ordinal));
    }

    [Fact]
    public async Task SwaggerDocument_AbsenceRangeWire_HasExactly_Contract_Properties()
    {
        using var harness = await ApiHarness.CreateAsync();

        var response = await harness.GetAsync("/swagger/v1/swagger.json");
        response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);

        var schemas = doc.RootElement.GetProperty("components").GetProperty("schemas");

        Assert.True(schemas.TryGetProperty("AbsenceRangeWire", out var schema),
            "в components.schemas должен быть определён AbsenceRangeWire");
        Assert.True(schema.TryGetProperty("properties", out var properties),
            "AbsenceRangeWire должен отдавать свои свойства");

        var names = properties.EnumerateObject().Select(property => property.Name).ToList();

        Assert.Equal(
            AbsenceRangeWireProperties.OrderBy(x => x, StringComparer.Ordinal),
            names.OrderBy(x => x, StringComparer.Ordinal));
    }
}
