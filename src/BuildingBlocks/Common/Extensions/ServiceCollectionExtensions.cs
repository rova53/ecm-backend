using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace BuildingBlocks.Common.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddCommonServices(this IServiceCollection services)
    {
        services.AddAutoMapper(AppDomain.CurrentDomain.GetAssemblies());
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssemblies(AppDomain.CurrentDomain.GetAssemblies()));

        return services;
    }

    public static IServiceCollection AddSerilogLogging(this IServiceCollection services, string serviceName)
    {
        Log.Logger = new LoggerConfiguration()
            .Enrich.WithProperty("ServiceName", serviceName)
            .WriteTo.Console()
            .WriteTo.Seq("http://seq:5341")
            .CreateLogger();

        services.AddSerilog();

        return services;
    }
}
