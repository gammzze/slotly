namespace Slotly.Api.Extensions;

public static class CorsExtensions
{
    public const string FrontendPolicy = "frontend";

    /// <summary>
    /// W3-T8: CORS yalnızca frontend origin'(ler)ine açık. AllowCredentials, Hafta 6'da
    /// refresh token'ı HttpOnly cookie'de taşıyabilmek için gerekli; bu yüzden joker (*) origin kullanılamaz.
    /// </summary>
    public static IServiceCollection AddFrontendCors(
        this IServiceCollection services, IConfiguration configuration)
    {
        var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];

        services.AddCors(options => options.AddPolicy(FrontendPolicy, policy => policy
            .WithOrigins(origins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials()
            .WithExposedHeaders("X-Correlation-Id", "Retry-After")));

        return services;
    }
}
