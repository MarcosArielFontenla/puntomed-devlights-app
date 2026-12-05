using System.Net.Mail;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PuntoMed.Modules.Identity.Domain;
using PuntoMed.Modules.Identity.Infrastructure.Persistence;

namespace PuntoMed.Modules.Identity.Application.Registration;

public sealed class PatientRegistrationService(
    IdentityDbContext context, UserManager<ApplicationUser> users, RoleManager<IdentityRole<Guid>> roles)
{
    public async Task<PatientRegistrationResult> RegisterAsync(
        string? displayName, string? email, string? password, CancellationToken cancellationToken)
    {
        displayName = displayName?.Trim();
        if (string.IsNullOrEmpty(displayName) || displayName.Length > 100 || displayName.Any(char.IsControl))
        {
            return Invalid("displayName", "Ingresá un nombre de 1 a 100 caracteres.");
        }

        email = email?.Trim();
        if (email is null || email.Length > 256 || email.Any(char.IsControl) ||
            !MailAddress.TryCreate(email, out var address) || address.Address != email ||
            users.NormalizeEmail(email) is not { Length: <= 256 })
        {
            return Invalid("email", "Ingresá un correo electrónico válido de hasta 256 caracteres.");
        }

        if (string.IsNullOrWhiteSpace(password))
        {
            return Invalid("password", "Ingresá una contraseña de 15 a 128 caracteres.");
        }

        if (!await roles.RoleExistsAsync(IdentityRoles.Patient))
        {
            return new(PatientRegistrationStatus.Unavailable);
        }

        // UserManager's EF store uses this same scoped context and shares its transaction.
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var user = new ApplicationUser { Email = email, UserName = email };
            var creation = await users.CreateAsync(user, password);
            if (!creation.Succeeded)
            {
                var codes = creation.Errors.Select(error => error.Code).ToArray();
                if (codes.Length > 0 && codes.All(code => code is "DuplicateEmail" or "DuplicateUserName"))
                {
                    return new(PatientRegistrationStatus.DuplicateEmail);
                }
                if (codes.Length > 0 && codes.All(code => code is "PasswordTooShort" or "PasswordTooLong" or "PasswordRequiresUniqueChars"))
                {
                    return Invalid("password", "Ingresá una contraseña de 15 a 128 caracteres.");
                }
                if (codes.Length > 0 && codes.All(code => code is "InvalidEmail" or "InvalidUserName"))
                {
                    return Invalid("email", "Ingresá un correo electrónico válido.");
                }

                throw new InvalidOperationException("Identity failed to create the account.");
            }

            var assignment = await users.AddToRoleAsync(user, IdentityRoles.Patient);
            if (!assignment.Succeeded)
            {
                throw new InvalidOperationException("Identity failed to assign the Patient role.");
            }

            var patient = new Patient(user.Id, displayName);
            context.Patients.Add(patient);
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new(PatientRegistrationStatus.Created, user.Id, patient.Id);
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            SchemaName: "identity",
            TableName: "AspNetUsers",
            ConstraintName: "EmailIndex" or "UserNameIndex",
        })
        {
            return new(PatientRegistrationStatus.DuplicateEmail);
        }
    }

    private static PatientRegistrationResult Invalid(string field, string message) =>
        new(PatientRegistrationStatus.Invalid, Field: field, Message: message);
}
