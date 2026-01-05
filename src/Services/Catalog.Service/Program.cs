using Catalog.Service.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using BuildingBlocks.Common.Extensions;
using BuildingBlocks.EventBus.Extensions;
using BuildingBlocks.Infrastructure.Extensions;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// Logging
builder.Services.AddSerilogLogging("Catalog.Service");
builder.Logging.AddConsole();

// Health Checks - Basic liveness only
builder.Services.AddHealthChecks();

// Database
builder.Services.AddPostgreSQL<CatalogDbContext>(
    builder.Configuration.GetConnectionString("CatalogDb")!);

// Repositories
builder.Services.AddRepositories();

// Kafka Event Bus
builder.Services.AddKafkaEventBus(builder.Configuration["Kafka:BootstrapServers"]!);

// Common services
builder.Services.AddCommonServices();

// Redis Cache
builder.Services.AddRedisCache(builder.Configuration["Redis:ConnectionString"]!);

// JWT Authentication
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

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

var app = builder.Build();

// Logging startup
var logger = app.Services.GetRequiredService<ILogger<Program>>();
logger.LogInformation("Starting Catalog Service...");
logger.LogInformation("Environment: {Environment}", app.Environment.EnvironmentName);
logger.LogInformation("Catalog Service listening on: {Urls}", builder.Configuration["ASPNETCORE_URLS"]);

// Auto migrate database
logger.LogInformation("Starting database migration...");
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
    var maxRetries = 5;
    var delay = TimeSpan.FromSeconds(5);

    for (int i = 1; i <= maxRetries; i++)
    {
        try
        {
            logger.LogInformation("Database migration attempt {Attempt}/{MaxRetries}", i, maxRetries);
            await dbContext.Database.MigrateAsync();
            logger.LogInformation("Database migration completed successfully");
            break;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Database migration attempt {Attempt} failed", i);

            if (i == maxRetries)
            {
                logger.LogCritical("Database migration failed after {MaxRetries} attempts. Service will start but may not function properly.", maxRetries);
                break; // Don't throw, allow service to start
            }

            logger.LogInformation("Retrying in {Delay} seconds...", delay.TotalSeconds);
            await Task.Delay(delay);
        }
    }
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("AllowAll");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

// Map Health Check Endpoints
app.MapHealthChecks("/health/live", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = _ => false // Liveness: just check if app is running
});

app.MapHealthChecks("/health/ready", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("db") || check.Tags.Contains("cache") // Readiness: check dependencies
});

logger.LogInformation("Catalog Service started successfully");

app.Run();
