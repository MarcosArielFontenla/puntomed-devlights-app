using PuntoMed.Modules.Identity;
using PuntoMed.Modules.Directory;
using PuntoMed.Modules.Professionals;
using PuntoMed.Modules.Scheduling;
using PuntoMed.Modules.Appointments;
using PuntoMed.API.Commands;

var provisionIdentity = args.FirstOrDefault() == IdentityProvisioningCommand.Name;
var builder = WebApplication.CreateBuilder(provisionIdentity ? [] : args);
builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();

var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));

builder.Services.AddIdentityModule(builder.Configuration.GetConnectionString("DefaultConnection"));
builder.Services.AddDirectoryModule();
builder.Services.AddProfessionalsModule();
builder.Services.AddSchedulingModule();
builder.Services.AddAppointmentsModule();

var app = builder.Build();
if (provisionIdentity)
{
    await using (app)
    {
        Environment.ExitCode = await IdentityProvisioningCommand.RunAsync(app, args);
    }
    return;
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
app.MapControllers();
app.Run();

public partial class Program { }
