using Microsoft.EntityFrameworkCore;
using MovieReservationSystem.Core.Entities;

namespace MovieReservationSystem.Infrastructure.Persistence;

public class MovieReservationDbContext : DbContext
{
    public MovieReservationDbContext(DbContextOptions<MovieReservationDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Cinema> Cinemas => Set<Cinema>();
    public DbSet<Hall> Halls => Set<Hall>();
    public DbSet<Seat> Seats => Set<Seat>();
    public DbSet<Movie> Movies => Set<Movie>();
    public DbSet<Genre> Genres => Set<Genre>();
    public DbSet<MovieGenre> MovieGenres => Set<MovieGenre>();
    public DbSet<MovieAvailability> MovieAvailabilities => Set<MovieAvailability>();
    public DbSet<Showtime> Showtimes => Set<Showtime>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<ReservationSeat> ReservationSeats => Set<ReservationSeat>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<BookingAttempt> BookingAttempts => Set<BookingAttempt>();
    public DbSet<NotificationOutbox> NotificationOutboxes => Set<NotificationOutbox>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(e =>
        {
            e.HasIndex(u => u.Username).IsUnique();
            e.HasIndex(u => u.Email).IsUnique();
        });

        modelBuilder.Entity<MovieGenre>(e =>
        {
            e.HasKey(mg => new { mg.MovieId, mg.GenreId });
            e.HasOne(mg => mg.Movie).WithMany(m => m.MovieGenres).HasForeignKey(mg => mg.MovieId);
            e.HasOne(mg => mg.Genre).WithMany(g => g.MovieGenres).HasForeignKey(mg => mg.GenreId);
        });

        modelBuilder.Entity<Hall>(e =>
        {
            e.HasOne(h => h.Cinema).WithMany(c => c.Halls).HasForeignKey(h => h.CinemaId);
        });

        modelBuilder.Entity<MovieAvailability>(e =>
        {
            e.HasKey(a => new { a.MovieId, a.CinemaId });
            e.HasOne(a => a.Movie).WithMany(m => m.Availabilities).HasForeignKey(a => a.MovieId);
            e.HasOne(a => a.Cinema).WithMany(c => c.MovieAvailabilities).HasForeignKey(a => a.CinemaId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Seat>(e =>
        {
            e.HasOne(s => s.Hall).WithMany(h => h.Seats).HasForeignKey(s => s.HallId);
        });

        modelBuilder.Entity<Showtime>(e =>
        {
            e.Property(s => s.Price).HasPrecision(18, 2);
            e.HasOne(s => s.Movie).WithMany(m => m.Showtimes).HasForeignKey(s => s.MovieId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(s => s.Hall).WithMany().HasForeignKey(s => s.HallId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Reservation>(e =>
        {
            e.HasOne(r => r.User).WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(r => r.Showtime).WithMany().HasForeignKey(r => r.ShowtimeId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ReservationSeat>(e =>
        {
            e.Property(rs => rs.PriceLocked).HasPrecision(18, 2);
            e.HasOne(rs => rs.Reservation).WithMany(r => r.Seats).HasForeignKey(rs => rs.ReservationId);
            e.HasOne(rs => rs.Seat).WithMany().HasForeignKey(rs => rs.SeatId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(rs => rs.Showtime).WithMany().HasForeignKey(rs => rs.ShowtimeId).OnDelete(DeleteBehavior.Restrict);

            // A2/A3/D12 at the database layer: at most one ACTIVE hold per physical
            // seat per showtime. Released (Cancelled/Expired/ShowtimeCancelled) rows
            // are filtered out, so the same seat can be re-booked later (C24, D6).
            e.HasIndex(rs => new { rs.SeatId, rs.ShowtimeId })
                .IsUnique()
                .HasFilter("[ReleasedAt] IS NULL")
                .HasDatabaseName("IX_ReservationSeats_ActiveSeatPerShowtime");
        });

        modelBuilder.Entity<BookingAttempt>(e =>
        {
            e.Property(ba => ba.SeatLabels).HasMaxLength(500);
            e.HasOne(ba => ba.User).WithMany().HasForeignKey(ba => ba.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(ba => ba.Showtime).WithMany().HasForeignKey(ba => ba.ShowtimeId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(ba => ba.ReservationId);
        });

        modelBuilder.Entity<Payment>(e =>
        {
            e.Property(p => p.Amount).HasPrecision(18, 2);
            e.Property(p => p.RefundedAmount).HasPrecision(18, 2);
            e.Property(p => p.ReceiptNumber).HasMaxLength(100);
            e.Property(p => p.Note).HasMaxLength(500);
            e.Property(p => p.FailureReason).HasMaxLength(500);
            e.Property(p => p.RefundReason).HasMaxLength(500);
            e.Property(p => p.RefundStatus).HasMaxLength(24);
            e.Property(p => p.ProviderRefundId).HasMaxLength(100);
            e.Property(p => p.RefundError).HasMaxLength(500);
            e.HasIndex(p => new { p.RefundStatus, p.RefundRetryAt });
            e.Property(p => p.GatewayPaymentId).HasMaxLength(100);
            e.Property(p => p.DisputeStatus).HasMaxLength(24);
            e.Property(p => p.DisputeReason).HasMaxLength(500);
            e.HasIndex(p => p.GatewayPaymentId);
            e.HasOne(p => p.Reservation).WithMany().HasForeignKey(p => p.ReservationId);
            e.HasOne(p => p.RecordedByUser).WithMany().HasForeignKey(p => p.RecordedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<NotificationOutbox>(e =>
        {
            e.Property(n => n.Type).HasMaxLength(100);
            e.Property(n => n.Recipient).HasMaxLength(256);
            e.Property(n => n.Subject).HasMaxLength(300);
            e.Property(n => n.Body).HasMaxLength(4000);
            e.Property(n => n.LastError).HasMaxLength(500);
            e.HasIndex(n => new { n.Status, n.CreatedAt });
        });
    }
}