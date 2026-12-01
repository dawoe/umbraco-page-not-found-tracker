// Copyright (c) Dave Woestenborghs and contributors. Licensed under the MIT License. See LICENSE in the project root for license information.

using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OpenIddict.Validation.AspNetCore;
using Umbraco.Cms.Api.Common.OpenApi;
using Umbraco.Cms.Api.Management.OpenApi;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Community.PageNotFoundTracker.BackOffice.Configuration;
using Umbraco.Community.PageNotFoundTracker.BackOffice.Security;

namespace Umbraco.Community.PageNotFoundTracker.BackOffice.Extensions;

/// <summary>
/// Registers the Page Not Found Tracker Management API.
/// </summary>
internal static class UmbracoBuilderExtensions
{
    /// <summary>
    /// Adds the OpenAPI document, the stable operation IDs and the dashboard access policy. Safe to call more than once.
    /// </summary>
    /// <param name="builder">The Umbraco builder.</param>
    /// <returns>The builder.</returns>
    public static IUmbracoBuilder AddPageNotFoundTrackerManagementApi(this IUmbracoBuilder builder)
    {
        // AddBackOfficeOpenApiDocument registers the document each time it is called, so guard it with a marker.
        if (!builder.Services.Any(s => s.ServiceType == typeof(ManagementApiMarker)))
        {
            builder.Services.AddSingleton<ManagementApiMarker>();
            builder.AddBackOfficeOpenApiDocument(
                Constants.ApiName,
                document => document
                    .WithTitle("Page Not Found Tracker Management API")
                    .WithBackOfficeAuthentication()
                    .WithJsonOptions(Umbraco.Cms.Core.Constants.JsonOptionsNames.BackOffice)
                    .ConfigureOpenApiOptions(options =>
                    {
                        options.AddDocumentTransformer((openApiDocument, _, _) =>
                        {
                            openApiDocument.Info.Version = "1.0";
                            openApiDocument.Info.Description = "The tracked 404 URLs for the Page Not Found Tracker dashboard.";
                            return Task.CompletedTask;
                        });

                        // Runs after Umbraco's operation ID transformer, so the action names win.
                        options.AddOperationTransformer<TrackedUrlsOperationIdTransformer>();

                        // The CSV export is a file, not the FileResult type's properties.
                        options.AddSchemaTransformer<FileResultSchemaTransformer>();
                    }));
        }

        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IAuthorizationHandler, DashboardAccessHandler>());
        builder.Services.AddAuthorization(options => options.AddPolicy(Constants.DashboardAccessPolicy, policy =>
        {
            // The backoffice token scheme, as Umbraco's own Management API policies use.
            policy.AuthenticationSchemes.Add(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme);
            policy.Requirements.Add(new DashboardAccessRequirement());
        }));

        return builder;
    }

    /// <summary>
    /// Marks that the package's OpenAPI document is registered.
    /// </summary>
    private sealed class ManagementApiMarker
    {
    }
}
