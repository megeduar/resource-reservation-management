using Bookings.Api.Contracts;
using Bookings.Application.Bookings.Commands;
using Bookings.Application.Bookings.Models;
using Bookings.Application.Bookings.Queries;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Bookings.Api.Endpoints;

public static class BookingEndpoints
{
    private const string DetailRoute = "GetBookingById";

    public static IEndpointRouteBuilder MapBookingEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/bookings").WithTags("Bookings");

        group.MapPost("", CreateAsync).WithSummary("Create a Pending booking")
            .Produces<BookingDto>(StatusCodes.Status201Created).ProducesValidationProblem();
        group.MapGet("", GetAsync).WithSummary("List bookings")
            .WithDescription("Resource matches text anywhere, ignoring case. Date filters use intersecting ranges. Sort: start, -start, end, -end, createdAt, -createdAt. Default page=1, pageSize=20; maximum pageSize=100.")
            .Produces<PagedResult<BookingDto>>().ProducesValidationProblem();
        group.MapGet("/{id:guid}", GetByIdAsync).WithName(DetailRoute).WithSummary("Get booking details")
            .Produces<BookingDto>().ProducesProblem(StatusCodes.Status404NotFound).ProducesValidationProblem();
        group.MapPost("/{id:guid}/confirm", ConfirmAsync).WithSummary("Confirm a Pending booking")
            .Produces<BookingDto>().ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict).ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesValidationProblem();
        group.MapPost("/{id:guid}/cancel", CancelAsync).WithSummary("Cancel a Pending or Confirmed booking")
            .Produces<BookingDto>().ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict).ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesValidationProblem();

        return endpoints;
    }

    private static async Task<IResult> CreateAsync(CreateBookingRequest request, ISender sender, CancellationToken cancellationToken)
    {
        var booking = await sender.Send(new CreateBookingCommand(
            request.ResourceId, request.Customer, request.Start, request.End), cancellationToken);
        return Results.CreatedAtRoute(DetailRoute, new { id = booking.Id }, booking);
    }

    private static async Task<IResult> GetAsync(
        [AsParameters] BookingListRequest request, ISender sender, CancellationToken cancellationToken) =>
        Results.Ok(await sender.Send(request.ToQuery(), cancellationToken));

    private static async Task<IResult> GetByIdAsync(Guid id, ISender sender, CancellationToken cancellationToken) =>
        Results.Ok(await sender.Send(new GetBookingByIdQuery(id), cancellationToken));

    private static async Task<IResult> ConfirmAsync(Guid id, ISender sender, CancellationToken cancellationToken) =>
        Results.Ok(await sender.Send(new ConfirmBookingCommand(id), cancellationToken));

    private static async Task<IResult> CancelAsync(
        Guid id, ISender sender, CancellationToken cancellationToken,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CancelBookingRequest? request = null) =>
        Results.Ok(await sender.Send(new CancelBookingCommand(id, request?.Reason), cancellationToken));
}
