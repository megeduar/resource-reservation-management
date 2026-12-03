using Bookings.Application.Abstractions.Persistence;
using Bookings.Application.Bookings.Models;
using Bookings.Domain.Bookings;
using FluentValidation;
using MediatR;

namespace Bookings.Application.Bookings.Commands;

public sealed record CancelBookingCommand(Guid BookingId, string? Reason = null) : IRequest<BookingDto>;

public sealed class CancelBookingCommandHandler(
    IBookingRepository repository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IRequestHandler<CancelBookingCommand, BookingDto>
{
    public async Task<BookingDto> Handle(CancelBookingCommand request, CancellationToken cancellationToken)
    {
        var booking = await repository.GetByIdAsync(new BookingId(request.BookingId), cancellationToken)
            ?? throw new BookingNotFoundException(request.BookingId);

        booking.Cancel(timeProvider, request.Reason);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return BookingDto.From(booking);
    }
}

public sealed class CancelBookingCommandValidator : AbstractValidator<CancelBookingCommand>
{
    public CancelBookingCommandValidator()
    {
        RuleFor(command => command.BookingId).NotEmpty().WithErrorCode("booking.invalid_id");
    }
}
