using Admissions.Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Admissions.Api.Swagger;

/// <summary>
/// Автоматически добавляет корректные схемы ошибок ApiErrorResponse (400/401/403/500) в Swagger UI.
/// </summary>
public class StandardErrorResponsesOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var schema = context.SchemaGenerator.GenerateSchema(typeof(ApiErrorResponse), context.SchemaRepository);
        var hasAuthorize = context.MethodInfo.GetCustomAttributes(true).OfType<AuthorizeAttribute>().Any()
            || (context.MethodInfo.DeclaringType?.GetCustomAttributes(true).OfType<AuthorizeAttribute>().Any() ?? false);
        var hasAllowAnonymous = context.MethodInfo.GetCustomAttributes(true).OfType<AllowAnonymousAttribute>().Any();

        if (hasAuthorize && !hasAllowAnonymous)
        {
            EnsureResponse(operation, "401", "Не авторизован — отсутствует или просрочен JWT-токен.", schema);
            EnsureResponse(operation, "403", "Доступ запрещён — недостаточно прав (требуется соответствующая роль).", schema);
        }

        if (operation.RequestBody != null || operation.Parameters.Count > 0)
        {
            EnsureResponse(operation, "400", "Некорректные входные данные или ошибка валидации.", schema);
        }

        EnsureResponse(operation, "500", "Внутренняя ошибка сервера.", schema);
    }

    private static void EnsureResponse(OpenApiOperation operation, string statusCode, string description, OpenApiSchema schema)
    {
        if (operation.Responses.ContainsKey(statusCode))
            return;

        operation.Responses[statusCode] = new OpenApiResponse
        {
            Description = description,
            Content = new Dictionary<string, OpenApiMediaType>
            {
                ["application/json"] = new OpenApiMediaType { Schema = schema }
            }
        };
    }
}
