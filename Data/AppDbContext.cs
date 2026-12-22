using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VehicleApi.Entities;

namespace VehicleApi.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Dealership> Dealerships => Set<Dealership>();
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Appointment> Appointments => Set<Appointment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        var dealership = modelBuilder.Entity<Dealership>();
        dealership.ToTable("Dealerships");
        dealership.HasKey(d => d.Id);
        Id(dealership.Property(d => d.Id)).ValueGeneratedNever();
        String(dealership.Property(d => d.Name), 150).IsRequired();
        String(dealership.Property(d => d.TimeZoneId), 100).IsRequired();

        var vehicle = modelBuilder.Entity<Vehicle>();
        vehicle.ToTable("Vehicles");
        vehicle.HasKey(v => v.Id);
        Id(vehicle.Property(v => v.Id)).ValueGeneratedNever();
        Id(vehicle.Property(v => v.DealershipId)).IsRequired();
        String(vehicle.Property(v => v.Brand), 80).IsRequired();
        String(vehicle.Property(v => v.Model), 100).IsRequired();
        String(vehicle.Property(v => v.Code), 30).IsRequired();
        vehicle.Property(v => v.IsAvailable).HasConversion<int>().HasColumnType("NUMBER(1)");
        vehicle.HasOne(v => v.Dealership).WithMany().HasForeignKey(v => v.DealershipId)
            .OnDelete(DeleteBehavior.Restrict);
        vehicle.HasAlternateKey(v => new { v.Id, v.DealershipId });
        vehicle.HasIndex(v => new { v.DealershipId, v.Code }).IsUnique();

        var customer = modelBuilder.Entity<Customer>();
        customer.ToTable("Customers");
        customer.HasKey(c => c.Id);
        Id(customer.Property(c => c.Id)).ValueGeneratedNever();
        String(customer.Property(c => c.Name), 150).IsRequired();
        String(customer.Property(c => c.Phone), 20);
        String(customer.Property(c => c.Email), 254);

        var appointment = modelBuilder.Entity<Appointment>();
        appointment.ToTable("Appointments");
        appointment.HasKey(a => a.Id);
        Id(appointment.Property(a => a.Id)).ValueGeneratedNever();
        Id(appointment.Property(a => a.DealershipId)).IsRequired();
        Id(appointment.Property(a => a.VehicleId)).IsRequired();
        Id(appointment.Property(a => a.CustomerId)).IsRequired();
        appointment.Property(a => a.StartUtc).HasColumnType("TIMESTAMP(6)");
        appointment.Property(a => a.EndUtc).HasColumnType("TIMESTAMP(6)");
        appointment.Property(a => a.CreatedAtUtc).HasColumnType("TIMESTAMP(6)");
        appointment.Property(a => a.CancelledAtUtc).HasColumnType("TIMESTAMP(6)");
        appointment.Property(a => a.Status).HasConversion<string>()
            .HasMaxLength(12).IsUnicode(false);
        String(appointment.Property(a => a.CancellationReason), 500);
        appointment.HasIndex(a => new { a.VehicleId, a.Status, a.StartUtc });
        appointment.HasIndex(a => new { a.DealershipId, a.StartUtc });
        appointment.HasOne(a => a.Dealership).WithMany().HasForeignKey(a => a.DealershipId)
            .OnDelete(DeleteBehavior.Restrict);
        appointment.HasOne(a => a.Vehicle).WithMany()
            .HasForeignKey(a => new { a.VehicleId, a.DealershipId })
            .HasPrincipalKey(v => new { v.Id, v.DealershipId }).OnDelete(DeleteBehavior.Restrict);
        appointment.HasOne(a => a.Customer).WithMany().HasForeignKey(a => a.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static PropertyBuilder<string> Id(PropertyBuilder<string> property) => String(property, 36);

    private static PropertyBuilder<T> String<T>(PropertyBuilder<T> property, int length) =>
        property.HasMaxLength(length).IsUnicode(false);
}
