// Copyright (c) Dave Woestenborghs and contributors. Licensed under the MIT License. See LICENSE in the project root for license information.

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Umbraco.Community.PageNotFoundTracker.BackOffice.Configuration;

/// <summary>
/// Describes a <see cref="FileResult"/> response (the CSV export) as an inline binary string instead of the server type's
/// properties, so a generated client reads the response as a file. Umbraco 18 and 19 apply the same fix to their own
/// document only (their transformer is internal).
/// </summary>
internal sealed class FileResultSchemaTransformer : IOpenApiSchemaTransformer
{
    private const string SchemaIdMetadataKey = "x-schema-id";

    /// <inheritdoc />
    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(context);

        if (!typeof(FileResult).IsAssignableFrom(context.JsonTypeInfo.Type))
        {
            return Task.CompletedTask;
        }

        schema.Properties?.Clear();
        schema.Required?.Clear();
        schema.Metadata?.Remove(SchemaIdMetadataKey);
        schema.Type = JsonSchemaType.String;
        schema.Format = "binary";
        return Task.CompletedTask;
    }
}
