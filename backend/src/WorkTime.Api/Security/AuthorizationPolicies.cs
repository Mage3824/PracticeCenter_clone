// AdminOnly — только администратор (журнал событий, BR29), ManagerOrAdmin — руководитель или администратор (BR25/BR28), EmployeeOnly — любой аутентифицированный сотрудник.
// Политика = DenyAnonymousAuthorizationRequirement + RolesAuthorizationRequirement по ролям, которые TokenService кладёт в ClaimTypes.Role.
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;

namespace WorkTime.Api.Security;

/// <summary>Политики авторизации: DefaultPolicy и FallbackPolicy требуют аутентифицированного вызывающего; анонимными остаются только AllowAnonymous-эндпоинт и Swagger.</summary>
public static class WorkTimeAuthorizationPolicies
{
    /// <summary>Политика «только администратор».</summary>
    internal const string AdminOnly = "AdminOnly";
    /// <summary>Политика «руководитель или администратор».</summary>
    internal const string ManagerOrAdmin = "ManagerOrAdmin";
    /// <summary>Политика «только сотрудник».</summary>
    private const string EmployeeOnly = "EmployeeOnly";

    /// <summary>Объявляет DefaultPolicy, FallbackPolicy и три ролевые политики.</summary>
    /// <param name="options">Параметры авторизации, в которые добавляются политики.</param>
    /// <returns></returns>
    public static void Configure(Microsoft.AspNetCore.Authorization.AuthorizationOptions options)
    {
        options.DefaultPolicy = BuildAuthenticatedOnlyPolicy();
        options.FallbackPolicy = BuildAuthenticatedOnlyPolicy();

        options.AddPolicy(AdminOnly, BuildRolePolicy(new string[] { "Admin" }));
        options.AddPolicy(ManagerOrAdmin, BuildRolePolicy(new string[] { "Manager", "Admin" }));
        options.AddPolicy(EmployeeOnly, BuildRolePolicy(new string[] { "Employee" }));
    }

    // Любой аутентифицированный пользователь: токен обязан быть валидным, какая бы роль в нём ни лежала.
    private static AuthorizationPolicy BuildAuthenticatedOnlyPolicy()
    {
        return new AuthorizationPolicyBuilder()
            .AddRequirements(new DenyAnonymousAuthorizationRequirement())
            .Build();
    }

    // Политика допустимых ролей из одного RolesAuthorizationRequirement.
    private static AuthorizationPolicy BuildRolePolicy(IEnumerable<string> allowedRoles)
    {
        return new AuthorizationPolicyBuilder()
            .AddRequirements(
                new DenyAnonymousAuthorizationRequirement(),
                new RolesAuthorizationRequirement(allowedRoles))
            .Build();
    }
}
