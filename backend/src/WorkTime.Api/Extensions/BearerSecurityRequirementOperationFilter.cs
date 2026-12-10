using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace WorkTime.Api.Extensions;

/// <summary>
/// Фильтр операций описания API: добавляет требование безопасности Bearer всем эндпоинтам кроме
/// AllowAnonymous; эндпоинт без атрибута закрыт политикой доступа по умолчанию и описывается как защищённый.
/// </summary>
public class BearerSecurityRequirementOperationFilter : IOperationFilter
{
    /// <summary>
    /// Добавляет требование безопасности Bearer к описанию операции, если эндпоинт не разрешён анонимно.
    /// </summary>
    /// <param name="operation">Описание операции, к которой добавляется требование безопасности.</param>
    /// <param name="context">Контекст фильтра: описание эндпоинта и документ описания API.</param>
    /// <returns></returns>
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var metadata = context.ApiDescription.ActionDescriptor.EndpointMetadata;

        if (metadata == null || metadata.Any(item => item is IAllowAnonymous))
        {
            return;
        }

        // Swashbuckle 11 / Microsoft.OpenApi 3.x: схема задаётся не через OpenApiReference, а ссылкой
        // OpenApiSecuritySchemeReference("Bearer", context.Document) — сериализация прежняя.
        var scheme = new OpenApiSecuritySchemeReference("Bearer", context.Document);

        operation.Security = new List<OpenApiSecurityRequirement>
        {
            new OpenApiSecurityRequirement { [scheme] = new List<string>() },
        };
    }
}
