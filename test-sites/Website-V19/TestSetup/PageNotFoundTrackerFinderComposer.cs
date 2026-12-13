// Test-site composer. Not part of the Umbraco.Community.PageNotFoundTracker package.
//
// The class between the docs markers is quoted verbatim by the public documentation: change both together.
using Clean.Core.Composing;
using Umbraco.Cms.Core.Composing;
using Umbraco.Community.PageNotFoundTracker.Extensions;

namespace Website_V19.TestSetup;

// docs:begin finder-composer
/// <summary>
/// Restores the Page Not Found Tracker's last-chance finder after Clean has registered its own.
/// </summary>
/// <remarks>
/// Clean 19 registers its own last-chance finder (an error page finder). Umbraco has one last-chance finder and the
/// last composer that sets one wins, so without this composer 404s of pages are not recorded (404s of files still are).
/// Running after Clean's composer puts the package's finder back.
/// </remarks>
[ComposeAfter(typeof(CleanCoreComposer))]
public sealed class PageNotFoundTrackerFinderComposer : IComposer
{
    /// <inheritdoc />
    public void Compose(IUmbracoBuilder builder) => builder.SetPageNotFoundTrackerLastChanceFinder();
}

// docs:end finder-composer
