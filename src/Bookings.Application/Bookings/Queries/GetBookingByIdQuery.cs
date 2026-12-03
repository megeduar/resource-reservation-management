using Bookings.Application.Abstractions.Persistence;
using Bookings.Application.Bookings.Models;
using Bookings.Domain.Bookings;
using FluentValidation;
using MediatR;

namespace Bookings.Application.Bookings.Queries;

public sealed record GetBookingByIdQuery(Guid BookingId) : IRequest<BookingDto>;

public sealed class GetBookingByIdQueryHandler(IBookingReadService reader)
    : IRequestHandler<GetBookingByIdQuery, BookingDto>
{
    public async Task<BookingDto> Handle(GetBookingByIdQuery request, CancellationToken cancellationToken) =>
        await reader.GetByIdAsync(new BookingId(request.BookingId), cancellationToken)
        ?? throw new BookingNotFoundException(request.BookingId);
}

public sealed class GetBookingByIdQueryValidator : AbstractValidator<GetBookingByIdQuery>
{
    public GetBookingByIdQueryValidator()
    {
        RuleFor(query => query.BookingId).NotEmpty().WithErrorCode("booking.invalid_id");
    }
}
