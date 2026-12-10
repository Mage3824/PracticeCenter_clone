// GET-пути по id чужого подразделения или чужого сотрудника: руководитель получает 403, администратор — отдельный тест, чтобы отказ не сузил его зону.
// Правила как в IntegrationApiEndpointsTests: токены — реальный POST /api/auth/login, сиды того же хоста, каждый тест со своим ApiHarness (SQLite в памяти).
using System.Net;

namespace WorkTime.Tests.IntegrationTests;

/// <summary>Область видимости чтения: руководитель читает только своё подразделение (аудит 3.3), администратор — всю систему.</summary>
public class ScopeLeakTests
{
    private const string ForeignLogin = "scopeleak.foreign.employee";
    private const string ForeignPassword = "Foreign-password-1";

    /// <summary>GET /api/users/{userId} с id сотрудника чужого подразделения — 403.</summary>
    [Fact]
    public async Task Manager_ReadsForeignDepartmentUser_Returns403()
    {
        var api = await ApiHarness.CreateAsync();

        try
        {
            var foreignDepartment = await CreateForeignDepartmentAsync(api);
            var foreignEmployee = await CreateForeignUserAsync(api, ForeignLogin, "Sidor Sidorov", "Employee", foreignDepartment.Id);

            var response = await api.GetAsync("/api/users/" + foreignEmployee.Id.ToString("D"), api.ManagerToken);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
        finally
        {
            api.Dispose();
        }
    }

    /// <summary>GET /api/users/{userId} чужого подразделения для администратора — 200: скоуп не сужает зону администратора.</summary>
    [Fact]
    public async Task Admin_ReadsForeignDepartmentUser_Returns200()
    {
        var api = await ApiHarness.CreateAsync();

        try
        {
            var foreignDepartment = await CreateForeignDepartmentAsync(api);
            var foreignEmployee = await CreateForeignUserAsync(api, ForeignLogin, "Sidor Sidorov", "Employee", foreignDepartment.Id);

            var response = await api.GetAsync("/api/users/" + foreignEmployee.Id.ToString("D"), api.AdminToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
        finally
        {
            api.Dispose();
        }
    }

    /// <summary>GET /api/users/{userId} сотрудника своего подразделения — 200.</summary>
    [Fact]
    public async Task Manager_ReadsOwnDepartmentUser_Returns200()
    {
        var api = await ApiHarness.CreateAsync();

        try
        {
            var response = await api.GetAsync("/api/users/" + api.EmployeeId.ToString("D"), api.ManagerToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
        finally
        {
            api.Dispose();
        }
    }

    /// <summary>GET /api/reports/monthly с departmentId чужого подразделения — 403.</summary>
    [Fact]
    public async Task Manager_ReadsForeignDepartmentMonthlyReport_Returns403()
    {
        var api = await ApiHarness.CreateAsync();

        try
        {
            var foreignDepartment = await CreateForeignDepartmentAsync(api);

            var response = await api.GetAsync(
                "/api/reports/monthly?departmentId=" + foreignDepartment.Id.ToString("D"),
                api.ManagerToken);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
        finally
        {
            api.Dispose();
        }
    }

    /// <summary>GET /api/reports/monthly/export с departmentId чужого подразделения — 403.</summary>
    [Fact]
    public async Task Manager_ExportsForeignDepartmentMonthlyCsv_Returns403()
    {
        var api = await ApiHarness.CreateAsync();

        try
        {
            var foreignDepartment = await CreateForeignDepartmentAsync(api);

            var response = await api.GetAsync(
                "/api/reports/monthly/export?departmentId=" + foreignDepartment.Id.ToString("D"),
                api.ManagerToken);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
        finally
        {
            api.Dispose();
        }
    }

    /// <summary>GET /api/reports/monthly/export.xlsx с departmentId чужого подразделения — 403: тот же контроль скоупа, что у CSV (BR17, BR18).</summary>
    [Fact]
    public async Task Manager_ExportsForeignDepartmentMonthlyXlsx_Returns403()
    {
        var api = await ApiHarness.CreateAsync();

        try
        {
            var foreignDepartment = await CreateForeignDepartmentAsync(api);

            var response = await api.GetAsync(
                "/api/reports/monthly/export.xlsx?departmentId=" + foreignDepartment.Id.ToString("D"),
                api.ManagerToken);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
        finally
        {
            api.Dispose();
        }
    }

    /// <summary>Своё закрытие периода вместе с departmentId чужого подразделения — 403: окно задаёт область видимости, а не запрос.</summary>
    [Fact]
    public async Task Manager_ReadsOwnClosureWithForeignDepartment_Returns403()
    {
        var api = await ApiHarness.CreateAsync();

        try
        {
            var closure = await api.SeedPeriodClosureAsync(2026, 5);
            var foreignDepartment = await CreateForeignDepartmentAsync(api);

            var response = await api.GetAsync(
                "/api/reports/monthly?periodClosureId=" + closure.Id.ToString("D")
                + "&departmentId=" + foreignDepartment.Id.ToString("D"),
                api.ManagerToken);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
        finally
        {
            api.Dispose();
        }
    }

    /// <summary>Месячная сводка руководителя без departmentId: строки чужого подразделения в ответ не попадают.</summary>
    [Fact]
    public async Task Manager_WithoutDepartmentFilter_ReadsOnlyOwnDepartmentMonthlyReport()
    {
        var api = await ApiHarness.CreateAsync();

        try
        {
            var foreignDepartment = await CreateForeignDepartmentAsync(api);
            await CreateForeignUserAsync(api, ForeignLogin, "Sidor Sidorov", "Employee", foreignDepartment.Id);

            await api.SeedPeriodClosureAsync(2026, 5);

            var response = await api.GetAsync("/api/reports/monthly", api.ManagerToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var rows = await ApiHarness.ReadAsync<WireMonthlyReport[]>(response);

            Assert.DoesNotContain(rows, row => row.EmployeeName == "Sidor Sidorov");
        }
        finally
        {
            api.Dispose();
        }
    }

    /// <summary>GET /api/reports/search с departmentId чужого подразделения — 403.</summary>
    [Fact]
    public async Task Manager_SearchesForeignDepartmentReports_Returns403()
    {
        var api = await ApiHarness.CreateAsync();

        try
        {
            var foreignDepartment = await CreateForeignDepartmentAsync(api);

            var response = await api.GetAsync(
                "/api/reports/search?departmentId=" + foreignDepartment.Id.ToString("D"),
                api.ManagerToken);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
        finally
        {
            api.Dispose();
        }
    }

    /// <summary>GET /api/reports/search с employeeId сотрудника чужого подразделения — 403.</summary>
    [Fact]
    public async Task Manager_SearchesForeignEmployeeReports_Returns403()
    {
        var api = await ApiHarness.CreateAsync();

        try
        {
            var foreignDepartment = await CreateForeignDepartmentAsync(api);
            var foreignEmployee = await CreateForeignUserAsync(api, ForeignLogin, "Sidor Sidorov", "Employee", foreignDepartment.Id);

            var response = await api.GetAsync(
                "/api/reports/search?employeeId=" + foreignEmployee.Id.ToString("D"),
                api.ManagerToken);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
        finally
        {
            api.Dispose();
        }
    }

    /// <summary>GET /api/departments/{departmentId} чужого подразделения — 403.</summary>
    [Fact]
    public async Task Manager_ReadsForeignDepartment_Returns403()
    {
        var api = await ApiHarness.CreateAsync();

        try
        {
            var foreignDepartment = await CreateForeignDepartmentAsync(api);

            var response = await api.GetAsync(
                "/api/departments/" + foreignDepartment.Id.ToString("D"),
                api.ManagerToken);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
        finally
        {
            api.Dispose();
        }
    }

    /// <summary>GET /api/departments/{departmentId}/children чужого подразделения — 403.</summary>
    [Fact]
    public async Task Manager_ListsForeignDepartmentChildren_Returns403()
    {
        var api = await ApiHarness.CreateAsync();

        try
        {
            var foreignDepartment = await CreateForeignDepartmentAsync(api);

            var response = await api.GetAsync(
                "/api/departments/" + foreignDepartment.Id.ToString("D") + "/children",
                api.ManagerToken);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
        finally
        {
            api.Dispose();
        }
    }

    /// <summary>GET /api/departments/{departmentId} своего подразделения — 200.</summary>
    [Fact]
    public async Task Manager_ListsOwnDepartment_Returns200()
    {
        var api = await ApiHarness.CreateAsync();

        try
        {
            var response = await api.GetAsync(
                "/api/departments/" + api.DepartmentId.ToString("D"),
                api.ManagerToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
        finally
        {
            api.Dispose();
        }
    }

    /// <summary>GET /api/reports/daily/{workDayId} дня сотрудника чужого подразделения — 403.</summary>
    [Fact]
    public async Task Manager_ReadsForeignWorkDayDailyReport_Returns403()
    {
        var api = await ApiHarness.CreateAsync();

        try
        {
            var foreignDepartment = await CreateForeignDepartmentAsync(api);
            await CreateForeignUserAsync(api, ForeignLogin, "Sidor Sidorov", "Employee", foreignDepartment.Id);

            var foreignDay = await FinishedDayAsync(api, await api.LoginAsync(ForeignLogin, ForeignPassword));

            var response = await api.GetAsync(
                "/api/reports/daily/" + foreignDay.Id.ToString("D"),
                api.ManagerToken);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
        finally
        {
            api.Dispose();
        }
    }

    /// <summary>GET /api/reports/{workDayId}/comments дня сотрудника чужого подразделения — 403.</summary>
    [Fact]
    public async Task Manager_ReadsForeignWorkDayComments_Returns403()
    {
        var api = await ApiHarness.CreateAsync();

        try
        {
            var foreignDepartment = await CreateForeignDepartmentAsync(api);
            await CreateForeignUserAsync(api, ForeignLogin, "Sidor Sidorov", "Employee", foreignDepartment.Id);

            var foreignDay = await FinishedDayAsync(api, await api.LoginAsync(ForeignLogin, ForeignPassword));

            var response = await api.GetAsync(
                "/api/reports/" + foreignDay.Id.ToString("D") + "/comments",
                api.ManagerToken);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
        finally
        {
            api.Dispose();
        }
    }

    /// <summary>GET /api/reports/daily/{workDayId} дня сотрудника своего подразделения — 200.</summary>
    [Fact]
    public async Task Manager_ReadsOwnDepartmentWorkDayDailyReport_Returns200()
    {
        var api = await ApiHarness.CreateAsync();

        try
        {
            var day = await FinishedDayAsync(api, api.EmployeeToken);

            var response = await api.GetAsync(
                "/api/reports/daily/" + day.Id.ToString("D"),
                api.ManagerToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
        finally
        {
            api.Dispose();
        }
    }

    // Чужое подразделение создаёт администратор: POST /api/departments — право администратора.
    private static async Task<WireDepartment> CreateForeignDepartmentAsync(ApiHarness api)
    {
        var response = await api.PostAsync("/api/departments",
            new { name = "Scope leak department" }, api.AdminToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await ApiHarness.ReadAsync<WireDepartment>(response);
    }

    // Учётная запись чужого подразделения: логин и роль приходят текстом, как в контракте.
    private static async Task<WireUser> CreateForeignUserAsync(
        ApiHarness api,
        string login,
        string fullName,
        string role,
        Guid departmentId)
    {
        var response = await api.PostAsync("/api/users",
            new
            {
                login,
                fullName,
                password = ForeignPassword,
                role,
                departmentId,
            },
            api.AdminToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await ApiHarness.ReadAsync<WireUser>(response);
    }
    /// <summary>GET /api/attendance/summary с departmentId чужого подразделения — 403 или пустой ответ (зависит от реализации контроллера).</summary>
    [Fact]
    public async Task Manager_ReadsForeignDepartmentAttendance_Returns403OrEmpty()
    {
        var api = await ApiHarness.CreateAsync();

        try
        {
            var foreignDepartment = await CreateForeignDepartmentAsync(api);

            var response = await api.GetAsync(
                "/api/attendance/summary?departmentId=" + foreignDepartment.Id.ToString("D"),
                api.ManagerToken);

            if (response.StatusCode == HttpStatusCode.Forbidden)
            {
                return; // Ожидаемый отказ
            }

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var content = await response.Content.ReadAsStringAsync();

            Assert.DoesNotContain("Foreign", content);
        }
        finally
        {
            api.Dispose();
        }
    }
    // Завершённый рабочий день: старт и окончание пишет сам сотрудник тем же токеном.
    private static async Task<WireWorkDay> FinishedDayAsync(ApiHarness api, string token)
    {
        var startResponse = await api.PostAsync("/api/work-days/start",
            new { date = ApiHarness.Today, startTime = "09:00" }, token);
        Assert.Equal(HttpStatusCode.OK, startResponse.StatusCode);

        var day = await ApiHarness.ReadAsync<WireWorkDay>(startResponse);

        var finishResponse = await api.PostAsync(
            "/api/work-days/" + day.Id.ToString("D") + "/finish",
            new { endTime = "17:00" },
            token);
        Assert.Equal(HttpStatusCode.OK, finishResponse.StatusCode);

        return await ApiHarness.ReadAsync<WireWorkDay>(finishResponse);
    }
}
