using PuntoMed.Modules.Identity;
using PuntoMed.Modules.Directory;
using PuntoMed.Modules.Professionals;
using PuntoMed.Modules.Scheduling;
using PuntoMed.Modules.Appointments;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();

var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));

builder.Services.AddIdentityModule();
builder.Services.AddDirectoryModule(builder.Configuration.GetConnectionString("DefaultConnection"));
builder.Services.AddProfessionalsModule();
builder.Services.AddSchedulingModule();
builder.Services.AddAppointmentsModule();

// Registra el módulo Directory con la cadena de conexión (puede ser null: ver DirectoryModule)
builder.Services.AddDirectoryModule(builder.Configuration.GetConnectionString("DefaultConnection"));

var app = builder.Build();

// Carga de datos demo, solo si se pide explícitamente (por defecto está apagado).
// Requiere haber aplicado antes la migración.
if (builder.Configuration.GetValue<bool>("Directory:SeedDemoData"))
{
    await app.Services.SeedDirectoryDemoDataAsync();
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
