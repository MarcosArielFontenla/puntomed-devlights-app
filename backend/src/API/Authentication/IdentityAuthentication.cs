using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using PuntoMed.Modules.Identity.Application.Authentication;
using PuntoMed.Modules.Identity.Domain;

namespace PuntoMed.API.Authentication;

internal static class IdentityAuthentication
{
    internal const string PatientOnly = "PatientOnly";
    internal const string ProfessionalOnly = "ProfessionalOnly";
    internal const string AdminOnly = "AdminOnly";
    internal const string InvalidCredentials = "El correo o la contraseña no son válidos.";

    internal static void AddIdentityAuthentication(this IServiceCollection services)
    {
        services.AddSingleton(provider => JwtSettings.Read(provider.GetRequiredService<IConfiguration>()));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(provider => new AccessTokenIssuer(provider.GetRequiredService<JwtSettings>(),
            provider.GetRequiredService<TimeProvider>()));
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<JwtSettings>((options, settings) =>
        {
            options.MapInboundClaims = false;
            options.IncludeErrorDetails = false;
            options.SaveToken = false;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                RequireSignedTokens = true,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = settings.Key,
                ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                ValidateIssuer = true,
                ValidIssuer = settings.Issuer,
                ValidateAudience = true,
                ValidAudience = settings.Audience,
                RequireAudience = true,
                RequireExpirationTime = true,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromSeconds(JwtSettings.ClockSkewSeconds),
                NameClaimType = "sub",
                RoleClaimType = "role",
            };
            options.Events = new JwtBearerEvents
            {
                OnMessageReceived = context =>
                {
                    var metadata = context.HttpContext.GetEndpoint()?.Metadata;
                    // Los endpoints públicos no consultan Identity aunque reciban una cabecera Bearer.
                    if ((metadata?.GetMetadata<IAuthorizeData>() is null &&
                         metadata?.GetMetadata<AuthorizationPolicy>() is null) ||
                        metadata?.GetMetadata<IAllowAnonymous>() is not null)
                    {
                        context.NoResult();
                    }
                    return Task.CompletedTask;
                },
                OnTokenValidated = async context =>
                {
                    var services = context.HttpContext.RequestServices;
                    var now = services.GetRequiredService<TimeProvider>().GetUtcNow();
                    var claims = context.SecurityToken is JsonWebToken token
                        ? AccessTokenClaims.Read(token, settings, now)
                        : null;
                    if (claims is null)
                    {
                        context.Fail("Invalid access token claims.");
                        return;
                    }

                    var account = await services.GetRequiredService<CurrentAccountService>()
                        .GetAsync(claims.UserId, claims.Role, context.HttpContext.RequestAborted);
                    if (account is null)
                    {
                        context.Fail("The access token no longer matches an active account.");
                        return;
                    }
                    // El principal expone únicamente la identidad y el rol canónicos verificados por el servidor.
                    context.Principal = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim("sub", account.UserId.ToString("D")), new Claim("role", account.Role)],
                        JwtBearerDefaults.AuthenticationScheme, "sub", "role"));
                    context.HttpContext.Features.Set(account);
                },
                OnChallenge = context =>
                {
                    context.HandleResponse();
                    context.Response.Headers.WWWAuthenticate = "Bearer";
                    return WriteProblemAsync(context.HttpContext, StatusCodes.Status401Unauthorized,
                        "Se requiere una sesión válida.");
                },
                OnForbidden = context => WriteProblemAsync(context.HttpContext, StatusCodes.Status403Forbidden,
                    "No tenés permiso para acceder a este recurso."),
            };
        });
        services.AddAuthorizationBuilder()
            .AddPolicy(PatientOnly, policy => policy.RequireRole(IdentityRoles.Patient))
            .AddPolicy(ProfessionalOnly, policy => policy.RequireRole(IdentityRoles.Professional))
            .AddPolicy(AdminOnly, policy => policy.RequireRole(IdentityRoles.Admin));
    }

    internal static bool IsSessionPath(PathString path)
    {
        var value = path.Value?.TrimEnd('/');
        return string.Equals(value, "/api/auth/login", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(value, "/api/auth/me", StringComparison.OrdinalIgnoreCase);
    }

    private static Task WriteProblemAsync(HttpContext context, int statusCode, string title)
    {
        context.Response.StatusCode = statusCode;
        return context.Response.WriteAsJsonAsync(new ProblemDetails { Status = statusCode, Title = title },
            options: null, contentType: "application/problem+json", context.RequestAborted);
    }
}
