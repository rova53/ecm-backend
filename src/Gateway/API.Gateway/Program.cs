using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Ocelot.DependencyInjection;
using Ocelot.Middleware;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// Logging
builder.Logging.AddConsole();

// Health Checks
builder.Services.AddHealthChecks();

// Add Ocelot configuration
builder.Configuration.AddJsonFile("ocelot.json", optional: false, reloadOnChange: true);

// JWT Authentication
var jwtKey = builder.Configuration["Jwt:Key"]!;
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer("Bearer", options =>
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

// Add Ocelot
builder.Services.AddOcelot();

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
logger.LogInformation("Starting API Gateway...");
logger.LogInformation("Environment: {Environment}", app.Environment.EnvironmentName);
logger.LogInformation("Gateway listening on: {Urls}", builder.Configuration["ASPNETCORE_URLS"]);

app.UseCors("AllowAll");

// Health check middleware - intercept before Ocelot
app.Use(async (context, next) =>
{
    if (context.Request.Path == "/health/live" || context.Request.Path == "/health/ready")
    {
        context.Response.StatusCode = 200;
        await context.Response.WriteAsync("Healthy");
        return;
    }
    await next();
});

// Use Ocelot middleware
await app.UseOcelot();

logger.LogInformation("API Gateway started successfully");

app.Run();
