using Notification.Service.Data;
using Notification.Service.Services;
using Notification.Service.Events.Consumers;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using BuildingBlocks.Common.Extensions;
using BuildingBlocks.Infrastructure.Extensions;
using Hangfire;
using Hangfire.PostgreSql;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// Logging & Database
builder.Services.AddSerilogLogging("Notification.Service");
builder.Services.AddPostgreSQL<NotificationDbContext>(builder.Configuration.GetConnectionString("NotificationDb")!);
builder.Services.AddRepositories();

// Hangfire pour jobs différés
builder.Services.AddHangfire(config =>
{
    config.UsePostgreSqlStorage(builder.Configuration.GetConnectionString("NotificationDb"));
});
builder.Services.AddHangfireServer();

// Services métier
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddScoped<ITemplateService, TemplateService>();

// Kafka Consumers (Background Services)
builder.Services.AddHostedService<UserRegisteredEventConsumer>();
builder.Services.AddHostedService<OrderCreatedEventConsumer>();
builder.Services.AddHostedService<OrderShippedEventConsumer>();
builder.Services.AddHostedService<PaymentCompletedEventConsumer>();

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

// Health checks
builder.Services.AddHealthChecks()
    .AddNpgSql(builder.Configuration.GetConnectionString("NotificationDb")!);

var app = builder.Build();

// Migrations automatiques
using (var scope = app.Services.CreateScope())
{
    await scope.ServiceProvider.GetRequiredService<NotificationDbContext>().Database.MigrateAsync();
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Hangfire Dashboard
app.UseHangfireDashboard("/hangfire");

app.UseCors("AllowAll");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks("/health");

app.Run();
