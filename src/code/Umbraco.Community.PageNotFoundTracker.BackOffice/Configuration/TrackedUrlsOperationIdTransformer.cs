// Copyright (c) Dave Woestenborghs and contributors. Licensed under the MIT License. See LICENSE in the project root for license information.

using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Umbraco.Community.PageNotFoundTracker.BackOffice.Controllers;

namespace Umbraco.Community.PageNotFoundTracker.BackOffice.Configuration;

/// <summary>
/// Gives the package's operations stable OpenAPI operation IDs: the action method name (for example
/// <c>GetTrackedUrls</c>), so the generated client does not change when a route does. It runs after Umbraco's own
/// operation ID transformer, which derives the ID from the route, and overwrites it for the package's controllers only.
/// </summary>
internal sealed class TrackedUrlsOperationIdTransformer : IOpenApiOperationTransformer
{
    /// <inheritdoc />
    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(context);

        if (context.Description.ActionDescriptor is ControllerActionDescriptor descriptor
            && descriptor.ControllerTypeInfo.IsSubclassOf(typeof(TrackedUrlsControllerBase)))
        {
            operation.OperationId = descriptor.ActionName;
        }

        return Task.CompletedTask;
    }
}
