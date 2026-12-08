using System.IdentityModel.Tokens.Jwt;
using System.Text;
using System.Text.Json.Serialization;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

using Npgsql;

using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

using PSI1.Api.Data;
using PSI1.Api.Exceptions;
using PSI1.Api.Import;
using PSI1.Api.Multiplayer;
using PSI1.Api.QuizBuilding;
using PSI1.Api.Services;

//Creates builder object that is used to configure the app before start
var builder = WebApplication.CreateBuilder(args);

// Add services to the container for class AuthController to handle HTTP req
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        // Serialize/deserialize enums (e.g. Language) as their string names
        // ("Lithuanian") instead of raw integers, so clients don't need to
        // know the underlying numeric values.
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default")));

builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>();

// sends traces, metrics and logs to Grafana over OTLP (the address is in OTEL_EXPORTER_OTLP_ENDPOINT).
// /health isn't traced, because it is called all the time and would hide the real requests.
builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource.AddService("lingora-api"))
    .WithTracing(tracing =>
    {
        tracing.AddAspNetCoreInstrumentation(options =>
            options.Filter = context => !context.Request.Path.StartsWithSegments("/health"));
        tracing.AddHttpClientInstrumentation();
        tracing.AddNpgsql();
    })
    .WithMetrics(metrics =>
    {
        metrics.AddAspNetCoreInstrumentation();
        metrics.AddHttpClientInstrumentation();
        metrics.AddRuntimeInstrumentation();
        metrics.AddMeter(AppMetrics.MeterName);
    })
    .WithLogging()
    .UseOtlpExporter();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]!))
        };

        // browsers can't send headers when opening a WebSocket, so the SignalR client
        // sends the token in the URL. It is accepted there only for hub requests.
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var token = context.Request.Query["access_token"];

                if (!string.IsNullOrEmpty(token) && context.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                {
                    context.Token = token;
                }

                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddSingleton<JsonQuizImporter>();
builder.Services.AddSingleton<QuizBuilder>();
builder.Services.AddScoped<QuizSeeder>();
builder.Services.AddExceptionHandler<AuthExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddSingleton<JwtSecurityTokenHandler>();
builder.Services.AddSingleton<JwtTokenService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<QuizCreationLocks>();
builder.Services.AddSingleton<ProgressAnalyzer>();
builder.Services.AddSignalR();
builder.Services.AddSingleton<LobbyStore>();
builder.Services.AddSingleton<AppMetrics>();
builder.Services.AddSingleton<AchievementChecker>();
builder.Services.AddScoped<UsernameGenerator>();
builder.Services.AddScoped<AchievementService>();

//Finalises config and builds obj
var app = builder.Build();

// created at startup, so lobbies.active is reported before anyone opens a quiz
app.Services.GetRequiredService<AppMetrics>();

app.UseExceptionHandler();

// The API also serves the built React client from wwwroot, so the client and the API
// share one address and no CORS is needed. UseDefaultFiles must come before
// UseStaticFiles so that "/" is answered with index.html.
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// answers whether the API runs and can reach the DB.
app.MapHealthChecks("/health");

// real-time connection for multiplayer
app.MapHub<GameHub>("/hubs/game");

using (var scope = app.Services.CreateScope())
{
    // a new database (for example in a fresh container) has no tables yet
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();

    // Tests do not require seeded quizzes.
    if (!app.Environment.IsEnvironment("Testing"))
    {
        var seeder = scope.ServiceProvider.GetRequiredService<QuizSeeder>();
        await seeder.SeedAsync(Path.Combine(app.Environment.ContentRootPath, "SeedData"));
    }
}

app.Run();