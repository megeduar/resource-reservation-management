using Bookings.Application.Abstractions.Persistence;
using Bookings.Application.Bookings.Models;
using Bookings.Domain.Bookings;
using Bookings.Domain.Common;
using FluentValidation;
using MediatR;

namespace Bookings.Application.Bookings.Commands;

public sealed record CreateBookingCommand(
    string ResourceId,
    CustomerDto Customer,
    DateTimeOffset Start,
    DateTimeOffset End) : IRequest<BookingDto>;

public sealed class CreateBookingCommandHandler(
    IBookingRepository repository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IRequestHandler<CreateBookingCommand, BookingDto>
{
    public async Task<BookingDto> Handle(CreateBookingCommand request, CancellationToken cancellationToken)
    {
        var booking = Booking.Create(
            new ResourceId(request.ResourceId),
            new Customer(request.Customer.Name, new Email(request.Customer.Email)),
            new DateRange(request.Start, request.End),
            timeProvider);

        await repository.AddAsync(booking, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return BookingDto.From(booking);
    }
}

public sealed class CreateBookingCommandValidator : AbstractValidator<CreateBookingCommand>
{
    public CreateBookingCommandValidator(TimeProvider timeProvider)
    {
        RuleFor(command => command.ResourceId).NotEmpty().WithErrorCode("resource.invalid_id");
        RuleFor(command => command.Customer).Cascade(CascadeMode.Stop)
            .NotNull().WithErrorCode("customer.required")
            .SetValidator(new CustomerDtoValidator());
        RuleFor(command => command.Start)
            .Must(start => start > timeProvider.GetUtcNow())
            .WithMessage("Start must be in the future.").WithErrorCode("booking.start_in_past");
        RuleFor(command => command.End).GreaterThan(command => command.Start)
            .WithMessage("End must be after Start.").WithErrorCode("booking.invalid_date_range");
    }
}

internal sealed class CustomerDtoValidator : AbstractValidator<CustomerDto>
{
    public CustomerDtoValidator()
    {
        RuleFor(customer => customer.Name).Cascade(CascadeMode.Stop)
            .NotEmpty().WithErrorCode("customer.invalid_name")
            .Must(name => name.Trim().Length <= 100)
            .WithMessage("Name cannot exceed 100 characters.").WithErrorCode("customer.invalid_name");
        RuleFor(customer => customer.Email).Must(IsValidEmail)
            .WithMessage("A valid email address is required.").WithErrorCode("customer.invalid_email");
    }

    private static bool IsValidEmail(string value)
    {
        try { _ = new Email(value); return true; }
        catch (DomainException) { return false; }
    }
}
