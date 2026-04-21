using Application.Interfaces.Persistence;
using Infrastructure.Data;
using Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration, string contentRootPath)
    {
        var defaultConnection = configuration.GetConnectionString("DefaultConnection") ?? "Data Source=Database/ordering.db";
        var dbPath = defaultConnection.Replace("Data Source=", "", StringComparison.OrdinalIgnoreCase);

        if (!Path.IsPathRooted(dbPath))
        {
            dbPath = Path.Combine(contentRootPath, dbPath);
        }

        var dbDirectory = Path.GetDirectoryName(dbPath);
        if (!string.IsNullOrEmpty(dbDirectory) && !Directory.Exists(dbDirectory))
        {
            Directory.CreateDirectory(dbDirectory);
        }

        var connectionString = $"Data Source={dbPath}";

        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connectionString));

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IParentRepository, ParentRepository>();
        services.AddScoped<IIdempotencyRepository, IdempotencyRepository>();
        services.AddScoped<IRepository<Domain.Entities.Student>, StudentRepository>();
        services.AddScoped<IRepository<Domain.Entities.Canteen>, CanteenRepository>();
        services.AddScoped<IRepository<Domain.Entities.MenuItem>, Repository<Domain.Entities.MenuItem>>();
        services.AddScoped<Domain.Services.IOrderValidationService, Domain.Services.OrderValidationService>();
        services.AddScoped<Domain.Services.ITimeZoneService, Domain.Services.TimeZoneService>();

        return services;
    }
}

