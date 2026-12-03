using Bookings.Application.Bookings;
using Bookings.Application.Bookings.Commands;
using Bookings.Application.Bookings.Models;
using Bookings.Application.Bookings.Queries;
using Bookings.Domain.Common;
using Bookings.Infrastructure.Persistence;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Bookings.Infrastructure.IntegrationTests;

[Collection("Infrastructure")]
public sealed class ApplicationFlowTests(InfrastructureFixture fixture) : IAsyncLifetime
{
    public Task InitializeAsync() => fixture.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Mediator_validates_and_runs_the_lifecycle_with_one_integration_event_per_change()
    {
        await using var provider = fixture.CreateProvider();
        await using var scope = provider.CreateAsyncScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var context = scope.ServiceProvider.GetRequiredService<BookingsDbContext>();
        var clock = provider.GetRequiredService<TimeProvider>();
        var request = CreateRequest(clock);

        var validation = await Assert.ThrowsAsync<ValidationException>(() =>
            sender.Send(request with { Customer = null! }));
        Assert.Contains(validation.Errors, error => error.PropertyName == "Customer");
        Assert.Empty(await context.Bookings.ToListAsync());

        var created = await sender.Send(request);
        Assert.Equal("Pending", created.Status);
        Assert.Equal(TimeSpan.Zero, created.Start.Offset);
        Assert.Empty(await context.OutboxMessages.ToListAsync());

        var confirmed = await sender.Send(new ConfirmBookingCommand(created.Id));
        Assert.Equal("Confirmed", confirmed.Status);
        Assert.Equal(confirmed, await sender.Send(new GetBookingByIdQuery(created.Id)));
        Assert.Single(await context.OutboxMessages.ToListAsync());

        var cancelled = await sender.Send(new CancelBookingCommand(created.Id, "  Changed plans  "));
        Assert.Equal("Cancelled", cancelled.Status);
        Assert.Equal("Changed plans", cancelled.CancellationReason);
        Assert.Equal(confirmed.ConfirmedAt, cancelled.ConfirmedAt);

        var invalidTransition = await Assert.ThrowsAsync<DomainException>(() =>
            sender.Send(new CancelBookingCommand(created.Id)));
        Assert.Equal("booking.invalid_transition", invalidTransition.Code);
        Assert.Equal(2, await context.OutboxMessages.CountAsync());
    }

    [Fact]
    public async Task Queries_project_dtos_and_filter_sort_and_page_in_postgresql_without_tracking_entities()
    {
        await using var provider = fixture.CreateProvider();
        var clock = provider.GetRequiredService<TimeProvider>();
        var request = CreateRequest(clock);
        BookingDto first;
        BookingDto later;
        BookingDto sameStart;

        await using (var seed = provider.CreateAsyncScope())
        {
            var sender = seed.ServiceProvider.GetRequiredService<ISender>();
            first = await sender.Send(request);
            sameStart = await sender.Send(request);
            later = await sender.Send(request with { Start = request.Start.AddMinutes(30), End = request.End.AddMinutes(30) });
            await sender.Send(request with { Start = request.End, End = request.End.AddHours(1) });
            await sender.Send(request with { ResourceId = "Room-B" });
        }

        await using var read = provider.CreateAsyncScope();
        var reader = read.ServiceProvider.GetRequiredService<ISender>();
        var query = new GetBookingsQuery(
            " Room-A ", request.Start.AddMinutes(30), request.End,
            Page: 1, PageSize: 1, Sort: BookingSort.StartDescending);

        var page = await reader.Send(query);
        Assert.Equal(3, page.TotalCount);
        Assert.Equal(1, page.Page);
        Assert.Equal(1, page.PageSize);
        Assert.Equal(later.Id, Assert.Single(page.Items).Id);
        var secondPage = await reader.Send(query with { Page = 2 });
        var thirdPage = await reader.Send(query with { Page = 3 });
        Assert.True(new HashSet<Guid> { first.Id, sameStart.Id }.SetEquals(
            [Assert.Single(secondPage.Items).Id, Assert.Single(thirdPage.Items).Id]));

        var fromOnly = await reader.Send(new GetBookingsQuery("Room-A", From: request.End));
        Assert.Equal(2, fromOnly.TotalCount);
        Assert.Empty((await reader.Send(new GetBookingsQuery("Missing"))).Items);
        var detail = await reader.Send(new GetBookingByIdQuery(first.Id));
        Assert.Equal(first, detail);
        await Assert.ThrowsAsync<BookingNotFoundException>(() =>
            reader.Send(new GetBookingByIdQuery(Guid.NewGuid())));
        Assert.Empty(read.ServiceProvider.GetRequiredService<BookingsDbContext>().ChangeTracker.Entries());
    }

    private static CreateBookingCommand CreateRequest(TimeProvider clock)
    {
        var start = clock.GetUtcNow().AddDays(1).ToOffset(TimeSpan.FromHours(2));
        return new CreateBookingCommand("Room-A", new CustomerDto("Ada", "ada@guest.com"), start, start.AddHours(1));
    }
}
