using Microsoft.Extensions.DependencyInjection;
using NominaApi.Application.Abstractions;
using NominaApi.Application.Services;

namespace NominaApi.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IAuthService, AuthService>();
        return services;
    }
}
