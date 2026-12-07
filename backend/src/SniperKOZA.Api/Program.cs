using System.Reflection;
using Microsoft.OpenApi;
using SniperKOZA.Modules.Billing;
using SniperKOZA.Modules.Identity;
using SniperKOZA.Modules.Identity.Persistence;
using SniperKOZA.Modules.Matches;
using SniperKOZA.Modules.Squads;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "SniperKOZA API",
        Version = "v1",
        Description = "Modularny monolit .NET 10 dla SniperKOZA (schematy: identity, squads, matches, billing)."
    });

    var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (File.Exists(xmlPath))
    {
        options.IncludeXmlComments(xmlPath);
    }
});

// rejestracja 4 modułów z osobnymi schematami PostgreSQL
builder.Services
    .AddIdentityModule(builder.Configuration)
    .AddSquadsModule(builder.Configuration)
    .AddMatchesModule(builder.Configuration)
    .AddBillingModule(builder.Configuration);

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "SniperKOZA API v1");
    options.RoutePrefix = "swagger";
});

app.MapControllers();

app.MapGet("/health", async (IdentityDbContext identityDb, CancellationToken cancellationToken) =>
{
    bool dbReachable;
    try
    {
        dbReachable = await identityDb.Database.CanConnectAsync(cancellationToken);
    }
    catch
    {
        dbReachable = false;
    }

    return Results.Ok(new
    {
        status = "ok",
        service = "SniperKOZA.Api",
        database = dbReachable ? "connected" : "unavailable",
        schemas = new[] { "identity", "squads", "matches", "billing" },
        timestampUtc = DateTime.UtcNow
    });
})
.WithName("GetHealth")
.WithTags("Health")
.WithSummary("sprawdzenie stanu API i połączenia z PostgreSQL");

app.Run();
