using Microsoft.Extensions.DependencyInjection;

namespace MiniCRM.Application.Features.Sales;

public static class SalesRegistration
{
    public static IServiceCollection AddSales(this IServiceCollection services) =>
        services.AddScoped<ContactService>().AddScoped<DealService>().AddScoped<TaskService>().AddScoped<DashboardService>();
}
