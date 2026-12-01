// Copyright (c) Dave Woestenborghs and contributors. Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Text.Json;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Routing;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;
using Umbraco.Community.PageNotFoundTracker.Core.Redirects;
using Umbraco.Community.PageNotFoundTracker.Core.Tracking;
using Umbraco.Extensions;

namespace Umbraco.Community.PageNotFoundTracker.Infrastructure.Redirects;

/// <summary>
/// The default <see cref="IRedirectProvider"/>: registers the redirect with Umbraco's <see cref="IRedirectUrlService"/>,
/// so it shows in Umbraco's own redirect management and is applied by Umbraco's redirect content finder.
/// </summary>
/// <remarks>
/// The payload is <c>{ "targetKey": "&lt;guid&gt;" }</c>, the key of a published content item. Umbraco has no setting that
/// switches off applying redirects (<c>WebRouting:DisableRedirectUrlTracking</c> only stops their automatic creation on
/// rename or move), so none is checked here. Query strings are not part of Umbraco's lookup, so rows with one are not handled.
/// </remarks>
internal sealed class UmbracoRedirectProvider : IRedirectProvider
{
    private const string TargetKeyProperty = "targetKey";
    private const string InvalidPayloadMessage = "A target page is required: the payload must be { \"targetKey\": \"<guid>\" }.";
    private const string TargetNotFoundMessage = "The target page does not exist or is not published.";
    private const string RegisterCancelledMessage = "Creating the redirect was cancelled by the site.";
    private const string RegisterFailedMessage = "The redirect could not be created.";
    private const string ReplaceFailedMessage = "The existing redirect for this URL could not be replaced.";

    private readonly IRedirectUrlService redirectUrlService;
    private readonly IDomainCache domainCache;
    private readonly IPublishedContentCache contentCache;
    private readonly ICoreScopeProvider scopeProvider;

    /// <summary>
    /// Initializes a new instance of the <see cref="UmbracoRedirectProvider"/> class.
    /// </summary>
    /// <param name="redirectUrlService">Umbraco's redirect URL service.</param>
    /// <param name="domainCache">The domain cache.</param>
    /// <param name="contentCache">The published content cache.</param>
    /// <param name="scopeProvider">The scope provider, so replacing a redirect is all or nothing.</param>
    public UmbracoRedirectProvider(
        IRedirectUrlService redirectUrlService,
        IDomainCache domainCache,
        IPublishedContentCache contentCache,
        ICoreScopeProvider scopeProvider)
    {
        this.redirectUrlService = redirectUrlService;
        this.domainCache = domainCache;
        this.contentCache = contentCache;
        this.scopeProvider = scopeProvider;
    }

    /// <inheritdoc />
    public bool CanHandle(TrackedUrl url) =>
        !url.IsFile && !url.Url.Contains('?', StringComparison.Ordinal);

    /// <inheritdoc />
    public async Task<RedirectResult> CreateAsync(TrackedUrl url, JsonElement? payload, CancellationToken cancellationToken)
    {
        if (!this.CanHandle(url))
        {
            return RedirectResult.Failure("This URL cannot be redirected: files and URLs with a query string are not supported.");
        }

        if (!TryReadTargetKey(payload, out var targetKey))
        {
            return RedirectResult.Failure(InvalidPayloadMessage);
        }

        var target = await this.contentCache.GetByIdAsync(targetKey, false);
        if (target is null)
        {
            return RedirectResult.Failure(TargetNotFoundMessage);
        }

        if (!string.IsNullOrWhiteSpace(url.Culture) && !target.IsInvariantOrHasCulture(url.Culture))
        {
            return RedirectResult.Failure($"The target page is not published in {url.Culture}.");
        }

        int? rootId = null;
        if (!string.IsNullOrEmpty(url.Domain))
        {
            var domain = this.FindDomain(url);
            if (domain is null)
            {
                return RedirectResult.Failure($"The domain '{url.Domain}' no longer exists in Umbraco, so the redirect cannot be created.");
            }

            if (domain.ContentId <= 0)
            {
                return RedirectResult.Failure($"The domain '{url.Domain}' has no root page, so the redirect cannot be created.");
            }

            rootId = domain.ContentId;
        }

        var route = RedirectRouteBuilder.Build(rootId, url.RelativePath);
        var culture = string.IsNullOrWhiteSpace(url.Culture) ? null : url.Culture.ToLowerInvariant();

        // The replace is all or nothing: the delete and the register share one scope, which completes only when the
        // register succeeds. A register cancelled by a notification handler rolls the delete back.
        using ICoreScope scope = this.scopeProvider.CreateCoreScope();

        // Replace an existing redirect for the same route and culture, so creating twice is safe.
        var existing = this.redirectUrlService.GetMostRecentRedirectUrl(route, culture);
        if (existing is not null
            && string.Equals(existing.Url, route, StringComparison.Ordinal)
            && string.Equals(NullIfEmpty(existing.Culture), culture, StringComparison.OrdinalIgnoreCase))
        {
            // Delete by key: Delete(IRedirectUrl) failed in Umbraco 17.8 (int id cast to a Guid).
            // A redirect that is already gone (NotFound) needs no replacing.
            RedirectUrlOperationStatus deleted = this.redirectUrlService.DeleteWithStatus(existing.Key);
            if (deleted is not RedirectUrlOperationStatus.Success and not RedirectUrlOperationStatus.NotFound)
            {
                return RedirectResult.Failure(ReplaceFailedMessage);
            }
        }

        Attempt<IRedirectUrl?, RedirectUrlOperationStatus> registered = this.redirectUrlService.RegisterWithStatus(route, targetKey, culture);
        if (!registered.Success)
        {
            return RedirectResult.Failure(registered.Status == RedirectUrlOperationStatus.CancelledByNotification
                ? RegisterCancelledMessage
                : RegisterFailedMessage);
        }

        scope.Complete();
        return RedirectResult.Success();
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrEmpty(value) ? null : value;

    private static string Normalize(string name) => name.Trim().TrimEnd('/').ToLowerInvariant();

    private static bool TryReadTargetKey(JsonElement? payload, out Guid key)
    {
        key = Guid.Empty;
        if (payload is not { ValueKind: JsonValueKind.Object } element
            || !element.TryGetProperty(TargetKeyProperty, out var value)
            || value.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        return Guid.TryParse(value.GetString(), out key) && key != Guid.Empty;
    }

    private Domain? FindDomain(TrackedUrl url)
    {
        var name = Normalize(url.Domain);
        var matches = this.domainCache.GetAll(false)
            .Where(d => Normalize(d.Name) == name)
            .ToList();

        if (matches.Count <= 1)
        {
            return matches.FirstOrDefault();
        }

        // Several domains share the name: only the one with the record's culture is meant; none matching is no match.
        return matches.FirstOrDefault(d => string.Equals(d.Culture, url.Culture, StringComparison.OrdinalIgnoreCase));
    }
}
