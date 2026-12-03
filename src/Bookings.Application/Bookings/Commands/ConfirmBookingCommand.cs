using Bookings.Application.Abstractions.Persistence;
using Bookings.Application.Bookings.Models;
using Bookings.Domain.Bookings;
using Bookings.Domain.Bookings.Specifications;
using FluentValidation;
using MediatR;

namespace Bookings.Application.Bookings.Commands;

public sealed record ConfirmBookingCommand(Guid BookingId) : IRequest<BookingDto>;

public sealed class ConfirmBookingCommandHandler(
    IBookingRepository repository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IRequestHandler<ConfirmBookingCommand, BookingDto>
{
    public async Task<BookingDto> Handle(ConfirmBookingCommand request, CancellationToken cancellationToken)
    {
        var booking = await repository.GetByIdAsync(new BookingId(request.BookingId), cancellationToken)
            ?? throw new BookingNotFoundException(request.BookingId);
        var overlaps = await repository.AnyAsync(
            new ConfirmedOverlappingBookingSpec(booking.ResourceId, booking.Range, booking.Id),
            cancellationToken);

        booking.Confirm(overlaps, timeProvider);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return BookingDto.From(booking);
    }
}

public sealed class ConfirmBookingCommandValidator : AbstractValidator<ConfirmBookingCommand>
{
    public ConfirmBookingCommandValidator()
    {
        RuleFor(command => command.BookingId).NotEmpty().WithErrorCode("booking.invalid_id");
    }
}
