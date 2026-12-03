using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Slotly.Api.Extensions;

public static class RateLimitingExtensions
{
    public const string LoginPolicy = "login";

    /// <summary>
    /// W3-T7: Login'e IP başına dakikada 5 deneme. Brute-force'u yavaşlatır;
    /// hesap bazlı koruma ise Identity lockout'udur (5 yanlış deneme → 15 dk).
    /// </summary>
    public static IServiceCollection AddSlotlyRateLimiting(
        this IServiceCollection services, IConfiguration configuration)
    {
        // Varsayılan: dakikada 5. Testler RateLimiting:Login:* ayarlarıyla değiştirebilir.
        var permitLimit = configuration.GetValue("RateLimiting:Login:PermitLimit", 5);
        var windowSeconds = configuration.GetValue("RateLimiting:Login:WindowSeconds", 60);

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            // Not: Canlıda reverse proxy arkasında ForwardedHeaders ile gerçek istemci IP'si alınmalı (Hafta 10).
            options.AddPolicy(LoginPolicy, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = permitLimit,
                        Window = TimeSpan.FromSeconds(windowSeconds),
                        QueueLimit = 0
                    }));

            options.OnRejected = async (context, ct) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
                }

                var problem = new ProblemDetails
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Title = "Çok fazla istek",
                    Detail = "Çok fazla giriş denemesi yaptın. Lütfen biraz bekleyip tekrar dene.",
                    Instance = context.HttpContext.Request.Path
                };

                await context.HttpContext.Response.WriteAsJsonAsync(problem, ct);
            };
        });

        return services;
    }
}
