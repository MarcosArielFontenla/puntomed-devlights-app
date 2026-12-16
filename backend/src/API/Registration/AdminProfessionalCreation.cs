using System.ComponentModel.DataAnnotations;
using System.Net.Mail;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using PuntoMed.Modules.Directory.Application.Contracts;
using PuntoMed.Modules.Identity.Application.Registration;
using PuntoMed.Modules.Identity.Infrastructure.Persistence;
using PuntoMed.Modules.Professionals.Application;
using PuntoMed.Modules.Professionals.Infrastructure;

namespace PuntoMed.API.Registration;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class RegistrationRequest
{
    [Required, RegularExpression(@"[A-Za-z0-9][A-Za-z0-9./-]{0,29}")]
    public required string RegistrationNumber { get; init; }
    [Required, RegularExpression(@"[\p{L}][\p{L} .'-]{0,79}")]
    public required string Jurisdiction { get; init; }
}

public sealed class CreateProfessionalRequest : RegistrationRequest
{
    [Required(ErrorMessage = "Ingresá el nombre visible."), MaxLength(150, ErrorMessage = "El nombre visible supera el máximo permitido.")]
    public required string Name { get; init; }
    [Required(ErrorMessage = "Ingresá el correo de acceso."), MaxLength(256, ErrorMessage = "El correo de acceso supera el máximo permitido.")]
    public required string Email { get; init; }
    [Required(ErrorMessage = "Ingresá la contraseña inicial."),
     StringLength(128, MinimumLength = 15, ErrorMessage = "Usá una contraseña de 15 a 128 caracteres.")]
    public required string Password { get; init; }
    [Required(ErrorMessage = "Ingresá el contacto público."), MaxLength(OwnProfessionalProfileService.MaxContactLength, ErrorMessage = "El contacto público supera el máximo permitido.")]
    public required string Contact { get; init; }
    public required Guid SpecialtyId { get; init; }
    public required Guid EstablishmentId { get; init; }
    public required Guid[] CoverageIds { get; init; }
    public required bool AcceptsPrivateCare { get; init; }
}

public sealed record CreateProfessionalResult(AdminProfessionalSummary? Profile = null,
    string? Field = null, string? Error = null, bool Duplicate = false);

public sealed class AdminProfessionalCreation(IdentityDbContext identity, ProfessionalsDbContext profiles,
    ProfessionalAccountService accounts, ProfessionalPublicationService publication, IProfessionalDirectoryLookup directory)
{
    public async Task<CreateProfessionalResult> CreateAsync(CreateProfessionalRequest input, CancellationToken ct)
    {
        var email = input.Email.Trim();
        if (!MailAddress.TryCreate(email, out var address) || address.Address != email || email.Any(char.IsControl))
            return new(Field: "email", Error: "Ingresá un correo válido.");
        if (input.Name.Any(char.IsControl) || input.Contact.Any(char.IsControl))
            return new(Field: "profile", Error: "Revisá el nombre y el contacto público.");

        var ids = input.CoverageIds.Distinct().ToArray();
        if (ids.Length == 0 && !input.AcceptsPrivateCare)
            return new(Field: "coverageIds", Error: "Seleccioná una cobertura o atención particular.");
        var references = await directory.FindAsync(input.SpecialtyId, input.EstablishmentId, ids, ct);
        if (references is null || !ids.ToHashSet().SetEquals(references.Coverages.Select(c => c.Id)))
            return new(Field: "directory", Error: "Seleccioná referencias activas del catálogo.");

        await using var transaction = await identity.Database.BeginTransactionAsync(ct);
        profiles.Database.SetDbConnection(identity.Database.GetDbConnection(), contextOwnsConnection: false);
        await using var enlistment = await profiles.Database.UseTransactionAsync(transaction.GetDbTransaction(), ct);
        try
        {
            var account = await accounts.CreateAsync(email, input.Password);
            if (!account.Result.Succeeded)
            {
                if (account.Result.Errors.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName"))
                    return new(Duplicate: true);
                return new(Field: "account", Error: "Revisá el correo y la contraseña inicial.");
            }
            var profile = await publication.AddDraftAsync(account.Id, input.Name.Trim(), input.Contact.Trim(),
                references, input.AcceptsPrivateCare, input.RegistrationNumber, input.Jurisdiction, ct);
            await transaction.CommitAsync(ct);
            return new(Profile: profile);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, SchemaName: "identity", TableName: "AspNetUsers",
              ConstraintName: "EmailIndex" or "UserNameIndex" })
        {
            return new(Duplicate: true);
        }
    }
}
