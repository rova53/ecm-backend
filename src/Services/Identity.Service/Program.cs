using Identity.Service.Data;
using Identity.Service.Models;
using Identity.Service.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using BuildingBlocks.Common.Extensions;
using BuildingBlocks.EventBus.Extensions;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// Logging
builder.Services.AddSerilogLogging("Identity.Service");
builder.Logging.AddConsole();

// Health Checks
builder.Services.AddHealthChecks();

// Database
builder.Services.AddDbContext<IdentityDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("IdentityDb")));

// Identity
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = true;
    options.Password.RequiredLength = 8;
})
.AddEntityFrameworkStores<IdentityDbContext>()
.AddDefaultTokenProviders();

// JWT Authentication
var jwtKey = builder.Configuration["Jwt:Key"]!;
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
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
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
    };
});

// Services
builder.Services.AddScoped<ITokenService, TokenService>();

// Kafka Event Bus
builder.Services.AddKafkaEventBus(builder.Configuration["Kafka:BootstrapServers"]!);

// Common services
builder.Services.AddCommonServices();

// Redis Cache
builder.Services.AddStackExchangeRedisCache(options =>
{
    options.Configuration = builder.Configuration["Redis:ConnectionString"];
    options.InstanceName = "identity_";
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
logger.LogInformation("Starting Identity Service...");
logger.LogInformation("Environment: {Environment}", app.Environment.EnvironmentName);
logger.LogInformation("Identity Service listening on: {Urls}", builder.Configuration["ASPNETCORE_URLS"]);

// Auto migrate database with retry logic
logger.LogInformation("Starting database migration...");
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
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
                break;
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
app.MapHealthChecks("/health/live");
app.MapHealthChecks("/health/ready");

logger.LogInformation("Identity Service started successfully");

app.Run();
