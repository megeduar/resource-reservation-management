using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Bookings.Api.Contracts;
using Bookings.Application.Abstractions.Persistence;
using Bookings.Application.Bookings.Models;
using Bookings.Domain.Bookings;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Bookings.Api.IntegrationTests;

[Collection("Api")]
public sealed class BookingApiTests(ApiFixture fixture) : IAsyncLifetime
{
    public Task InitializeAsync() => fixture.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Lifecycle_returns_location_details_and_publishes_the_confirmed_contract_with_correlation()
    {
        using var client = fixture.CreateClient();
        var request = Request();
        var created = await CreateAsync(client, request);
        Assert.Equal("Pending", created.Status);
        Assert.Equal(TimeSpan.Zero, created.Start.Offset);

        var confirmation = await client.PostAsync($"/api/bookings/{created.Id}/confirm", null);
        Assert.Equal(HttpStatusCode.OK, confirmation.StatusCode);
        var confirmed = (await confirmation.Content.ReadFromJsonAsync<BookingDto>())!;
        Assert.Equal("Confirmed", confirmed.Status);
        var detail = (await client.GetFromJsonAsync<BookingDto>($"/api/bookings/{created.Id}"))!;
        Assert.Equal(confirmed.Id, detail.Id);
        Assert.Equal(confirmed.Status, detail.Status);
        Assert.Equal(request.Start, detail.Start);

        var message = await fixture.WaitForConfirmedAsync(created.Id);
        Assert.Equal("api-tests", message.CorrelationId);
        Assert.Equal(created.ResourceId, message.ResourceId);
        Assert.Equal(created.Customer.Email, message.CustomerEmail);

        var cancellation = await client.PostAsync($"/api/bookings/{created.Id}/cancel", null);
        Assert.Equal(HttpStatusCode.OK, cancellation.StatusCode);
        Assert.Equal("Cancelled", (await cancellation.Content.ReadFromJsonAsync<BookingDto>())!.Status);
        await AssertProblemAsync(await client.PostAsync($"/api/bookings/{created.Id}/cancel", null),
            HttpStatusCode.UnprocessableEntity, "booking.invalid_transition");
    }

