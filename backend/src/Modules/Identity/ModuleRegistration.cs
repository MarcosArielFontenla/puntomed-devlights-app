using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoMed.Modules.Identity.Application.Authentication;
using PuntoMed.Modules.Identity.Application.Registration;
using PuntoMed.Modules.Identity.Infrastructure.Persistence;
using PuntoMed.Modules.Identity.Infrastructure.Provisioning;

namespace PuntoMed.Modules.Identity;

public static class ModuleRegistration
{
    public static IServiceCollection AddIdentityModule(
        this IServiceCollection services, string? connectionString)
    {
        services.AddDbContext<IdentityDbContext>(options =>
            options.UseNpgsql(connectionString, postgres =>
                postgres.MigrationsHistoryTable("__EFMigrationsHistory", IdentityDbContext.Schema)));

        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                // UserName stores the validated email, which can include characters such as apostrophes.
                options.User.AllowedUserNameCharacters = string.Empty;
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
                options.Password.RequiredLength = 15;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<IdentityDbContext>()
            .AddPasswordValidator<PasswordLengthValidator>();

        return services.AddScoped<IdentityProvisioner>()
            .AddScoped<PatientRegistrationService>()
            .AddScoped<ProfessionalAccountService>()
            .AddScoped<PatientNames>()
            .AddScoped<AccountLoginService>()
            .AddScoped<CurrentAccountService>();
    }
}
