using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace PuntoMed.API.Registration;

internal static class RegistrationRateLimit
{
    internal const string Policy = "patient-registration";
    internal const string LoginPolicy = "identity-login";

    internal static IServiceCollection AddRegistrationRateLimit(this IServiceCollection services)
    {
        return services.AddRateLimiter(options =>
        {
            options.AddPolicy(Policy, context => PerAddress(context, 5));
            options.AddPolicy(LoginPolicy, context => PerAddress(context, 10));

            options.OnRejected = async (context, cancellationToken) =>
            {
                var response = context.HttpContext.Response;
                response.StatusCode = StatusCodes.Status429TooManyRequests;
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var delay))
                {
                    response.Headers.RetryAfter = Math.Ceiling(delay.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                }
                await response.WriteAsJsonAsync(new ProblemDetails
                {
                    Status = response.StatusCode,
                    Title = context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName == LoginPolicy
                        ? "Demasiados intentos de inicio de sesión. Intentá más tarde."
                        : "Demasiadas solicitudes de registro. Intentá más tarde.",
                }, options: null, contentType: "application/problem+json", cancellationToken);
            };
        });
    }

    private static RateLimitPartition<string> PerAddress(HttpContext context, int permitLimit)
    {
        var address = context.Connection.RemoteIpAddress;
        if (address is { IsIPv4MappedToIPv6: true })
        {
            address = address.MapToIPv4();
        }
        return RateLimitPartition.GetFixedWindowLimiter(address?.ToString() ?? "unknown", _ => new()
        {
            PermitLimit = permitLimit,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
        });
    }
}