    [Fact]
    public async Task Overlap_returns_409_keeps_the_booking_pending_and_allows_adjacent_bookings()
    {
        using var client = fixture.CreateClient();
        var request = Request();
        var first = await CreateAsync(client, request);
        (await client.PostAsync($"/api/bookings/{first.Id}/confirm", null)).EnsureSuccessStatusCode();
        var overlapping = await CreateAsync(client, request with
        {
            Start = request.Start.AddMinutes(30), End = request.End.AddMinutes(30)
        });

        await AssertProblemAsync(await client.PostAsync($"/api/bookings/{overlapping.Id}/confirm", null),
            HttpStatusCode.Conflict, "booking.overlap");
        Assert.Equal("Pending", (await client.GetFromJsonAsync<BookingDto>($"/api/bookings/{overlapping.Id}"))!.Status);
        await using (var context = fixture.CreateContext())
            Assert.Equal(1, await context.OutboxMessages.CountAsync());

        var adjacent = await CreateAsync(client, request with { Start = request.End, End = request.End.AddHours(1) });
        (await client.PostAsync($"/api/bookings/{adjacent.Id}/confirm", null)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task List_maps_http_filters_sort_and_pagination_to_the_query()
    {
        using var client = fixture.CreateClient();
        var request = Request();
        await CreateAsync(client, request);
        var later = await CreateAsync(client, request with { Start = request.Start.AddMinutes(30), End = request.End.AddMinutes(30) });
        await CreateAsync(client, request with { Start = request.End, End = request.End.AddHours(1) });
        await CreateAsync(client, request with { ResourceId = "Room-B" });
        var from = Uri.EscapeDataString(request.Start.AddMinutes(30).ToString("O"));
        var to = Uri.EscapeDataString(request.End.ToString("O"));

        var page = (await client.GetFromJsonAsync<PagedResult<BookingDto>>(
            $"/api/bookings?resourceId=Room-A&from={from}&to={to}&page=1&pageSize=1&sort=-start"))!;

        Assert.Equal(2, page.TotalCount);
        Assert.Equal(1, page.PageSize);
        Assert.Equal(later.Id, Assert.Single(page.Items).Id);
        await AssertProblemAsync(await client.GetAsync($"/api/bookings/{Guid.NewGuid()}"),
            HttpStatusCode.NotFound, "booking.not_found");
    }


    [Fact]
    public async Task List_resource_filter_matches_substrings_ignoring_case_before_counting_and_paging()
    {
        using var client = fixture.CreateClient();
        var request = Request();
        var first = await CreateAsync(client, request with { ResourceId = "Gran Sala Norte" });
        var second = await CreateAsync(client, request with
        {
            ResourceId = "SALA sur", Start = request.Start.AddHours(1), End = request.End.AddHours(1)
        });
        var third = await CreateAsync(client, request with
        {
            ResourceId = "Antesala", Start = request.Start.AddHours(2), End = request.End.AddHours(2)
        });
        await CreateAsync(client, request with { ResourceId = "Oficina" });
        var term = Uri.EscapeDataString("  saLa  ");
        var firstPage = (await client.GetFromJsonAsync<PagedResult<BookingDto>>(
            $"/api/bookings?resourceId={term}&page=1&pageSize=2&sort=start"))!;
        var secondPage = (await client.GetFromJsonAsync<PagedResult<BookingDto>>(
            $"/api/bookings?resourceId={term}&page=2&pageSize=2&sort=start"))!;

        Assert.Equal(3, firstPage.TotalCount);
        Assert.Equal(3, secondPage.TotalCount);
        Assert.Equal(new[] { first.Id, second.Id }, firstPage.Items.Select(booking => booking.Id));
        Assert.Equal(third.Id, Assert.Single(secondPage.Items).Id);
    }

    [Fact]
    public async Task List_resource_filter_treats_pattern_characters_as_literal_text()
    {
        using var client = fixture.CreateClient();
        var request = Request();
        var resources = new[] { "Sala 100%", "Sala_A", "Sala!Norte", @"Sala\Oeste" };
        foreach (var resource in resources)
            await CreateAsync(client, request with { ResourceId = resource });
        await CreateAsync(client, request with { ResourceId = "Sala sin símbolos" });

        foreach (var (term, resource) in new[] { ("%", resources[0]), ("_", resources[1]), ("!", resources[2]), (@"\", resources[3]) })
        {
            var page = (await client.GetFromJsonAsync<PagedResult<BookingDto>>(
                $"/api/bookings?resourceId={Uri.EscapeDataString(term)}"))!;
            Assert.Equal(1, page.TotalCount);
            Assert.Equal(resource, Assert.Single(page.Items).ResourceId);
        }
    }

    [Fact]
    public async Task Invalid_input_returns_problem_details_with_errors_by_json_field()
    {
        using var client = fixture.CreateClient();
        var request = Request() with
        {
            ResourceId = " ",
            Customer = new CustomerDto("", "invalid"),
            Start = DateTimeOffset.UtcNow.AddDays(-1),
            End = DateTimeOffset.UtcNow.AddDays(-2)
        };

        var problem = await AssertProblemAsync(await client.PostAsJsonAsync("/api/bookings", request),
            HttpStatusCode.BadRequest, "validation.failed");

        foreach (var field in new[] { "resourceId", "customer.name", "customer.email", "start", "end" })
            Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _), field);
        await using var context = fixture.CreateContext();
        Assert.Empty(await context.Bookings.ToListAsync());
    }

    [Theory]
    [InlineData("page=0", "page")]
    [InlineData("sort=unknown", "sort")]
    [InlineData("from=2030-01-15T10:00:00", "from")]
    public async Task Invalid_query_returns_field_errors(string query, string field)
    {
        using var client = fixture.CreateClient();

        var problem = await AssertProblemAsync(await client.GetAsync("/api/bookings?" + query),
            HttpStatusCode.BadRequest, "validation.failed");

        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _));
    }

    [Theory]
    [InlineData("{", "request")]
    [InlineData("""{"resourceId":"Room-A","customer":{"name":"Ada","email":"ada@example.com"},"start":"2030-01-15T10:00:00","end":"2030-01-15T11:00:00Z"}""", "start")]
    public async Task Invalid_json_and_dates_without_offset_are_problem_details(string json, string field)
    {
        using var client = fixture.CreateClient();

        var problem = await AssertProblemAsync(await client.PostAsync("/api/bookings",
                new StringContent(json, Encoding.UTF8, "application/json")),
            HttpStatusCode.BadRequest, "validation.failed");

        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _));
    }

    [Fact]
    public async Task Broker_outage_does_not_prevent_confirmation_and_publication_resumes_after_recovery()
    {
        using var client = fixture.CreateClient();
        var booking = await CreateAsync(client, Request());
        await fixture.StopRabbitAsync();
        try
        {
            var response = await client.PostAsync($"/api/bookings/{booking.Id}/confirm", null);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            await using (var context = fixture.CreateContext())
                Assert.Null((await context.OutboxMessages.SingleAsync()).ProcessedAtUtc);
            await AssertProblemAsync(await client.GetAsync("/health"),
                HttpStatusCode.ServiceUnavailable, "dependencies.unavailable");

            await fixture.StartRabbitAsync();
            var message = await fixture.WaitForConfirmedAsync(booking.Id);
            Assert.Equal("api-tests", message.CorrelationId);
        }
        finally
        {
            await fixture.StartRabbitAsync();
        }
    }

    [Fact]
    public async Task Swagger_and_cors_describe_and_allow_the_frontend_contract()
    {
        await using var development = fixture.Factory.WithWebHostBuilder(builder => builder.UseEnvironment("Development"));
        using var client = fixture.CreateClient(development);
        var swagger = await client.GetFromJsonAsync<JsonElement>("/swagger/v1/swagger.json");
        var paths = swagger.GetProperty("paths");
        Assert.True(paths.GetProperty("/api/bookings").GetProperty("post").GetProperty("responses").TryGetProperty("201", out _));
        Assert.True(paths.TryGetProperty("/api/bookings/{id}/confirm", out _));

        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/bookings");
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "content-type,x-correlation-id");
        var preflight = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.NoContent, preflight.StatusCode);
        Assert.Equal("http://localhost:5173", Assert.Single(preflight.Headers.GetValues("Access-Control-Allow-Origin")));
        var response = await client.GetAsync("/api/bookings");
        Assert.Contains(response.Headers.GetValues("Access-Control-Expose-Headers"),
            value => value.Contains("X-Correlation-Id", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Unhandled_errors_and_unknown_routes_follow_problem_details_without_exposing_internal_details()
    {
        using var client = fixture.CreateClient();
        await AssertProblemAsync(await client.GetAsync("/missing-route"), HttpStatusCode.NotFound, "http.not_found");

        await using var broken = fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.Replace(ServiceDescriptor.Scoped<IBookingReadService>(_ => new FailingReader()))));
        using var brokenClient = fixture.CreateClient(broken);
        var response = await brokenClient.GetAsync($"/api/bookings/{Guid.NewGuid()}");
        var problem = await AssertProblemAsync(response, HttpStatusCode.InternalServerError, "server.error");
        Assert.DoesNotContain("internal failure details", problem.ToString());
    }

    private static CreateBookingRequest Request()
    {
        var tomorrow = DateTimeOffset.UtcNow.AddDays(1);
        var start = new DateTimeOffset(tomorrow.Year, tomorrow.Month, tomorrow.Day, 10, 0, 0, TimeSpan.FromHours(2));
        return new CreateBookingRequest("Room-A", new CustomerDto("Ada", "ada@example.com"), start, start.AddHours(1));
    }

    private static async Task<BookingDto> CreateAsync(HttpClient client, CreateBookingRequest request)
    {
        var response = await client.PostAsJsonAsync("/api/bookings", request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var booking = (await response.Content.ReadFromJsonAsync<BookingDto>())!;
        Assert.EndsWith($"/api/bookings/{booking.Id}", response.Headers.Location!.ToString());
        Assert.Equal("api-tests", Assert.Single(response.Headers.GetValues("X-Correlation-Id")));
        return booking;
    }

    private static async Task<JsonElement> AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal((int)status, problem.GetProperty("status").GetInt32());
        Assert.Equal(code, problem.GetProperty("code").GetString());
        Assert.Equal("api-tests", Assert.Single(response.Headers.GetValues("X-Correlation-Id")));
        Assert.Equal("api-tests", problem.GetProperty("correlationId").GetString());
        return problem;
    }

    private sealed class FailingReader : IBookingReadService
    {
        public Task<BookingDto?> GetByIdAsync(BookingId id, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("internal failure details");

        public Task<PagedResult<BookingDto>> GetAsync(BookingListCriteria criteria, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("internal failure details");
    }
}
