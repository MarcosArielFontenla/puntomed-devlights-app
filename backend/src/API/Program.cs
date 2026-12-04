using PuntoMed.Modules.Identity;
using PuntoMed.Modules.Directory;
using PuntoMed.Modules.Professionals;
using PuntoMed.Modules.Scheduling;
using PuntoMed.Modules.Appointments;
using PuntoMed.API.Commands;
using PuntoMed.API.Controllers;
using PuntoMed.API.Registration;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;

var provisionIdentity = args.FirstOrDefault() == IdentityProvisioningCommand.Name;
var builder = WebApplication.CreateBuilder(provisionIdentity ? [] : args);
builder.Services.AddControllers();
builder.Services.PostConfigure<ApiBehaviorOptions>(options =>
{
    var defaultResponse = options.InvalidModelStateResponseFactory;
    options.InvalidModelStateResponseFactory = context =>
        context.ActionDescriptor is ControllerActionDescriptor descriptor &&
        descriptor.ControllerTypeInfo.AsType() == typeof(AuthController)
            ? new BadRequestObjectResult(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                ["body"] = ["Enviá un JSON válido con displayName, email y password únicamente."],
            }) { Status = StatusCodes.Status400BadRequest }) { ContentTypes = { "application/problem+json" } }
            : defaultResponse(context);
});
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddRegistrationRateLimit();

var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddIdentityModule(connectionString);
builder.Services.AddDirectoryModule(connectionString);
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

// Demo data is opt-in and requires the Directory migrations to have been applied.
if (builder.Configuration.GetValue<bool>("Directory:SeedDemoData"))
{
    await app.Services.SeedDirectoryDemoDataAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRouting();
app.UseCors();
app.UseRateLimiter();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
app.MapControllers();
app.Run();

public partial class Program { }
