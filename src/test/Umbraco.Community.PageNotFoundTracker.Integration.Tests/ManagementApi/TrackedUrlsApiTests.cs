// Copyright (c) Dave Woestenborghs and contributors. Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Linq.Expressions;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Strings;
using Umbraco.Cms.Tests.Integration.ManagementApi;
using Umbraco.Community.PageNotFoundTracker.BackOffice.Controllers;
using Umbraco.Community.PageNotFoundTracker.Core.Redirects;
using Umbraco.Community.PageNotFoundTracker.Core.Tracking;
using Umbraco.Community.PageNotFoundTracker.Infrastructure.Tracking;

namespace Umbraco.Community.PageNotFoundTracker.Integration.Tests.ManagementApi;

/// <summary>
/// Tests the Management API of the dashboard on the test server (SQLite) with real backoffice users and tokens: the
/// access policy (200 for an allowed group, 403 outside the configured groups, 401 anonymous), the access endpoint and
/// the operation IDs in the package's OpenAPI document. The settings are the defaults, so <c>admin</c> and
/// <c>editor</c> are allowed.
/// </summary>
internal sealed class TrackedUrlsApiTests : ManagementApiTest<GetTrackedUrlsController>
{
    private const string ApiBase = "/umbraco/pagenotfoundtracker/api/v1";

    private const string ListUrl = ApiBase + "/tracked-urls";

    private const string FilterOptionsUrl = ApiBase + "/tracked-urls/filter-options";

    private const string ExportUrl = ApiBase + "/tracked-urls/export";

    private const string AccessUrl = ApiBase + "/access";

    private const string DeleteUrl = ListUrl + "/delete";

    private const string DeleteMatchingUrl = ListUrl + "/delete-matching";

    private const string OpenApiDocumentUrl = "/umbraco/openapi/page-not-found-tracker-management-api.json";

    private static readonly TimeSpan ReadyTimeout = TimeSpan.FromSeconds(60);

    /// <inheritdoc />
    protected override Expression<Func<GetTrackedUrlsController, object>> MethodSelector { get; set; } =
        x => x.GetTrackedUrls(CancellationToken.None, 0, 20, TrackedUrlSortColumn.Hits, Direction.Descending, null, null, false, null, false);

