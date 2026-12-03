using Bookings.Application.Abstractions.Persistence;
using Bookings.Application.Bookings.Models;
using Bookings.Domain.Bookings;
using FluentValidation;
using MediatR;

namespace Bookings.Application.Bookings.Queries;

public sealed record GetBookingsQuery(
    string? ResourceId = null,
    DateTimeOffset? From = null,
    DateTimeOffset? To = null,
    int Page = 1,
    int PageSize = 20,
    BookingSort Sort = BookingSort.StartAscending) : IRequest<PagedResult<BookingDto>>;

public sealed class GetBookingsQueryHandler(IBookingReadService reader)
    : IRequestHandler<GetBookingsQuery, PagedResult<BookingDto>>
{
    public Task<PagedResult<BookingDto>> Handle(GetBookingsQuery request, CancellationToken cancellationToken) =>
        reader.GetAsync(new BookingListCriteria(
            request.ResourceId is null ? null : new ResourceId(request.ResourceId),
            request.From?.ToUniversalTime(),
            request.To?.ToUniversalTime(),
            request.Page,
            request.PageSize,
            request.Sort), cancellationToken);
}

public sealed class GetBookingsQueryValidator : AbstractValidator<GetBookingsQuery>
{
    public GetBookingsQueryValidator()
    {
        RuleFor(query => query.ResourceId).NotEmpty().When(query => query.ResourceId is not null)
            .WithErrorCode("resource.invalid_id");
        RuleFor(query => query.Page).Cascade(CascadeMode.Stop)
            .GreaterThan(0).WithErrorCode("pagination.invalid_page")
            .Must((query, page) => ((long)page - 1) * query.PageSize <= int.MaxValue)
            .WithMessage("The requested page is too large.").WithErrorCode("pagination.invalid_page");
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100).WithErrorCode("pagination.invalid_page_size");
        RuleFor(query => query.Sort).IsInEnum().WithErrorCode("booking.invalid_sort");
        RuleFor(query => query.To)
            .Must((query, to) => !query.From.HasValue || !to.HasValue || query.From.Value < to.Value)
            .WithMessage("To must be after From.").WithErrorCode("booking.invalid_date_range");
    }
}
