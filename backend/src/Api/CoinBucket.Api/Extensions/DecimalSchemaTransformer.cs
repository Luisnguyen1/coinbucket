using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace CoinBucket.Api.Extensions;

/// <summary>
/// Decimals use a custom JSON converter, which hides their type from the OpenAPI generator.
/// Declare them as JSON numbers so generated clients (frontend <c>npm run gen:api</c>) get <c>number</c>.
/// </summary>
internal sealed class DecimalSchemaTransformer : IOpenApiSchemaTransformer
{
    public Task TransformAsync(
        OpenApiSchema schema,
        OpenApiSchemaTransformerContext context,
        CancellationToken cancellationToken
    )
    {
        var type = context.JsonTypeInfo.Type;
        if (type == typeof(decimal))
        {
            schema.Type = JsonSchemaType.Number;
        }
        else if (type == typeof(decimal?))
        {
            schema.Type = JsonSchemaType.Number | JsonSchemaType.Null;
        }

        return Task.CompletedTask;
    }
}
