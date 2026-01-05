using Notification.Service.Models;
using BuildingBlocks.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Notification.Service.Data;

public class NotificationDbContext : BaseDbContext
{
    public NotificationDbContext(DbContextOptions<NotificationDbContext> options) : base(options) { }

    public DbSet<EmailTemplate> EmailTemplates { get; set; }
    public DbSet<NotificationLog> NotificationLogs { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<EmailTemplate>(entity =>
        {
            entity.HasIndex(e => e.Name).IsUnique();
            entity.Property(e => e.Name).HasMaxLength(100);
            entity.Property(e => e.Subject).HasMaxLength(500);
            entity.Property(e => e.TemplatePath).HasMaxLength(200);
        });

        modelBuilder.Entity<NotificationLog>(entity =>
        {
            entity.HasIndex(e => e.Recipient);
            entity.HasIndex(e => e.Status);
            entity.HasIndex(e => e.UserId);
            entity.HasIndex(e => e.EventId);
            entity.HasIndex(e => e.CreatedAt);

            entity.Property(e => e.Type).HasMaxLength(50);
            entity.Property(e => e.Recipient).HasMaxLength(200);
            entity.Property(e => e.Subject).HasMaxLength(500);
            entity.Property(e => e.Status).HasMaxLength(50);
            entity.Property(e => e.OrderNumber).HasMaxLength(50);
            entity.Property(e => e.UserId).HasMaxLength(100);
            entity.Property(e => e.EventId).HasMaxLength(100);
        });

        // Seed templates
        SeedTemplates(modelBuilder);
    }

    private void SeedTemplates(ModelBuilder modelBuilder)
    {
        var templates = new[]
        {
            new EmailTemplate
            {
                Id = Guid.NewGuid(),
                Name = "WelcomeEmail",
                Subject = "Bienvenue sur Ecom2Micro !",
                TemplatePath = "WelcomeEmail.cshtml",
                Description = "Email de bienvenue après inscription",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            },
            new EmailTemplate
            {
                Id = Guid.NewGuid(),
                Name = "OrderConfirmation",
                Subject = "Confirmation de votre commande {OrderNumber}",
                TemplatePath = "OrderConfirmationEmail.cshtml",
                Description = "Confirmation après création de commande",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            },
            new EmailTemplate
            {
                Id = Guid.NewGuid(),
                Name = "OrderShipped",
                Subject = "Votre commande {OrderNumber} a été expédiée",
                TemplatePath = "OrderShippedEmail.cshtml",
                Description = "Notification d'expédition avec tracking",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            },
            new EmailTemplate
            {
                Id = Guid.NewGuid(),
                Name = "PasswordReset",
                Subject = "Réinitialisation de votre mot de passe",
                TemplatePath = "PasswordResetEmail.cshtml",
                Description = "Email de réinitialisation mot de passe",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            },
            new EmailTemplate
            {
                Id = Guid.NewGuid(),
                Name = "EmailVerification",
                Subject = "Vérifiez votre adresse email",
                TemplatePath = "EmailVerificationEmail.cshtml",
                Description = "Email de vérification de compte",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            }
        };

        modelBuilder.Entity<EmailTemplate>().HasData(templates);
    }
}