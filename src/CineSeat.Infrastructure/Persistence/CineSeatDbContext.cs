using CineSeat.Domain.Entities;
using CineSeat.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CineSeat.Infrastructure.Persistence;

public class CineSeatDbContext : DbContext
{
    public DbSet<Film> Films => Set<Film>();

    public DbSet<Hall> Halls => Set<Hall>();

    public DbSet<Seat> Seats => Set<Seat>();

    public DbSet<Customer> Customers => Set<Customer>();

    public DbSet<Screening> Screenings => Set<Screening>();

    public DbSet<Ticket> Tickets => Set<Ticket>();

    public CineSeatDbContext(DbContextOptions<CineSeatDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        ConfigureFilm(modelBuilder);
        ConfigureHall(modelBuilder);
        ConfigureSeat(modelBuilder);
        ConfigureCustomer(modelBuilder);
        ConfigureScreening(modelBuilder);
        ConfigureTicket(modelBuilder);
    }

    private static void ConfigureFilm(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Film>(entity =>
        {
            entity.ToTable("Films");
            entity.HasKey(f => f.Id);

            entity.Property(f => f.Title).IsRequired().HasMaxLength(200);
            entity.Property(f => f.Subtitle).HasMaxLength(200);
            entity.Property(f => f.Description).IsRequired().HasMaxLength(2000);
            entity.Property(f => f.Genres).IsRequired().HasMaxLength(250);
            entity.Property(f => f.Director).IsRequired().HasMaxLength(150);
            entity.Property(f => f.Cast).IsRequired().HasMaxLength(500);
            entity.Property(f => f.ImdbRating).HasPrecision(4, 1);
            entity.Property(f => f.PosterPath).HasMaxLength(500);
            entity.Property(f => f.TrailerUrl).HasMaxLength(500);

            entity.Ignore(f => f.FormattedDuration);

            entity.Metadata
                .FindNavigation(nameof(Film.Screenings))!
                .SetPropertyAccessMode(PropertyAccessMode.Field);
        });
    }

    private static void ConfigureHall(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Hall>(entity =>
        {
            entity.ToTable("Halls");
            entity.HasKey(h => h.Id);

            entity.Property(h => h.Name).IsRequired().HasMaxLength(150);
            entity.Property(h => h.Format).IsRequired().HasMaxLength(100);
            entity.Property(h => h.Description).HasMaxLength(1000);
            entity.Property(h => h.PriceMultiplier).HasPrecision(10, 2);

            entity.HasIndex(h => h.Name).IsUnique();
            entity.Ignore(h => h.TotalCapacity);

            entity.HasMany(h => h.Seats)
                .WithOne(s => s.Hall)
                .HasForeignKey(s => s.HallId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.Metadata
                .FindNavigation(nameof(Hall.Seats))!
                .SetPropertyAccessMode(PropertyAccessMode.Field);

            entity.Metadata
                .FindNavigation(nameof(Hall.Screenings))!
                .SetPropertyAccessMode(PropertyAccessMode.Field);
        });
    }

    private static void ConfigureSeat(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Seat>(entity =>
        {
            entity.ToTable("Seats");
            entity.HasKey(s => s.Id);

            entity.Property(s => s.RowLabel).IsRequired().HasMaxLength(2);
            entity.Property(s => s.SeatNumber).IsRequired();
            entity.Property(s => s.Category).IsRequired().HasConversion<int>();

            entity.Ignore(s => s.SeatCode);

            entity.HasIndex(s => new { s.HallId, s.RowLabel, s.SeatNumber })
                .IsUnique();
        });
    }

    private static void ConfigureCustomer(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Customer>(entity =>
        {
            entity.ToTable("Customers");
            entity.HasKey(c => c.Id);

            entity.Property(c => c.FullName).IsRequired().HasMaxLength(150);
            entity.Property(c => c.Email).IsRequired().HasMaxLength(200);
            entity.Property(c => c.PhoneNumber).IsRequired().HasMaxLength(30);

            entity.HasIndex(c => c.Email).IsUnique();

            entity.Metadata
                .FindNavigation(nameof(Customer.Tickets))!
                .SetPropertyAccessMode(PropertyAccessMode.Field);
        });
    }

    private static void ConfigureScreening(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Screening>(entity =>
        {
            entity.ToTable("Screenings");
            entity.HasKey(s => s.Id);

            entity.Property(s => s.BaseStandardPrice).HasPrecision(10, 2);
            entity.Property(s => s.BaseVipPrice).HasPrecision(10, 2);
            entity.Property(s => s.HallPriceMultiplier).HasPrecision(10, 2);

            entity.HasOne(s => s.Film)
                .WithMany(f => f.Screenings)
                .HasForeignKey(s => s.FilmId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(s => s.Hall)
                .WithMany(h => h.Screenings)
                .HasForeignKey(s => s.HallId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(s => new { s.HallId, s.StartTime });

            entity.Metadata
                .FindNavigation(nameof(Screening.Tickets))!
                .SetPropertyAccessMode(PropertyAccessMode.Field);
        });
    }

    private static void ConfigureTicket(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Ticket>(entity =>
        {
            entity.ToTable("Tickets");
            entity.HasKey(t => t.Id);

            entity.Property(t => t.PnrCode).IsRequired().HasMaxLength(16);
            entity.Property(t => t.TicketType).IsRequired().HasConversion<int>();
            entity.Property(t => t.Status).IsRequired().HasConversion<int>();
            entity.Property(t => t.UnitBasePrice).HasPrecision(10, 2);
            entity.Property(t => t.DiscountAmount).HasPrecision(10, 2);
            entity.Property(t => t.FinalPrice).HasPrecision(10, 2);

            entity.HasIndex(t => t.PnrCode).IsUnique();

            // Aynı seans ve aynı koltuk için iptal edilmemiş (Status <> Cancelled = 3)
            // biletlerde çift satışı veritabanı seviyesinde kesin olarak engeller.
            entity.HasIndex(t => new { t.ScreeningId, t.SeatId })
                .IsUnique()
                .HasFilter($"\"Status\" <> {(int)TicketStatus.Cancelled}");

            entity.HasOne(t => t.Screening)
                .WithMany(s => s.Tickets)
                .HasForeignKey(t => t.ScreeningId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(t => t.Seat)
                .WithMany()
                .HasForeignKey(t => t.SeatId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(t => t.Customer)
                .WithMany(c => c.Tickets)
                .HasForeignKey(t => t.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
