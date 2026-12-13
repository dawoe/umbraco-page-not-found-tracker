// Copyright (c) Dave Woestenborghs and contributors. Licensed under the MIT License. See LICENSE in the project root for license information.

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Routing;
using Umbraco.Community.PageNotFoundTracker.Infrastructure.Extensions;
using Umbraco.Community.PageNotFoundTracker.Infrastructure.NotFound;
using Umbraco.Extensions;

namespace Umbraco.Community.PageNotFoundTracker.Infrastructure.Tests;

/// <summary>
/// Unit tests for <see cref="LastChanceFinderBuilderExtensions"/>.
/// </summary>
[TestFixture]
internal sealed class LastChanceFinderBuilderExtensionsTests
{
    /// <summary>
    /// Tests that the package finder is registered.
    /// </summary>
    [Test]
    public void Registers_the_package_finder()
    {
        var (services, builder) = CreateBuilder();

        builder.SetPageNotFoundTrackerLastChanceFinder();

        var descriptor = services.Single(d => d.ServiceType == typeof(IContentLastChanceFinder));
        Assert.That(descriptor.ImplementationType, Is.EqualTo(typeof(PageNotFoundLastChanceFinder)));
    }

    /// <summary>
    /// Tests that a finder registered earlier is replaced.
    /// </summary>
    [Test]
    public void Replaces_a_finder_registered_earlier()
    {
        var (services, builder) = CreateBuilder();
        builder.SetContentLastChanceFinder<ForeignFinder>();

        builder.SetPageNotFoundTrackerLastChanceFinder();

        var descriptor = services.Single(d => d.ServiceType == typeof(IContentLastChanceFinder));
        Assert.That(descriptor.ImplementationType, Is.EqualTo(typeof(PageNotFoundLastChanceFinder)));
    }

    /// <summary>
    /// Tests that calling the method twice keeps one registration.
    /// </summary>
    [Test]
    public void Calling_twice_keeps_one_registration()
    {
        var (services, builder) = CreateBuilder();

        builder.SetPageNotFoundTrackerLastChanceFinder();
        builder.SetPageNotFoundTrackerLastChanceFinder();

        Assert.That(services.Count(d => d.ServiceType == typeof(IContentLastChanceFinder)), Is.EqualTo(1));
    }

    /// <summary>
    /// Tests that the builder is returned for chaining.
    /// </summary>
    [Test]
    public void Returns_the_builder()
    {
        var (_, builder) = CreateBuilder();

        Assert.That(builder.SetPageNotFoundTrackerLastChanceFinder(), Is.SameAs(builder));
    }

    private static (ServiceCollection Services, UmbracoBuilder Builder) CreateBuilder()
    {
        var services = new ServiceCollection();
        var config = new ConfigurationBuilder().Build();
        return (services, new UmbracoBuilder(services, config, new TypeLoader(Mock.Of<ITypeFinder>(), Mock.Of<ILogger<TypeLoader>>())));
    }

    private sealed class ForeignFinder : IContentLastChanceFinder
    {
        public Task<bool> TryFindContent(IPublishedRequestBuilder request) => Task.FromResult(false);
    }
}
