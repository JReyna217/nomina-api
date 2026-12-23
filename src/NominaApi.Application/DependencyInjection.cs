using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NominaApi.Application.Abstractions;
using NominaApi.Application.Parsing;
using NominaApi.Application.Services;
using NominaApi.Application.Settings;

namespace NominaApi.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<UploadSettings>(configuration.GetSection(UploadSettings.SectionName));

        services.AddScoped<IAuthService, AuthService>();

        // Strategy + Factory para el parseo de CFDI
        services.AddSingleton<ICfdiNominaParser, Cfdi33NominaParser>();
        services.AddSingleton<ICfdiNominaParser, Cfdi40NominaParser>();
        services.AddSingleton<ICfdiNominaParserFactory, CfdiNominaParserFactory>();

        services.AddScoped<ICfdiBatchProcessorService, CfdiBatchProcessorService>();
        services.AddScoped<ICfdiService, CfdiService>();
        services.AddScoped<IDashboardService, DashboardService>();
        return services;
    }
}
