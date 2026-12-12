using Asp.Versioning;
using Quiz.WebApi.HealthChecks;

namespace Quiz.WebApi.StartupConfig;

public static class QuizServices
{
    /// <summary>
    /// Adds API versioning to the service collection.
    /// </summary>
    public static void AddQuizVersioning(this IServiceCollection services)
    {
        services.AddApiVersioning(opts =>
        {
            opts.AssumeDefaultVersionWhenUnspecified = true;
            opts.DefaultApiVersion = new ApiVersion(1, 0);
            opts.ReportApiVersions = true;
        });
    }

    /// <summary>
    /// Adds health checks to the service collection.
    /// </summary>
    public static void AddHealthChecks(this WebApplicationBuilder builder)
    {
        builder.Services.AddHealthChecks()
            .AddCheck<AppSettingsFile>("appsettings_check");
    }
}