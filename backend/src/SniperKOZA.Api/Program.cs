using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using SniperKOZA.Modules.Billing;
using SniperKOZA.Modules.Identity;
using SniperKOZA.Modules.Identity.Options;
using SniperKOZA.Modules.Identity.Persistence;
using SniperKOZA.Modules.Matches;
using SniperKOZA.Modules.Squads;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddEndpointsApiExplorer();

var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
var rawJwtSecret = jwtOptions.Secret?.Trim();
if (string.IsNullOrEmpty(rawJwtSecret))
{
    if (!builder.Environment.IsDevelopment())
    {
        throw new InvalidOperationException("Jwt:Secret musi być ustawione poza środowiskiem Development.");
    }

    rawJwtSecret = "sniperkoza-dev-jwt-secret-key-minimum-32-bytes-long";
}

var signingKey = new SymmetricSecurityKey(SHA256.HashData(Encoding.UTF8.GetBytes(rawJwtSecret)));

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = signingKey,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(15)
        };
    });

builder.Services.AddAuthorization();

var frontendOrigin = builder.Configuration["Frontend:Origin"] ?? "http://localhost:5173";
builder.Services.AddCors(options =>
{
    options.AddPolicy("SpaCors", policy =>
        policy.WithOrigins(frontendOrigin)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials());
});

builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "SniperKOZA API",
        Version = "v1",
        Description = "Modularny monolit .NET 10 dla SniperKOZA (schematy: identity, squads, matches, billing)."
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Wklej Access Token JWT (bez prefiksu Bearer)."
    });

    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = []
    });

    foreach (var xmlPath in Directory.EnumerateFiles(AppContext.BaseDirectory, "SniperKOZA*.xml"))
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

app.UseCors("SpaCors");

app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "SniperKOZA API v1");
    options.RoutePrefix = "swagger";
});

app.UseAuthentication();
app.UseAuthorization();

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
