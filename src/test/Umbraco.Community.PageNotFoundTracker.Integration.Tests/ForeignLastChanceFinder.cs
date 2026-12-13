// Copyright (c) Dave Woestenborghs and contributors. Licensed under the MIT License. See LICENSE in the project root for license information.

using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Routing;
using Umbraco.Cms.Core.Services.Navigation;

namespace Umbraco.Community.PageNotFoundTracker.Integration.Tests;

/// <summary>
/// Imitates another package's last-chance finder (such as the Clean starter kit's): it sets the published 404 page
/// (a child of the first root of the document type <see cref="NotFoundAlias"/>) as the response and records nothing.
/// </summary>
internal sealed class ForeignLastChanceFinder : IContentLastChanceFinder
{
    private const string NotFoundAlias = "notFoundPage";

    private readonly IDocumentNavigationQueryService navigation;
    private readonly IPublishedContentCache contentCache;

    /// <summary>
    /// Initializes a new instance of the <see cref="ForeignLastChanceFinder"/> class.
    /// </summary>
    /// <param name="navigation">The document navigation query service.</param>
    /// <param name="contentCache">The published content cache.</param>
    public ForeignLastChanceFinder(IDocumentNavigationQueryService navigation, IPublishedContentCache contentCache)
    {
        this.navigation = navigation;
        this.contentCache = contentCache;
    }

    /// <inheritdoc />
    public async Task<bool> TryFindContent(IPublishedRequestBuilder request)
    {
        if (!this.navigation.TryGetRootKeys(out var roots)
            || !this.navigation.TryGetChildrenKeysOfType(roots.First(), NotFoundAlias, out var children))
        {
            return false;
        }

        IPublishedContent? page = await this.contentCache.GetByIdAsync(children.First(), false);
        if (page is null)
        {
            return false;
        }

        request.SetPublishedContent(page);
        request.SetIs404();
        return true;
    }
}
