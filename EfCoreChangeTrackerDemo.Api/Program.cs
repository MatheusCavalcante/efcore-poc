using EfCoreChangeTrackerDemo.Api.Data;
using EfCoreChangeTrackerDemo.Api.Entities;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
                      ?? "Server=localhost;Port=3306;Database=EfCoreChangeTrackerDemo;User=root;Password=root;SslMode=None;";

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString))
           .EnableSensitiveDataLogging()
           .LogTo(Console.WriteLine));

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddScoped<DbSeeder>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();

    var seeder = scope.ServiceProvider.GetRequiredService<DbSeeder>();
    await seeder.SeedAsync();
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapGet("/", () => Results.Redirect("/swagger"));

app.MapGet("/api/customers/tracking", async (AppDbContext ctx) =>
{
    var customers = await ctx.Customers
        .Include(c => c.Orders)
        .ToListAsync();

    var trackedCount = ctx.ChangeTracker.Entries().Count();

    return Results.Ok(new
    {
        Message = "Clientes carregados com tracking habilitado (padrão). Veja os logs SQL e o ChangeTracker.",
        TrackedEntries = trackedCount,
        Customers = customers.Select(c => new
        {
            c.Id,
            c.Name,
            c.Email,
            Orders = c.Orders.Select(o => new { o.Id, o.CreatedAt, o.Total })
        })
    });
})
.WithName("GetCustomersTracking")
.WithOpenApi();

app.MapGet("/api/customers/notracking", async (AppDbContext ctx) =>
{
    var customers = await ctx.Customers
        .AsNoTracking()
        .Include(c => c.Orders)
        .ToListAsync();

    var trackedCount = ctx.ChangeTracker.Entries().Count();

    return Results.Ok(new
    {
        Message = "Clientes carregados com AsNoTracking. Veja a diferença no ChangeTracker.",
        TrackedEntries = trackedCount,
        Customers = customers.Select(c => new
        {
            c.Id,
            c.Name,
            c.Email,
            Orders = c.Orders.Select(o => new { o.Id, o.CreatedAt, o.Total })
        })
    });
})
.WithName("GetCustomersNoTracking")
.WithOpenApi();

app.MapPost("/api/customers/{id:int}/change-email-bad", async (int id, ChangeEmailRequest request, AppDbContext ctx) =>
{
    var partialEntity = new Customer
    {
        Id = id,
        Email = request.NewEmail
    };

    ctx.Update(partialEntity);

    var entry = ctx.Entry(partialEntity);

    return Results.Ok(new
    {
        Message = "Demonstração de Update(entity) com entidade parcial marca TODAS as propriedades como Modified.",
        EntryState = entry.State.ToString(),
        Properties = entry.Properties.Select(p => new
        {
            Name = p.Metadata.Name,
            CurrentValue = p.CurrentValue,
            IsModified = p.IsModified
        })
    });
})
.WithName("ChangeEmailBad")
.WithOpenApi();

app.MapPost("/api/customers/{id:int}/change-email-good", async (int id, ChangeEmailRequest request, AppDbContext ctx) =>
{
    var entity = new Customer { Id = id };
    ctx.Attach(entity);
    entity.Email = request.NewEmail;

    ctx.Entry(entity).Property(c => c.Email).IsModified = true;

    await ctx.SaveChangesAsync();

    return Results.Ok(new
    {
        Message = "Email atualizado com segurança (Attach + Property.IsModified = true).",
        CustomerId = id,
        NewEmail = request.NewEmail
    });
})
.WithName("ChangeEmailGood")
.WithOpenApi();

app.MapGet("/api/customers/{id:int}/graph", async (int id, AppDbContext ctx) =>
{
    var customer = await ctx.Customers
        .Include(c => c.Orders)
        .FirstOrDefaultAsync(c => c.Id == id);

    if (customer == null)
        return Results.NotFound();

    var entriesBefore = ctx.ChangeTracker.Entries().Select(e => new
    {
        Type = e.Entity.GetType().Name,
        State = e.State.ToString()
    }).ToList();

    var firstOrder = customer.Orders.FirstOrDefault();
    if (firstOrder != null)
    {
        firstOrder.Total += 10m;
    }

    var entriesAfter = ctx.ChangeTracker.Entries().Select(e => new
    {
        Type = e.Entity.GetType().Name,
        State = e.State.ToString()
    }).ToList();

    await ctx.SaveChangesAsync();

    return Results.Ok(new
    {
        Message = "Cliente + pedidos rastreados. Veja estados antes/depois de alterar um pedido.",
        EntriesBefore = entriesBefore,
        EntriesAfter = entriesAfter,
        Customer = new
        {
            customer.Id,
            customer.Name,
            customer.Email,
            Orders = customer.Orders.Select(o => new { o.Id, o.CreatedAt, o.Total })
        }
    });
})
.WithName("CustomerGraphDemo")
.WithOpenApi();

app.MapPost("/api/orders/bulk-insert", async (BulkInsertRequest request, AppDbContext ctx) =>
{
    const int defaultCount = 500;
    var count = request.Count <= 0 ? defaultCount : request.Count;

    var customerId = await ctx.Customers
        .Select(c => c.Id)
        .FirstAsync();

    ctx.ChangeTracker.AutoDetectChangesEnabled = true;
    var startNaive = DateTime.UtcNow;

    for (int i = 0; i < count; i++)
    {
        await ctx.Orders.AddAsync(new Order
        {
            CreatedAt = DateTime.UtcNow,
            Total = 10 + i,
            CustomerId = customerId
        });
    }

    await ctx.SaveChangesAsync();
    var naiveDuration = DateTime.UtcNow - startNaive;

    ctx.ChangeTracker.AutoDetectChangesEnabled = false;
    var startOptimized = DateTime.UtcNow;

    for (int i = 0; i < count; i++)
    {
        await ctx.Orders.AddAsync(new Order
        {
            CreatedAt = DateTime.UtcNow,
            Total = 10 + i,
            CustomerId = customerId
        });

        if (i % 200 == 0)
        {
            ctx.ChangeTracker.DetectChanges();
        }
    }

    ctx.ChangeTracker.DetectChanges();
    await ctx.SaveChangesAsync();

    var optimizedDuration = DateTime.UtcNow - startOptimized;

    return Results.Ok(new
    {
        Message = "Comparação simples de bulk insert com e sem AutoDetectChangesEnabled.",
        EntitiesInsertedEachPhase = count,
        NaiveMilliseconds = naiveDuration.TotalMilliseconds,
        OptimizedMilliseconds = optimizedDuration.TotalMilliseconds
    });
})
.WithName("BulkInsertDemo")
.WithOpenApi();

Func<AppDbContext, int, Task<Customer?>> getCustomerByIdCompiled =
    EF.CompileAsyncQuery((AppDbContext db, int id) =>
        db.Customers
          .Include(c => c.Orders)
          .SingleOrDefault(c => c.Id == id));

app.MapGet("/api/customers/{id:int}/compiled", async (int id, AppDbContext ctx) =>
{
    var customer = await getCustomerByIdCompiled(ctx, id);

    if (customer == null)
        return Results.NotFound();

    return Results.Ok(new
    {
        Message = "Resultado usando query compilada (EF.CompileAsyncQuery).",
        Customer = new
        {
            customer.Id,
            customer.Name,
            customer.Email,
            Orders = customer.Orders.Select(o => new { o.Id, o.CreatedAt, o.Total })
        }
    });
})
.WithName("GetCustomerCompiled")
.WithOpenApi();

await app.RunAsync();

public record ChangeEmailRequest(string NewEmail);
public record BulkInsertRequest(int Count);
