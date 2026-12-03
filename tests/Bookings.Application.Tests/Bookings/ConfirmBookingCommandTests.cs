using Bookings.Application.Abstractions.Persistence;
using Bookings.Application.Bookings;
using Bookings.Application.Bookings.Commands;
using Bookings.Domain.Bookings;
using Bookings.Domain.Common;
using Xunit;

namespace Bookings.Application.Tests.Bookings;

public sealed class ConfirmBookingCommandTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Confirmation_commits_once_only_when_there_is_no_overlap(bool overlaps)
    {
        var clock = new TestClock();
        var booking = BookingTestData.Create(clock);
        booking.ClearDomainEvents();
        var repository = new StubRepository { Booking = booking, Overlaps = overlaps };
        var unitOfWork = new RecordingUnitOfWork();
        var handler = new ConfirmBookingCommandHandler(repository, unitOfWork, clock);

        if (overlaps)
        {
            var exception = await Assert.ThrowsAsync<DomainException>(() =>
                handler.Handle(new ConfirmBookingCommand(booking.Id.Value), default));
            Assert.Equal("booking.overlap", exception.Code);
            Assert.Equal(BookingStatus.Pending, booking.Status);
            Assert.Empty(booking.DomainEvents);
            Assert.Equal(0, unitOfWork.Commits);
        }
        else
        {
            var result = await handler.Handle(new ConfirmBookingCommand(booking.Id.Value), default);
            Assert.Equal(booking.Id.Value, result.Id);
            Assert.Equal("Confirmed", result.Status);
            Assert.Equal(1, unitOfWork.Commits);
        }
    }

    [Fact]
    public async Task Missing_booking_returns_a_typed_error_without_checking_overlaps_or_committing()
    {
        var repository = new StubRepository();
        var unitOfWork = new RecordingUnitOfWork();
        var handler = new ConfirmBookingCommandHandler(repository, unitOfWork, new TestClock());
        var id = Guid.NewGuid();

        var exception = await Assert.ThrowsAsync<BookingNotFoundException>(() =>
            handler.Handle(new ConfirmBookingCommand(id), default));

        Assert.Equal(id, exception.BookingId);
        Assert.Equal("booking.not_found", exception.Code);
        Assert.Equal(0, repository.OverlapChecks);
        Assert.Equal(0, unitOfWork.Commits);
    }

    private sealed class StubRepository : IBookingRepository
    {
        public Booking? Booking { get; init; }
        public bool Overlaps { get; init; }
        public int OverlapChecks { get; private set; }

        public Task<Booking?> GetByIdAsync(BookingId id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Booking);

        public Task AddAsync(Booking booking, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> AnyAsync(ISpecification<Booking> specification, CancellationToken cancellationToken = default)
        {
            OverlapChecks++;
            return Task.FromResult(Overlaps);
        }
    }

    private sealed class RecordingUnitOfWork : IUnitOfWork
    {
        public int Commits { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            Commits++;
            return Task.FromResult(1);
        }
    }
}
