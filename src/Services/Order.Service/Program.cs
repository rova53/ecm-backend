using Order.Service.Data;
using Order.Service.Services;
using Order.Service.Events.Consumers;
using Order.Service.Events.Producers;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using BuildingBlocks.Common.Extensions;
using BuildingBlocks.EventBus.Extensions;
using BuildingBlocks.Infrastructure.Extensions;
using Polly;
using Polly.Extensions.Http;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// Logging & Database
builder.Services.AddSerilogLogging("Order.Service");
builder.Logging.AddConsole();

builder.Services.AddPostgreSQL<OrderDbContext>(builder.Configuration.GetConnectionString("OrderDb")!);
builder.Services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(Program).Assembly));

// Services métier
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IInventoryService, InventoryService>();

// Kafka Producer
builder.Services.AddSingleton<IKafkaProducer, KafkaProducer>();

// Kafka Consumers (Background Services)
builder.Services.AddHostedService<CartCheckoutEventConsumer>();
builder.Services.AddHostedService<PaymentCompletedEventConsumer>();

// HTTP Clients avec Polly
var retryPolicy = HttpPolicyExtensions
    .HandleTransientHttpError()
    .WaitAndRetryAsync(3, retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)));

var circuitBreakerPolicy = HttpPolicyExtensions
    .HandleTransientHttpError()
    .CircuitBreakerAsync(5, TimeSpan.FromSeconds(30));

builder.Services.AddHttpClient<ICartClient, CartClient>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["Services:CartService"]!);
    client.Timeout = TimeSpan.FromSeconds(30);
})
.AddPolicyHandler(retryPolicy)
.AddPolicyHandler(circuitBreakerPolicy);

builder.Services.AddHttpClient<ICatalogClient, CatalogClient>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["Services:CatalogService"]!);
    client.Timeout = TimeSpan.FromSeconds(30);
})
.AddPolicyHandler(retryPolicy)
.AddPolicyHandler(circuitBreakerPolicy);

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
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]!))
        };
    });

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddCors(options => options.AddPolicy("AllowAll",
    policy => policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()));

// Health checks - Basic only
builder.Services.AddHealthChecks();

var app = builder.Build();

// Logging startup
var logger = app.Services.GetRequiredService<ILogger<Program>>();
logger.LogInformation("Starting Order Service...");
logger.LogInformation("Environment: {Environment}", app.Environment.EnvironmentName);
logger.LogInformation("Order Service listening on: {Urls}", builder.Configuration["ASPNETCORE_URLS"]);

// Migrations automatiques avec retry pour éviter les problèmes DNS au démarrage
logger.LogInformation("Starting database migration...");
var retryCount = 0;
var maxRetries = 5;
var delay = TimeSpan.FromSeconds(5);

while (retryCount < maxRetries)
{
    try
    {
        using var scope = app.Services.CreateScope();
        logger.LogInformation("Database migration attempt {Attempt}/{MaxRetries}...", retryCount + 1, maxRetries);

        await scope.ServiceProvider.GetRequiredService<OrderDbContext>().Database.MigrateAsync();

        logger.LogInformation("Database migration completed successfully");
        break;
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Database migration attempt {Attempt} failed", retryCount + 1);

        if (retryCount >= maxRetries - 1)
        {
            logger.LogCritical("Database migration failed after {MaxRetries} attempts. Service will start but may not function properly.", maxRetries);
            break;
        }

        retryCount++;
        logger.LogInformation("Retrying in {Delay} seconds...", delay.TotalSeconds);
        await Task.Delay(delay);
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
app.MapHealthChecks("/health");

logger.LogInformation("Order Service started successfully");

app.Run();