    /// <summary>
    /// A user in an allowed group (editor) gets the tracked rows, most hits first, with UTC timestamps.
    /// </summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task List_AllowedGroup_Returns200WithRows()
    {
        await this.SeedAsync();
        await this.AuthenticateClientAsync(this.Client, "list-editor@umbraco.com", UserPassword, Constants.Security.EditorGroupKey);

        using HttpResponseMessage response = await this.Client.GetAsync(new Uri(ListUrl + "?take=10", UriKind.Relative));
        string body = await response.Content.ReadAsStringAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), body);
        JsonNode json = JsonNode.Parse(body)!;
        JsonArray items = json["items"]!.AsArray();
        Assert.Multiple(() =>
        {
            Assert.That(json["total"]!.GetValue<long>(), Is.EqualTo(2));
            Assert.That(items.Select(i => i!["url"]!.GetValue<string>()), Is.EqualTo(new[] { "/Popular", "/rare.pdf" }));
            Assert.That(items[0]!["relativePath"]!.GetValue<string>(), Is.EqualTo("/popular"));
            Assert.That(items[0]!["hitCount"]!.GetValue<long>(), Is.EqualTo(5));
            Assert.That(items[1]!["isFile"]!.GetValue<bool>(), Is.True);
            Assert.That(items[0]!["firstSeen"]!.GetValue<string>(), Is.EqualTo("2026-11-01T08:00:00Z"));
        });
    }

    /// <summary>
    /// A user whose only group is not in the setting gets 403 from the list.
    /// </summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task List_GroupOutsideSetting_Returns403()
    {
        await this.AuthenticateWithSectionsAsync("pnftListOutside", Constants.Applications.Content);

        using HttpResponseMessage response = await this.Client.GetAsync(new Uri(ListUrl, UriKind.Relative));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    /// <summary>
    /// An anonymous caller gets 401 from the list.
    /// </summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task List_Anonymous_Returns401()
    {
        using HttpResponseMessage response = await this.Client.GetAsync(new Uri(ListUrl, UriKind.Relative));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    /// <summary>
    /// An invalid page size is a 400 for an allowed user.
    /// </summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task List_TakeAbove100_Returns400()
    {
        await this.AuthenticateClientAsync(this.Client, "take-editor@umbraco.com", UserPassword, Constants.Security.EditorGroupKey);

        using HttpResponseMessage response = await this.Client.GetAsync(new Uri(ListUrl + "?take=101", UriKind.Relative));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    /// <summary>
    /// The filter options answer 200 for an allowed group.
    /// </summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task FilterOptions_AllowedGroup_Returns200()
    {
        await this.SeedAsync();
        await this.AuthenticateClientAsync(this.Client, "options-editor@umbraco.com", UserPassword, Constants.Security.EditorGroupKey);

        using HttpResponseMessage response = await this.Client.GetAsync(new Uri(FilterOptionsUrl, UriKind.Relative));
        string body = await response.Content.ReadAsStringAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), body);
        JsonNode json = JsonNode.Parse(body)!;
        Assert.Multiple(() =>
        {
            Assert.That(json["domains"]!.AsArray().Select(d => d!.GetValue<string>()), Is.EqualTo(new[] { "localhost:44402/sitea" }));
            Assert.That(json["cultures"]!.AsArray().Select(c => c!.GetValue<string>()), Is.EqualTo(new[] { "en-US" }));
            Assert.That(json["hasEmptyDomain"]!.GetValue<bool>(), Is.True);
            Assert.That(json["hasEmptyCulture"]!.GetValue<bool>(), Is.True);
        });
    }

    /// <summary>
    /// A user whose only group is not in the setting gets 403 from the filter options.
    /// </summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task FilterOptions_GroupOutsideSetting_Returns403()
    {
        await this.AuthenticateWithSectionsAsync("pnftOptionsOutside", Constants.Applications.Content);

        using HttpResponseMessage response = await this.Client.GetAsync(new Uri(FilterOptionsUrl, UriKind.Relative));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    /// <summary>
    /// The access endpoint answers every signed-in backoffice user: allowed for an editor, not for a user outside the
    /// configured groups; anonymous callers get 401.
    /// </summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task Access_ReturnsAllowedTrueAndFalseByGroup()
    {
        await this.AuthenticateClientAsync(this.Client, "access-editor@umbraco.com", UserPassword, Constants.Security.EditorGroupKey);
        bool editorAllowed = await this.GetAllowedAsync(this.Client);

        using HttpClient anonymous = this.CreateClient();
        using HttpResponseMessage anonymousResponse = await anonymous.GetAsync(new Uri(AccessUrl, UriKind.Relative));

        using HttpClient outside = this.CreateClient();
        await this.AuthenticateInNewGroupAsync(outside, "pnftAccessOutside");
        bool outsideAllowed = await this.GetAllowedAsync(outside);

        Assert.Multiple(() =>
        {
            Assert.That(editorAllowed, Is.True);
            Assert.That(outsideAllowed, Is.False);
            Assert.That(anonymousResponse.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        });
    }

    /// <summary>
    /// The list flags rows the active provider can redirect: a page row yes, a file row no.
    /// </summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task List_CanCreateRedirect_FalseForFileRow()
    {
        await this.SeedAsync();
        await this.AuthenticateClientAsync(this.Client, "flag-editor@umbraco.com", UserPassword, Constants.Security.EditorGroupKey);

        using HttpResponseMessage response = await this.Client.GetAsync(new Uri(ListUrl + "?take=10", UriKind.Relative));
        string body = await response.Content.ReadAsStringAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), body);
        JsonArray items = JsonNode.Parse(body)!["items"]!.AsArray();
        Assert.That(items.Select(i => (i!["url"]!.GetValue<string>(), i["canCreateRedirect"]!.GetValue<bool>())), Is.EqualTo(new[] { ("/Popular", true), ("/rare.pdf", false) }));
    }

    /// <summary>
    /// An anonymous caller gets 401 from the create redirect endpoint.
    /// </summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task CreateRedirect_Anonymous_Returns401()
    {
        using HttpResponseMessage response = await this.PostRedirectAsync(this.Client, 1);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    /// <summary>
    /// A user whose only group is not in the setting gets 403 from the create redirect endpoint.
    /// </summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task CreateRedirect_GroupOutsideSetting_Returns403()
    {
        await this.AuthenticateWithSectionsAsync("pnftRedirectOutside", Constants.Applications.Content);

        using HttpResponseMessage response = await this.PostRedirectAsync(this.Client, 1);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    /// <summary>
    /// An unknown id is a 404.
    /// </summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task CreateRedirect_UnknownId_Returns404()
    {
        await this.SeedAsync();
        await this.AuthenticateClientAsync(this.Client, "redirect404-editor@umbraco.com", UserPassword, Constants.Security.EditorGroupKey);

        using HttpResponseMessage response = await this.PostRedirectAsync(this.Client, 999999);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    /// <summary>
    /// With a provider that accepts the row, the endpoint answers 200 and the tracked URL is gone; a file row is a 409.
    /// </summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task CreateRedirect_WithFakeProvider_Returns200AndRemovesRow_FileIs409()
    {
        await this.SeedAsync();
        await this.AuthenticateClientAsync(this.Client, "redirect200-editor@umbraco.com", UserPassword, Constants.Security.EditorGroupKey);
        int pageId;
        int fileId;
        var factory = this.GetRequiredService<IDbContextFactory<PageNotFoundTrackerDbContext>>();
        await using (PageNotFoundTrackerDbContext db = await factory.CreateDbContextAsync())
        {
            pageId = await db.TrackedUrls.Where(u => !u.IsFile).Select(u => u.Id).SingleAsync();
            fileId = await db.TrackedUrls.Where(u => u.IsFile).Select(u => u.Id).SingleAsync();
        }

        using HttpResponseMessage file = await this.PostRedirectAsync(this.Client, fileId);
        using HttpResponseMessage page = await this.PostRedirectAsync(this.Client, pageId);
        string body = await page.Content.ReadAsStringAsync();

        Assert.That(page.StatusCode, Is.EqualTo(HttpStatusCode.OK), body);
        JsonNode json = JsonNode.Parse(body)!;
        await using PageNotFoundTrackerDbContext check = await factory.CreateDbContextAsync();
        Assert.Multiple(() =>
        {
            Assert.That(file.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
            Assert.That(json["recordRemoved"]!.GetValue<bool>(), Is.True);
            Assert.That(check.TrackedUrls.Any(u => u.Id == pageId), Is.False);
            Assert.That(check.TrackedUrls.Any(u => u.Id == fileId), Is.True);
        });
    }

    /// <summary>
    /// An anonymous caller gets 401 from the three delete endpoints.
    /// </summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task Delete_Anonymous_Returns401()
    {
        using HttpResponseMessage single = await this.Client.DeleteAsync(new Uri($"{ListUrl}/1", UriKind.Relative));
        using HttpResponseMessage many = await this.PostJsonAsync(this.Client, DeleteUrl, "{\"ids\":[1]}");
        using HttpResponseMessage matching = await this.PostJsonAsync(this.Client, DeleteMatchingUrl, "{\"all\":true}");

        Assert.Multiple(() =>
        {
            Assert.That(single.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(many.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(matching.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        });
    }

    /// <summary>
    /// A user whose only group is not in the setting gets 403 from the three delete endpoints.
    /// </summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task Delete_GroupOutsideSetting_Returns403()
    {
        await this.AuthenticateWithSectionsAsync("pnftDeleteOutside", Constants.Applications.Content);

        using HttpResponseMessage single = await this.Client.DeleteAsync(new Uri($"{ListUrl}/1", UriKind.Relative));
        using HttpResponseMessage many = await this.PostJsonAsync(this.Client, DeleteUrl, "{\"ids\":[1]}");
        using HttpResponseMessage matching = await this.PostJsonAsync(this.Client, DeleteMatchingUrl, "{\"all\":true}");

        Assert.Multiple(() =>
        {
            Assert.That(single.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.That(many.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.That(matching.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        });
    }

    /// <summary>
    /// Deleting one row removes it; an unknown id is a 404.
    /// </summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task DeleteTrackedUrl_RemovesTheRow_UnknownIdIs404()
    {
        await this.SeedAsync();
        await this.AuthenticateClientAsync(this.Client, "delete1-editor@umbraco.com", UserPassword, Constants.Security.EditorGroupKey);
        int fileId = await this.GetIdAsync(u => u.IsFile);

        using HttpResponseMessage unknown = await this.Client.DeleteAsync(new Uri($"{ListUrl}/999999", UriKind.Relative));
        using HttpResponseMessage ok = await this.Client.DeleteAsync(new Uri($"{ListUrl}/{fileId}", UriKind.Relative));
        string body = await ok.Content.ReadAsStringAsync();

        Assert.That(ok.StatusCode, Is.EqualTo(HttpStatusCode.OK), body);
        Assert.Multiple(() =>
        {
            Assert.That(unknown.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(JsonNode.Parse(body)!["deleted"]!.GetValue<int>(), Is.EqualTo(1));
        });
        Assert.That(await this.CountAsync(), Is.EqualTo(1));
    }

    /// <summary>
    /// Deleting by ids removes those rows and counts them once; no ids is a 400.
    /// </summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task DeleteTrackedUrls_RemovesTheRows_EmptyIdsIs400()
    {
        await this.SeedAsync();
        await this.AuthenticateClientAsync(this.Client, "deleten-editor@umbraco.com", UserPassword, Constants.Security.EditorGroupKey);
        int pageId = await this.GetIdAsync(u => !u.IsFile);

        using HttpResponseMessage empty = await this.PostJsonAsync(this.Client, DeleteUrl, "{\"ids\":[]}");
        using HttpResponseMessage ok = await this.PostJsonAsync(this.Client, DeleteUrl, $"{{\"ids\":[{pageId},{pageId},999999]}}");
        string body = await ok.Content.ReadAsStringAsync();

        Assert.That(ok.StatusCode, Is.EqualTo(HttpStatusCode.OK), body);
        Assert.Multiple(() =>
        {
            Assert.That(empty.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(JsonNode.Parse(body)!["deleted"]!.GetValue<int>(), Is.EqualTo(1));
        });
        Assert.That(await this.CountAsync(), Is.EqualTo(1));
    }

    /// <summary>
    /// Deleting by filter removes only the matching rows; an empty body is a 400 and removes nothing; <c>all</c> removes everything.
    /// </summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task DeleteMatching_RemovesMatchingRows_NoFilterIs400_AllRemovesEverything()
    {
        await this.SeedAsync();
        await this.AuthenticateClientAsync(this.Client, "deletem-editor@umbraco.com", UserPassword, Constants.Security.EditorGroupKey);

        using HttpResponseMessage none = await this.PostJsonAsync(this.Client, DeleteMatchingUrl, "{}");
        int afterNone = await this.CountAsync();
        using HttpResponseMessage filtered = await this.PostJsonAsync(this.Client, DeleteMatchingUrl, "{\"search\":\"popular\"}");
        string filteredBody = await filtered.Content.ReadAsStringAsync();
        int afterFiltered = await this.CountAsync();
        using HttpResponseMessage all = await this.PostJsonAsync(this.Client, DeleteMatchingUrl, "{\"all\":true}");
        string allBody = await all.Content.ReadAsStringAsync();

        Assert.Multiple(() =>
        {
            Assert.That(none.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(afterNone, Is.EqualTo(2));
            Assert.That(filtered.StatusCode, Is.EqualTo(HttpStatusCode.OK), filteredBody);
            Assert.That(JsonNode.Parse(filteredBody)!["deleted"]!.GetValue<int>(), Is.EqualTo(1));
            Assert.That(afterFiltered, Is.EqualTo(1));
            Assert.That(all.StatusCode, Is.EqualTo(HttpStatusCode.OK), allBody);
            Assert.That(JsonNode.Parse(allBody)!["deleted"]!.GetValue<int>(), Is.EqualTo(1));
        });
        Assert.That(await this.CountAsync(), Is.EqualTo(0));
    }

    /// <summary>
    /// A user in an allowed group gets the CSV: UTF-8 with a byte order mark, the header and the seeded rows.
    /// </summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task Export_AllowedGroup_Returns200WithBomHeaderAndSeededRow()
    {
        await this.SeedAsync();
        await this.AuthenticateClientAsync(this.Client, "export-editor@umbraco.com", UserPassword, Constants.Security.EditorGroupKey);

        using HttpResponseMessage response = await this.Client.GetAsync(new Uri(ExportUrl, UriKind.Relative));
        byte[] bytes = await response.Content.ReadAsByteArrayAsync();
        string text = new UTF8Encoding(false).GetString(bytes, 3, bytes.Length - 3);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), text);
        Assert.Multiple(() =>
        {
            Assert.That(response.Content.Headers.ContentType?.ToString(), Is.EqualTo("text/csv; charset=utf-8"));
            Assert.That(response.Content.Headers.ContentDisposition?.ToString(), Does.StartWith("attachment; filename=\"page-not-found-").And.EndWith(".csv\""));
            Assert.That(bytes.Take(3), Is.EqualTo(new byte[] { 0xEF, 0xBB, 0xBF }));
            string[] lines = text.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
            Assert.That(lines[0], Is.EqualTo("Url;Relative path;Domain;Culture;Type;First seen (UTC);Last seen (UTC);Hits"));
            Assert.That(lines[1], Does.StartWith("/Popular;/popular;").And.Contain(";Page;2026-11-01 08:00:00;").And.EndWith(";5"));
            Assert.That(lines[2], Does.StartWith("/rare.pdf;").And.Contain(";File;"));
            Assert.That(lines, Has.Length.EqualTo(3));
        });
    }

    /// <summary>
    /// The export follows the search and the sort of the list, without paging.
    /// </summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task Export_FollowsSearchAndOrder()
    {
        await this.SeedAsync();
        await this.AuthenticateClientAsync(this.Client, "export-order-editor@umbraco.com", UserPassword, Constants.Security.EditorGroupKey);

        string searched = await this.Client.GetStringAsync(new Uri(ExportUrl + "?search=rare", UriKind.Relative));
        string ascending = await this.Client.GetStringAsync(new Uri(ExportUrl + "?orderBy=Url&direction=Ascending", UriKind.Relative));
        string descending = await this.Client.GetStringAsync(new Uri(ExportUrl + "?orderBy=Url&direction=Descending", UriKind.Relative));

        Assert.Multiple(() =>
        {
            Assert.That(searched, Does.Contain("/rare.pdf").And.Not.Contain("/Popular"));

            // The sort is on the stored URL (/rare.pdf before /sitea/popular), not on the displayed one.
            Assert.That(ascending.IndexOf("/rare.pdf", StringComparison.Ordinal), Is.LessThan(ascending.IndexOf("/Popular", StringComparison.Ordinal)));
            Assert.That(descending.IndexOf("/Popular", StringComparison.Ordinal), Is.LessThan(descending.IndexOf("/rare.pdf", StringComparison.Ordinal)));
        });
    }

    /// <summary>
    /// A user whose only group is not in the setting gets 403 from the export.
    /// </summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task Export_GroupOutsideSetting_Returns403()
    {
        await this.AuthenticateWithSectionsAsync("pnftExportOutside", Constants.Applications.Content);

        using HttpResponseMessage response = await this.Client.GetAsync(new Uri(ExportUrl, UriKind.Relative));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    /// <summary>
    /// An anonymous caller gets 401 from the export.
    /// </summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task Export_Anonymous_Returns401()
    {
        using HttpResponseMessage response = await this.Client.GetAsync(new Uri(ExportUrl, UriKind.Relative));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    /// <summary>
    /// A contradicting filter is a 400 for an allowed user.
    /// </summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task Export_ContradictingFilter_Returns400()
    {
        await this.AuthenticateClientAsync(this.Client, "export-400-editor@umbraco.com", UserPassword, Constants.Security.EditorGroupKey);

        using HttpResponseMessage response = await this.Client.GetAsync(new Uri(ExportUrl + "?domain=a&noDomain=true", UriKind.Relative));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    /// <summary>
    /// The export's 200 response is described as a binary CSV file, not as the server's FileResult type, so the
    /// generated client reads it as a blob.
    /// </summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task OpenApiDocument_describes_the_export_as_a_binary_file()
    {
        using HttpResponseMessage response = await this.Client.GetAsync(new Uri(OpenApiDocumentUrl, UriKind.Relative));
        string body = await response.Content.ReadAsStringAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), body);
        JsonNode? schema = JsonNode.Parse(body)!["paths"]?[ExportUrl]?["get"]?["responses"]?["200"]?["content"]?["text/csv"]?["schema"];
        Assert.Multiple(() =>
        {
            Assert.That(schema?["type"]?.GetValue<string>(), Is.EqualTo("string"), schema?.ToJsonString());
            Assert.That(schema?["format"]?.GetValue<string>(), Is.EqualTo("binary"), schema?.ToJsonString());
        });
    }

    /// <summary>
    /// The package's OpenAPI document holds the operations with stable IDs.
    /// </summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task OpenApiDocument_ContainsTheOperationIds()
    {
        using HttpResponseMessage response = await this.Client.GetAsync(new Uri(OpenApiDocumentUrl, UriKind.Relative));
        string body = await response.Content.ReadAsStringAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), body);
        JsonNode document = JsonNode.Parse(body)!;
        var operations = document["paths"]!.AsObject()
            .SelectMany(path => path.Value!.AsObject().Select(operation => (Path: path.Key, Operation: operation.Value!)))
            .ToList();

        Assert.That(
            operations.Select(o => (o.Path, Id: o.Operation["operationId"]!.GetValue<string>())),
            Is.EquivalentTo(new[]
            {
                (ListUrl, "GetTrackedUrls"),
                (FilterOptionsUrl, "GetTrackedUrlFilterOptions"),
                (ExportUrl, "ExportTrackedUrls"),
                (AccessUrl, "GetDashboardAccess"),
                (ListUrl + "/{id}/redirect", "CreateTrackedUrlRedirect"),
                (ListUrl + "/{id}", "DeleteTrackedUrl"),
                (DeleteUrl, "DeleteTrackedUrls"),
                (DeleteMatchingUrl, "DeleteMatchingTrackedUrls"),
                (ApiBase + "/block-rules", "GetBlockRules"),
                (ApiBase + "/block-rules", "CreateBlockRule"),
                (ApiBase + "/block-rules/{id}", "DeleteBlockRule"),
                (ApiBase + "/block-rules/{id}", "UpdateBlockRule"),
                (ApiBase + "/block-rules/scope-options", "GetBlockScopeOptions"),
            }));
        Assert.Multiple(() =>
        {
            Assert.That(document["components"]?["securitySchemes"]?["Backoffice-User"], Is.Not.Null, "The backoffice security scheme.");
            foreach ((string path, JsonNode operation) in operations)
            {
                Assert.That(operation["tags"]!.AsArray().Select(t => t!.GetValue<string>()), Is.EqualTo(new[] { "Tracked URL" }), path);
                Assert.That(operation["security"]?.ToJsonString(), Does.Contain("Backoffice-User"), path);
            }
        });
    }

    /// <inheritdoc />
    protected override void CustomMvcSetup(IMvcBuilder mvcBuilder)
    {
        // The test server's entry assembly is Umbraco's test assembly, so MVC does not discover the package's controllers
        // by itself (a real site gets an ApplicationPart attribute for every referenced assembly with controllers).
        mvcBuilder.AddApplicationPart(typeof(TrackedUrlsControllerBase).Assembly);
    }

    /// <inheritdoc />
    protected override void ConfigureTestServices(IServiceCollection services)
    {
        base.ConfigureTestServices(services);

        // A provider that accepts page rows, so the endpoint can be exercised without a published target page.
        services.AddSingleton<IRedirectProvider, FakeRedirectProvider>();
    }

    private async Task<HttpResponseMessage> PostRedirectAsync(HttpClient client, int id)
    {
        using var content = new StringContent("{}", Encoding.UTF8, "application/json");
        return await client.PostAsync(new Uri($"{ListUrl}/{id}/redirect", UriKind.Relative), content);
    }

    private async Task<HttpResponseMessage> PostJsonAsync(HttpClient client, string url, string json)
    {
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        return await client.PostAsync(new Uri(url, UriKind.Relative), content);
    }

    private async Task<int> GetIdAsync(Expression<Func<TrackedUrl, bool>> predicate)
    {
        var factory = this.GetRequiredService<IDbContextFactory<PageNotFoundTrackerDbContext>>();
        await using PageNotFoundTrackerDbContext db = await factory.CreateDbContextAsync();
        return await db.TrackedUrls.Where(predicate).Select(u => u.Id).SingleAsync();
    }

    private async Task<int> CountAsync()
    {
        var factory = this.GetRequiredService<IDbContextFactory<PageNotFoundTrackerDbContext>>();
        await using PageNotFoundTrackerDbContext db = await factory.CreateDbContextAsync();
        return await db.TrackedUrls.CountAsync();
    }

    private HttpClient CreateClient() =>
        this.Factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost/", UriKind.Absolute),
        });

    /// <summary>
    /// Creates a user group with access to the Content section and signs a new user of only that group in on the client.
    /// </summary>
    /// <param name="client">The client.</param>
    /// <param name="groupAlias">The alias of the new group; unique per fixture.</param>
    private async Task AuthenticateInNewGroupAsync(HttpClient client, string groupAlias)
    {
        var group = new UserGroup(this.GetRequiredService<IShortStringHelper>())
        {
            Name = groupAlias,
            Alias = groupAlias,
            Icon = "icon-users",
            HasAccessToAllLanguages = true,
        };
        group.AddAllowedSection(Constants.Applications.Content);
        var created = await this.GetRequiredService<IUserGroupService>().CreateAsync(group, Constants.Security.SuperUserKey);
        Assert.That(created.Success, Is.True, $"Could not create the user group: {created.Status}");

        string email = $"{groupAlias}@umbraco.com";
        await this.AuthenticateClientAsync(
            client,
            async userService =>
            {
                var result = await userService.CreateAsync(
                    Constants.Security.SuperUserKey,
                    new UserCreateModel { Email = email, Name = groupAlias, UserName = email, UserGroupKeys = new HashSet<Guid> { created.Result.Key } },
                    true);
                return (result.Result.CreatedUser!, UserPassword);
            },
            $"{email}:{groupAlias}");
    }

    private async Task<bool> GetAllowedAsync(HttpClient client)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(AccessUrl, UriKind.Relative));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        using HttpResponseMessage response = await client.SendAsync(request);
        string body = await response.Content.ReadAsStringAsync();
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), body);
        return JsonNode.Parse(body)!["allowed"]!.GetValue<bool>();
    }

    /// <summary>
    /// Waits for the tracking tables and replaces the rows with two known ones.
    /// </summary>
    private async Task SeedAsync()
    {
        using (var timeout = new CancellationTokenSource(ReadyTimeout))
        {
            bool ready = await this.GetRequiredService<ITrackingPersistenceState>().WaitUntilReadyAsync(timeout.Token);
            Assert.That(ready, Is.True, "The tracking persistence must become available.");
        }

        var factory = this.GetRequiredService<IDbContextFactory<PageNotFoundTrackerDbContext>>();
        await using PageNotFoundTrackerDbContext db = await factory.CreateDbContextAsync();
        await db.TrackedUrls.ExecuteDeleteAsync();
        db.TrackedUrls.AddRange(
            new TrackedUrl
            {
                Url = "/sitea/popular",
                UrlHash = new string('a', 64),
                RelativePath = "/popular",
                DisplayUrl = "/Popular",
                Domain = "localhost:44402/sitea",
                Culture = "en-US",
                HitCount = 5,
                FirstSeen = new DateTime(2026, 11, 1, 8, 0, 0, DateTimeKind.Utc),
                LastSeen = new DateTime(2026, 11, 2, 8, 0, 0, DateTimeKind.Utc),
            },
            new TrackedUrl
            {
                Url = "/rare.pdf",
                UrlHash = new string('b', 64),
                RelativePath = "/rare.pdf",
                DisplayUrl = "/rare.pdf",
                Domain = string.Empty,
                Culture = string.Empty,
                IsFile = true,
                HitCount = 1,
                FirstSeen = new DateTime(2026, 11, 1, 9, 0, 0, DateTimeKind.Utc),
                LastSeen = new DateTime(2026, 11, 1, 9, 0, 0, DateTimeKind.Utc),
            });
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// A provider that accepts every row that is not a file and creates redirects without doing anything.
    /// </summary>
    private sealed class FakeRedirectProvider : IRedirectProvider
    {
        /// <inheritdoc />
        public bool CanHandle(TrackedUrl url) => !url.IsFile;

        /// <inheritdoc />
        public Task<RedirectResult> CreateAsync(TrackedUrl url, System.Text.Json.JsonElement? payload, CancellationToken cancellationToken) =>
            Task.FromResult(RedirectResult.Success());
    }
}
