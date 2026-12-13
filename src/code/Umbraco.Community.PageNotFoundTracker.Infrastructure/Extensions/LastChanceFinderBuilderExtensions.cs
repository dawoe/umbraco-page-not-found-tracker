// Copyright (c) Dave Woestenborghs and contributors. Licensed under the MIT License. See LICENSE in the project root for license information.

using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Community.PageNotFoundTracker.Infrastructure.NotFound;
using Umbraco.Extensions;

// The namespace deliberately matches UsePageNotFoundTracker(), so a site needs one using for both.
namespace Umbraco.Community.PageNotFoundTracker.Extensions;

/// <summary>
/// Extension methods on <see cref="IUmbracoBuilder"/> for the package's last-chance content finder.
/// </summary>
public static class LastChanceFinderBuilderExtensions
{
    /// <summary>
    /// Registers the package's last-chance finder as Umbraco's last-chance content finder, replacing whatever finder is
    /// registered at that moment.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Umbraco has one last-chance finder, so the last composer that sets one wins. When another package or the site
    /// replaced the package's finder, 404s of pages are no longer recorded (404s of files still are). Call this from a
    /// composer ordered after the one that replaced it, for example with
    /// <c>[ComposeAfter(typeof(PageNotFoundTrackerComposer))]</c> plus an <c>[ComposeAfter]</c> on the other composer.
    /// </para>
    /// <para>
    /// The package's finder does not call the finder it replaces. When no 404 page resolves, it falls back to
    /// Umbraco's configured 404 (<c>ContentFinderByConfigured404</c>).
    /// </para>
    /// </remarks>
    /// <param name="builder">The Umbraco builder.</param>
    /// <returns>The builder, for chaining.</returns>
    public static IUmbracoBuilder SetPageNotFoundTrackerLastChanceFinder(this IUmbracoBuilder builder)
    {
        builder.SetContentLastChanceFinder<PageNotFoundLastChanceFinder>();
        return builder;
    }
}
