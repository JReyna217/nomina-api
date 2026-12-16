using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NominaApi.Application.Abstractions;
using NominaApi.Infrastructure.Persistence;
using NominaApi.Infrastructure.Security;

namespace NominaApi.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseNpgsql(configuration.GetConnectionString("DefaultConnection")));

        services.AddSingleton<IEncryptionService, AesEncryptionService>();
        return services;
    }
}
