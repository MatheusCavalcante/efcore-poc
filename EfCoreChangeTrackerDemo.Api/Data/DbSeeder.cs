using EfCoreChangeTrackerDemo.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace EfCoreChangeTrackerDemo.Api.Data;

public class DbSeeder
{
    private readonly AppDbContext _context;

    public DbSeeder(AppDbContext context)
    {
        _context = context;
    }

    public async Task SeedAsync()
    {
        if (await _context.Customers.AnyAsync())
            return;

        var customers = new List<Customer>
        {
            new()
            {
                Name = "Alice",
                Email = "alice@example.com",
                Orders = new List<Order>
                {
                    new() { CreatedAt = DateTime.UtcNow.AddDays(-10), Total = 150.0m },
                    new() { CreatedAt = DateTime.UtcNow.AddDays(-5), Total = 200.0m }
                }
            },
            new()
            {
                Name = "Bob",
                Email = "bob@example.com",
                Orders = new List<Order>
                {
                    new() { CreatedAt = DateTime.UtcNow.AddDays(-2), Total = 350.0m },
                }
            }
        };

        await _context.Customers.AddRangeAsync(customers);
        await _context.SaveChangesAsync();
    }
}
