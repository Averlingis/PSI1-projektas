using System.IdentityModel.Tokens.Jwt;
using System.Text;
using System.Text.Json.Serialization;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

using PSI1.Api.Data;
using PSI1.Api.Exceptions;
using PSI1.Api.Import;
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

//Finalises config and builds obj
var app = builder.Build();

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

// Integration tests create and migrate their own database, so they skip this.
if (!app.Environment.IsEnvironment("Testing"))
{
    using var scope = app.Services.CreateScope();

    // a new database (for example in a fresh container) has no tables yet
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();

    var seeder = scope.ServiceProvider.GetRequiredService<QuizSeeder>();
    await seeder.SeedAsync(Path.Combine(app.Environment.ContentRootPath, "SeedData"));
}

app.Run();