using EfCoreChangeTrackerDemo.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EfCoreChangeTrackerDemo.Api.Data;

public class AppDbContext : DbContext
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Order> Orders => Set<Order>();

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Customer
        modelBuilder.Entity<Customer>(entity =>
        {
            entity.ToTable("Customers");

            entity.HasKey(c => c.Id);

            entity.Property(c => c.Id)
                  .ValueGeneratedOnAdd();

            entity.Property(c => c.Name)                  
                  .HasMaxLength(200);

            entity.Property(c => c.Email)
                  .IsRequired()
                  .HasMaxLength(255);

            entity.HasIndex(c => c.Email)
                  .IsUnique();

            entity.HasMany(c => c.Orders)
                  .WithOne(o => o.Customer)
                  .HasForeignKey(o => o.CustomerId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // Order
        modelBuilder.Entity<Order>(entity =>
        {
            entity.ToTable("Orders");

            entity.HasKey(o => o.Id);

            entity.Property(o => o.Id)
                  .ValueGeneratedOnAdd();

            entity.Property(o => o.CreatedAt)
                  .IsRequired();

            entity.Property(o => o.Total)
                  .HasColumnType("decimal(10,2)")
                  .IsRequired();

            entity.Property(o => o.CustomerId)
                  .IsRequired();

            entity.HasIndex(o => o.CustomerId);
        });
    }
}
