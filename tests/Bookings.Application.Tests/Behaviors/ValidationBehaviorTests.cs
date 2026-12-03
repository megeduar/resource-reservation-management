using Bookings.Application.Behaviors;
using Bookings.Application.Bookings.Commands;
using Bookings.Application.Bookings.Models;
using Bookings.Application.Bookings.Queries;
using FluentValidation;
using Xunit;

namespace Bookings.Application.Tests.Behaviors;

public sealed class ValidationBehaviorTests
{
    [Fact]
    public async Task Invalid_command_reports_errors_by_field_and_does_not_invoke_the_handler()
    {
        var clock = new TestClock();
        var request = new CreateBookingCommand(" ", new CustomerDto(" ", "invalid"),
            BookingTestData.Now.AddHours(-1), BookingTestData.Now.AddHours(-1));
        var behavior = new ValidationBehavior<CreateBookingCommand, BookingDto>([new CreateBookingCommandValidator(clock)]);
        var invoked = false;

        var exception = await Assert.ThrowsAsync<ValidationException>(() => behavior.Handle(request, () =>
        {
            invoked = true;
            return Task.FromResult<BookingDto>(null!);
        }, default));

        Assert.False(invoked);
        var fields = exception.Errors.Select(error => error.PropertyName).ToHashSet();
        foreach (var field in new[] { "ResourceId", "Customer.Name", "Customer.Email", "Start", "End" })
            Assert.Contains(field, fields);
    }

    [Fact]
    public async Task Valid_command_invokes_the_handler_and_preserves_its_response()
    {
        var clock = new TestClock();
        var booking = BookingTestData.Create(clock);
        var expected = BookingDto.From(booking);
        var request = new CreateBookingCommand(expected.ResourceId, expected.Customer, expected.Start, expected.End);
        var behavior = new ValidationBehavior<CreateBookingCommand, BookingDto>([new CreateBookingCommandValidator(clock)]);

        var result = await behavior.Handle(request, () => Task.FromResult(expected), default);

        Assert.Same(expected, result);
    }

    [Theory]
    [InlineData(0, 20, BookingSort.StartAscending, "Page")]
    [InlineData(1, 101, BookingSort.StartAscending, "PageSize")]
    [InlineData(int.MaxValue, 100, BookingSort.StartAscending, "Page")]
    [InlineData(1, 20, (BookingSort)999, "Sort")]
    public async Task Invalid_pagination_or_sort_is_rejected_before_reading(
        int page, int pageSize, BookingSort sort, string field)
    {
        var request = new GetBookingsQuery(Page: page, PageSize: pageSize, Sort: sort);
        var behavior = new ValidationBehavior<GetBookingsQuery, PagedResult<BookingDto>>([new GetBookingsQueryValidator()]);

        var exception = await Assert.ThrowsAsync<ValidationException>(() => behavior.Handle(
            request, () => throw new InvalidOperationException("The read handler must not run."), default));

        Assert.Contains(exception.Errors, error => error.PropertyName == field);
    }
}
