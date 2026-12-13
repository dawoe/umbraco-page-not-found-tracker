// Copyright (c) Dave Woestenborghs and contributors. Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Tests.Common.Testing;
using Umbraco.Extensions;

namespace Umbraco.Community.PageNotFoundTracker.Integration.Tests;

/// <summary>
/// Pins the problem: when another finder replaces the package's, 404s of pages are not recorded.
/// </summary>
[TestFixture]
[UmbracoTest(Database = UmbracoTestOptions.Database.NewSchemaPerTest, Boot = true)]
internal sealed class ForeignLastChanceFinderTests : PageNotFoundTestBase
{
    /// <inheritdoc />
    protected override void CustomTestSetup(IUmbracoBuilder builder)
    {
        base.CustomTestSetup(builder);
        builder.SetContentLastChanceFinder<ForeignLastChanceFinder>();
    }

    /// <summary>
    /// Tests that a missing page answers 404 through the other finder and is not recorded.
    /// </summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task Page_404_is_not_recorded_when_another_finder_replaced_the_package()
    {
        using var response = await this.GetAsync(MissingPath);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(body, Does.Contain(NotFoundPageTitle));
            Assert.That(this.Recorder.Occurrences, Is.Empty);
        });
    }

    /// <summary>
    /// Tests that a missing file is still recorded, because it goes through the package middleware.
    /// </summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task File_404_is_still_recorded()
    {
        using var response = await this.GetAsync("/missing.css");

        Assert.That(this.Recorder.Occurrences, Has.Count.EqualTo(1));
        Assert.That(this.Recorder.Occurrences[0].IsFile, Is.True);
    }
}
