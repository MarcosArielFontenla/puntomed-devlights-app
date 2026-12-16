using PuntoMed.Modules.Identity;
using PuntoMed.Modules.Directory;
using PuntoMed.Modules.Directory.Application.Contracts;
using PuntoMed.Modules.Professionals;
using PuntoMed.Modules.Scheduling;
using PuntoMed.Modules.Appointments;
using PuntoMed.Modules.Appointments.Application;
using PuntoMed.API.Commands;
using PuntoMed.API.Controllers;
using PuntoMed.API.Registration;
using PuntoMed.API.Authentication;
using PuntoMed.Modules.Scheduling.Application;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;

var provisionIdentity = args.FirstOrDefault() == IdentityProvisioningCommand.Name;
var demoOperation = args.FirstOrDefault() is DemoOperations.Migrate or DemoOperations.Provision;
var builder = WebApplication.CreateBuilder(provisionIdentity || demoOperation ? [] : args);
if (demoOperation) builder.Logging.ClearProviders();
builder.Services.AddControllers();
builder.Services.PostConfigure<ApiBehaviorOptions>(options =>
{
    var defaultResponse = options.InvalidModelStateResponseFactory;
    options.InvalidModelStateResponseFactory = context =>
        context.ActionDescriptor is ControllerActionDescriptor scheduleDescriptor &&
        scheduleDescriptor.ControllerTypeInfo.AsType() == typeof(WeeklyScheduleController)
            ? new BadRequestObjectResult(WeeklyScheduleController.CreateValidationProblem("body",
                "Enviá un JSON válido con la lista de franjas."))
                { ContentTypes = { "application/problem+json" } }
            : context.ActionDescriptor is ControllerActionDescriptor descriptor &&
        descriptor.ControllerTypeInfo.AsType() == typeof(AuthController)
            ? new BadRequestObjectResult(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                ["body"] = [descriptor.MethodInfo.Name == nameof(AuthController.Login)
                    ? "Enviá un JSON válido con email y password únicamente."
                    : "Enviá un JSON válido con displayName, email y password únicamente."],
            }) { Status = StatusCodes.Status400BadRequest, Title = AuthController.InvalidInputTitle }) { ContentTypes = { "application/problem+json" } }
            : defaultResponse(context);
});
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
{
    if (context.ProblemDetails.Status == StatusCodes.Status500InternalServerError &&
        (IdentityAuthentication.IsSessionPath(context.HttpContext.Request.Path) ||
            (context.HttpContext.Features.Get<IExceptionHandlerFeature>()?.Endpoint ??
                context.HttpContext.GetEndpoint())?.Metadata.GetMetadata<IAuthorizeData>() is not null))
    {
        context.ProblemDetails.Title = "No pudimos completar la solicitud.";
    }
});
builder.Services.AddRegistrationRateLimit();

var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));

var connectionString = PostgresConnection.Resolve(builder.Configuration);
builder.Services.AddIdentityModule(connectionString);
builder.Services.AddDirectoryModule(connectionString);
builder.Services.AddProfessionalsModule(connectionString);
builder.Services.AddScoped<AdminProfessionalCreation>();
builder.Services.AddScoped<IEstablishmentSpecialtyLookup, EstablishmentSpecialtyLookup>();
builder.Services.AddSchedulingModule(connectionString);
builder.Services.AddScoped<IScheduleProfessionalLookup, ScheduleProfessionalLookup>();
builder.Services.AddScoped<IPublicProfessionalVisibilityLookup, PublicProfessionalVisibilityLookup>();
builder.Services.AddScoped<IBatchOccupancyLookup, ProfessionalOccupancyLookup>();
builder.Services.AddScoped<NextAvailabilityService>();
builder.Services.AddScoped<IProfessionalOccupancyLookup, ProfessionalOccupancyLookup>();
builder.Services.AddAppointmentsModule(connectionString);
builder.Services.AddScoped<IBookableSlotLookup, BookableSlotLookup>();
if (!provisionIdentity && !demoOperation)
{
    builder.Services.AddIdentityAuthentication();
}

var app = builder.Build();
if (provisionIdentity)
{
    await using (app)
    {
        Environment.ExitCode = await IdentityProvisioningCommand.RunAsync(app, args);
    }
    return;
}

if (demoOperation)
{
    await using (app)
    {
        Environment.ExitCode = await DemoOperations.RunAsync(app, args, connectionString);
    }
    return;
}

_ = app.Services.GetRequiredService<JwtSettings>();

// Demo data is opt-in and requires the Directory migrations to have been applied.
if (builder.Configuration.GetValue<bool>("Directory:SeedDemoData"))
{
    await app.Services.SeedDirectoryDemoDataAsync();
}

if (builder.Configuration.GetValue<bool>("Professionals:SeedDemoData"))
{
    await app.Services.SeedProfessionalsDemoDataAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRouting();
app.UseCors();
app.Use(async (context, next) =>
{
    if (IdentityAuthentication.IsSessionPath(context.Request.Path))
    {
        context.Response.OnStarting(() =>
        {
            context.Response.Headers.CacheControl = "no-store";
            return Task.CompletedTask;
        });
    }
    await next(context);
});
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
app.MapControllers();
app.Run();

public partial class Program { }
