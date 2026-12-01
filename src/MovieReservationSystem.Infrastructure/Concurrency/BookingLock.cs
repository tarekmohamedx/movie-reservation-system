using Microsoft.EntityFrameworkCore;
using MovieReservationSystem.Infrastructure.Persistence;

namespace MovieReservationSystem.Infrastructure.Concurrency;

/// <summary>One transaction-owned SQL lock for all booking state writers. Deliberately
/// coarse for this demo; scale by showtime only after preserving a single lock order.</summary>
public static class BookingLock
{
    public static Task AcquireAsync(MovieReservationDbContext db, CancellationToken ct) =>
        db.Database.ExecuteSqlRawAsync("""
            DECLARE @result int;
            EXEC @result = sp_getapplock @Resource=N'TheaterSeat.BookingState',
                @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=15000;
            IF @result < 0 THROW 51000, 'Booking state is busy. Retry the request.', 1;
            """, ct);
}
