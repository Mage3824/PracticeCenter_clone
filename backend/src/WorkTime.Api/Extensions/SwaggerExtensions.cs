using Microsoft.OpenApi;

namespace WorkTime.Api.Extensions;

/// <summary>Генерация описания OpenAPI: документ v1, схема Bearer, фильтр требования по эндпоинтам.</summary>
public static class SwaggerExtensions
{
    /// <summary>Регистрирует Swagger Gen: документ v1, схему Bearer и фильтр, проставляющий требование только защищённым эндпоинтам.</summary>
    /// <param name="builder">Строящееся приложение.</param>
    /// <returns>Коллекция служб Swagger с документом v1 и Bearer-описанием.</returns>
    public static IServiceCollection AddWorkTimeSwagger(this WebApplicationBuilder builder)
    {
        builder.Services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "WorkTime API",
                Version = "v1",
                Description = "Контракт api-contracts.md (этап 2): DTO, личность JWT, ошибки бизнес-правил."
            });

            // Файл XML-документации генерирует сборка (GenerateDocumentationFile) и ищется рядом
            // с исполняемым Assembly; если его нет, Swagger остаётся без комментариев и не падает.
            var xmlDocPath = Path.Combine(AppContext.BaseDirectory, typeof(Program).Assembly.GetName().Name + ".xml");
            if (File.Exists(xmlDocPath))
            {
                options.IncludeXmlComments(xmlDocPath);
            }

            options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Name = "Authorization",
                Description = "Заголовок Authorization JWT по схеме Bearer: Authorization: Bearer <accessToken>"
            });

            // Кнопка Authorize работает, а /api/auth/login и документ Swagger остаются анонимными.
            options.OperationFilter<BearerSecurityRequirementOperationFilter>();
        });

        return builder.Services;
    }
}
