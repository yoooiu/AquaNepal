using System.Security.Claims;
using AquaNepal.Web.Models.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace AquaNepal.Web.Data;

/// <summary>
/// The single EF Core database context for AquaNepal.
/// Business entities (customers, aquariums, products, invoices...) are added
/// here phase by phase, so each module ships with its own migration.
/// </summary>
public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    private readonly IHttpContextAccessor? _httpContextAccessor;

    public ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options,
        IHttpContextAccessor? httpContextAccessor = null)
        : base(options)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public DbSet<Customer> Customers => Set<Customer>();

    public DbSet<Service> Services => Set<Service>();

    public DbSet<Appointment> Appointments => Set<Appointment>();

    public DbSet<Feedback> Feedback => Set<Feedback>();

    public DbSet<ProductCategory> ProductCategories => Set<ProductCategory>();

    public DbSet<Product> Products => Set<Product>();

    public DbSet<StockMovement> StockMovements => Set<StockMovement>();

    public DbSet<Order> Orders => Set<Order>();

    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    public DbSet<OrderStatusHistory> OrderStatusHistoryEntries => Set<OrderStatusHistory>();

    public DbSet<MaintenancePlan> MaintenancePlans => Set<MaintenancePlan>();

    public DbSet<ContentEntry> ContentEntries => Set<ContentEntry>();

    public DbSet<ProductReview> ProductReviews => Set<ProductReview>();

    public DbSet<QuoteRequest> QuoteRequests => Set<QuoteRequest>();

    public DbSet<StockAlert> StockAlerts => Set<StockAlert>();

    public DbSet<AdminAuditEntry> AdminAuditEntries => Set<AdminAuditEntry>();

    /// <summary>
    /// Records one audit row for every change a signed-in staff member saves.
    /// Public submissions have no authenticated user and are not logged here.
    /// </summary>
    public override async Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        var audits = BuildAuditEntries();

        if (audits.Count > 0)
        {
            base.AddRange(audits);
        }

        return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        var audits = BuildAuditEntries();

        if (audits.Count > 0)
        {
            base.AddRange(audits);
        }

        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    private List<AdminAuditEntry> BuildAuditEntries()
    {
        var user = _httpContextAccessor?.HttpContext?.User;

        if (user?.Identity?.IsAuthenticated != true)
        {
            return new List<AdminAuditEntry>();
        }

        var audits = new List<AdminAuditEntry>();

        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.Entity is AdminAuditEntry || entry.State is not (
                EntityState.Added or EntityState.Modified or EntityState.Deleted))
            {
                continue;
            }

            var entityType = entry.Entity.GetType().Name;
            var identifier = Identifier(entry);
            var action = entry.State switch
            {
                EntityState.Added => LedgerAction.Create,
                EntityState.Modified => LedgerAction.Update,
                _ => LedgerAction.Delete
            };

            var summary = action switch
            {
                LedgerAction.Create => $"Created {entityType}{(identifier is null ? string.Empty : $" '{identifier}'")}",
                LedgerAction.Delete => $"Deleted {entityType}{(identifier is null ? string.Empty : $" '{identifier}'")}",
                _ => $"Updated {entityType}: " + string.Join(", ", ChangedProperties(entry))
            };

            if (summary.Length > 1000)
            {
                summary = summary[..1000];
            }

            audits.Add(new AdminAuditEntry
            {
                UserId = user.FindFirstValue(ClaimTypes.NameIdentifier),
                UserName = user.Identity.Name,
                Action = action,
                EntityType = entityType,
                EntityId = EntryId(entry),
                Summary = summary,
                CreatedAt = DateTime.UtcNow
            });
        }

        return audits;
    }

    private static IEnumerable<string> ChangedProperties(EntityEntry entry) =>
        entry.Properties
            .Where(property => property.IsModified)
            .Select(property => property.Metadata.Name)
            .Where(name => name is not ("UpdatedAt" or "CreatedAt" or "PaidAt"))
            .Distinct();

    private static int? EntryId(EntityEntry entry)
    {
        var property = entry.Properties.FirstOrDefault(item => item.Metadata.Name == "Id");
        var value = property?.CurrentValue;
        return value is int id && id > 0 ? id : null;
    }

    /// <summary>A human label such as a product name, pulled from common properties.</summary>
    private static string? Identifier(EntityEntry entry)
    {
        foreach (var name in new[] { "Name", "Title", "ReferenceNumber", "Frequency", "Question", "FullName" })
        {
            var property = entry.Properties.FirstOrDefault(item => item.Metadata.Name == name);
            var value = property?.CurrentValue as string;

            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Length > 80 ? value[..80] : value;
            }
        }

        return null;
    }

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

        builder.Entity<ProductCategory>(entity =>
        {
            entity.Property(category => category.Name).HasMaxLength(80).IsRequired();
            entity.Property(category => category.Slug).HasMaxLength(90).IsRequired();
            entity.Property(category => category.Icon).HasMaxLength(60).IsRequired();

            entity.HasIndex(category => category.Slug).IsUnique();
        });

        builder.Entity<Product>(entity =>
        {
            entity.Property(product => product.Name).HasMaxLength(150).IsRequired();
            entity.Property(product => product.Slug).HasMaxLength(160).IsRequired();
            entity.Property(product => product.Price).HasPrecision(18, 2);
            entity.Property(product => product.Description).HasMaxLength(2000).IsRequired();

            entity.HasIndex(product => product.Slug).IsUnique();
            entity.HasIndex(product => new { product.IsActive, product.CategoryId });
            entity.HasIndex(product => product.StockQuantity);

            entity.HasOne(product => product.Category)
                .WithMany(category => category.Products)
                .HasForeignKey(product => product.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<StockMovement>(entity =>
        {
            entity.Property(movement => movement.UnitCost).HasPrecision(18, 2);
            entity.HasIndex(movement => new { movement.ProductId, movement.CreatedAt });

            // A ledger that outlives the product is useless, but stock history
            // must not disappear with a product still on sale, so deleting is
            // restricted and products are paused instead.
            entity.HasOne(movement => movement.Product)
                .WithMany(product => product.StockMovements)
                .HasForeignKey(movement => movement.ProductId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Order>(entity =>
        {
            entity.Property(order => order.ReferenceNumber).HasMaxLength(30).IsRequired();
            entity.Property(order => order.Total).HasPrecision(18, 2);

            entity.HasIndex(order => order.ReferenceNumber).IsUnique();
            entity.HasIndex(order => new { order.Status, order.CreatedAt });

            entity.HasOne(order => order.Customer)
                .WithMany()
                .HasForeignKey(order => order.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<MaintenancePlan>(entity =>
        {
            entity.Property(plan => plan.Frequency).HasMaxLength(40).IsRequired();
            entity.Property(plan => plan.Title).HasMaxLength(100).IsRequired();
            entity.Property(plan => plan.Description).HasMaxLength(300).IsRequired();
            entity.Property(plan => plan.PriceText).HasMaxLength(60).IsRequired();

            entity.HasIndex(plan => new { plan.SortOrder, plan.Id });

        });

        builder.Entity<Appointment>(entity =>
        {
            entity.HasOne(appointment => appointment.MaintenancePlan)
                .WithMany()
                .HasForeignKey(appointment => appointment.MaintenancePlanId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<Order>(entity =>
        {
            entity.Property(order => order.DeliveryFee).HasPrecision(18, 2);
            entity.HasIndex(order => new { order.IsPaid, order.CreatedAt });
        });

        builder.Entity<OrderStatusHistory>(entity =>
        {
            entity.ToTable("OrderStatusHistory");
            entity.Property(history => history.Note).HasMaxLength(500);
            entity.Property(history => history.ChangedByUserId).HasMaxLength(450);
            entity.Property(history => history.ChangedByName).HasMaxLength(150);

            entity.HasIndex(history => new { history.OrderId, history.ChangedAt });

            entity.HasOne(history => history.Order)
                .WithMany(order => order.StatusHistory)
                .HasForeignKey(history => history.OrderId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ContentEntry>(entity =>
        {
            entity.Property(entry => entry.Title).HasMaxLength(150).IsRequired();
            entity.Property(entry => entry.Body).HasMaxLength(2000).IsRequired();
            entity.Property(entry => entry.ImagePath).HasMaxLength(300);
            entity.Property(entry => entry.Author).HasMaxLength(120);
            entity.Property(entry => entry.AuthorRole).HasMaxLength(120);

            entity.HasIndex(entry => new { entry.Kind, entry.IsPublished, entry.SortOrder });
        });

        builder.Entity<ProductReview>(entity =>
        {
            entity.Property(review => review.Name).HasMaxLength(100).IsRequired();
            entity.Property(review => review.Comment).HasMaxLength(1000).IsRequired();
            entity.HasIndex(review => new { review.ProductId, review.IsApproved, review.CreatedAt });

            entity.HasOne(review => review.Product)
                .WithMany()
                .HasForeignKey(review => review.ProductId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<QuoteRequest>(entity =>
        {
            entity.Property(quote => quote.ReferenceNumber).HasMaxLength(30).IsRequired();
            entity.Property(quote => quote.FullName).HasMaxLength(150).IsRequired();
            entity.Property(quote => quote.PhoneNumber).HasMaxLength(20).IsRequired();
            entity.Property(quote => quote.Email).HasMaxLength(256);
            entity.Property(quote => quote.City).HasMaxLength(80).IsRequired();
            entity.Property(quote => quote.ProjectType).HasMaxLength(120);
            entity.Property(quote => quote.Dimensions).HasMaxLength(120);
            entity.Property(quote => quote.BudgetRange).HasMaxLength(60);
            entity.Property(quote => quote.Details).HasMaxLength(1500).IsRequired();
            entity.Property(quote => quote.AdminNotes).HasMaxLength(1000);

            entity.HasIndex(quote => quote.ReferenceNumber).IsUnique();
            entity.HasIndex(quote => new { quote.Status, quote.CreatedAt });
        });

        builder.Entity<StockAlert>(entity =>
        {
            entity.Property(alert => alert.Email).HasMaxLength(256);
            entity.Property(alert => alert.Phone).HasMaxLength(20);
            entity.HasIndex(alert => new { alert.ProductId, alert.NotifiedAt });

            entity.HasOne(alert => alert.Product)
                .WithMany()
                .HasForeignKey(alert => alert.ProductId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<AdminAuditEntry>(entity =>
        {
            entity.Property(entry => entry.UserName).HasMaxLength(150);
            entity.Property(entry => entry.EntityType).HasMaxLength(100).IsRequired();
            entity.Property(entry => entry.Summary).HasMaxLength(1000).IsRequired();

            entity.HasIndex(entry => entry.CreatedAt);
            entity.HasIndex(entry => new { entry.EntityType, entry.EntityId });
        });

        builder.Entity<OrderItem>(entity =>
        {
            entity.Property(item => item.ProductName).HasMaxLength(150).IsRequired();
            entity.Property(item => item.UnitPrice).HasPrecision(18, 2);
            entity.Property(item => item.LineTotal).HasPrecision(18, 2);

            entity.HasOne(item => item.Order)
                .WithMany(order => order.Items)
                .HasForeignKey(item => item.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(item => item.Product)
                .WithMany(product => product.OrderItems)
                .HasForeignKey(item => item.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
