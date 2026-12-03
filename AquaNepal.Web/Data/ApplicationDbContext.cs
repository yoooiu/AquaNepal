using AquaNepal.Web.Models.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace AquaNepal.Web.Data;

/// <summary>
/// The single EF Core database context for AquaNepal.
/// Business entities (customers, aquariums, products, invoices...) are added
/// here phase by phase, so each module ships with its own migration.
/// </summary>
public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Customer> Customers => Set<Customer>();

    public DbSet<Service> Services => Set<Service>();

    public DbSet<Appointment> Appointments => Set<Appointment>();

    public DbSet<Feedback> Feedback => Set<Feedback>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(user => user.FullName).HasMaxLength(150).IsRequired();
            entity.HasIndex(user => user.IsActive);
        });

        builder.Entity<Customer>(entity =>
        {
            entity.Property(customer => customer.City).HasMaxLength(80).IsRequired();
            entity.Property(customer => customer.PhoneNumber).HasMaxLength(20).IsRequired();

            // Duplicate detection compares the normalised key, so it is indexed.
            entity.Property(customer => customer.PhoneNormalized).HasMaxLength(20).IsRequired();
            entity.HasIndex(customer => customer.PhoneNormalized);

            // Search filters on these columns; the index keeps the list fast.
            entity.HasIndex(customer => customer.PhoneNumber);
            entity.HasIndex(customer => customer.FullName);
        });

        builder.Entity<Service>(entity =>
        {
            entity.Property(service => service.BasePrice).HasPrecision(18, 2);
            entity.Property(service => service.Name).HasMaxLength(120).IsRequired();
            entity.Property(service => service.Slug).HasMaxLength(140).IsRequired();

            // The slug is how a service is addressed publicly, so it must be unique.
            entity.HasIndex(service => service.Slug).IsUnique();
            entity.HasIndex(service => service.Name);
        });

        builder.Entity<Appointment>(entity =>
        {
            entity.Property(appointment => appointment.ReferenceNumber).HasMaxLength(30).IsRequired();
            entity.Property(appointment => appointment.EstimatedCost).HasPrecision(18, 2);

            entity.HasIndex(appointment => appointment.ReferenceNumber).IsUnique();
            entity.HasIndex(appointment => new { appointment.AppointmentDate, appointment.Status });

            // The technician/day/start index makes the overlap check and the day
            // view cheap; it is not unique because two live slots can touch.
            entity.HasIndex(appointment => new
            {
                appointment.TechnicianId,
                appointment.AppointmentDate,
                appointment.StartTime
            });

            // History must survive: deleting a customer or a service is blocked
            // while appointments point at it, and a removed staff account merely
            // unassigns the visit.
            entity.HasOne(appointment => appointment.Customer)
                .WithMany()
                .HasForeignKey(appointment => appointment.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(appointment => appointment.Service)
                .WithMany(service => service.Appointments)
                .HasForeignKey(appointment => appointment.ServiceId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(appointment => appointment.Technician)
                .WithMany()
                .HasForeignKey(appointment => appointment.TechnicianId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<Feedback>(entity =>
        {
            entity.Property(feedback => feedback.FullName).HasMaxLength(150).IsRequired();
            entity.Property(feedback => feedback.PhoneNumber).HasMaxLength(20).IsRequired();
            entity.Property(feedback => feedback.Email).HasMaxLength(256);
            entity.Property(feedback => feedback.Message).HasMaxLength(1000).IsRequired();

            // The home page only ever reads published rows, newest first.
            entity.HasIndex(feedback => new { feedback.IsPublished, feedback.PublishedAt });
        });
    }
}
