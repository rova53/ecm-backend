using RazorLight;
using Notification.Service.Data;
using Notification.Service.Models;
using Microsoft.EntityFrameworkCore;

namespace Notification.Service.Services;

public interface ITemplateService
{
    Task<string> RenderTemplateAsync(string templateName, Dictionary<string, object> data);
    Task<string> GetSubjectAsync(string templateName, Dictionary<string, object> data);
}

public class TemplateService : ITemplateService
{
    private readonly RazorLightEngine _razorEngine;
    private readonly NotificationDbContext _dbContext;
    private readonly ILogger<TemplateService> _logger;

    public TemplateService(NotificationDbContext dbContext, ILogger<TemplateService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;

        var templatesPath = Path.Combine(Directory.GetCurrentDirectory(), "Templates");

        _razorEngine = new RazorLightEngineBuilder()
            .UseFileSystemProject(templatesPath)
            .UseMemoryCachingProvider()
            .Build();
    }

    public async Task<string> RenderTemplateAsync(string templateName, Dictionary<string, object> data)
    {
        try
        {
            var template = await _dbContext.EmailTemplates
                .FirstOrDefaultAsync(t => t.Name == templateName && t.IsActive);

            if (template == null)
            {
                _logger.LogWarning("Template {TemplateName} not found or inactive", templateName);
                return GetFallbackTemplate(data);
            }

            var result = await _razorEngine.CompileRenderAsync(template.TemplatePath, data);
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error rendering template {TemplateName}", templateName);
            return GetFallbackTemplate(data);
        }
    }

    public async Task<string> GetSubjectAsync(string templateName, Dictionary<string, object> data)
    {
        var template = await _dbContext.EmailTemplates
            .FirstOrDefaultAsync(t => t.Name == templateName && t.IsActive);

        if (template == null)
        {
            return "Notification";
        }

        var subject = template.Subject;

        // Remplacer les placeholders dans le sujet
        foreach (var kvp in data)
        {
            subject = subject.Replace($"{{{kvp.Key}}}", kvp.Value?.ToString() ?? "");
        }

        return subject;
    }

    private string GetFallbackTemplate(Dictionary<string, object> data)
    {
        return $@"
<!DOCTYPE html>
<html>
<head>
    <meta charset='utf-8'>
    <title>Notification</title>
</head>
<body style='font-family: Arial, sans-serif; padding: 20px;'>
    <h2>Notification</h2>
    <p>Vous avez reçu une notification de Ecom2Micro.</p>
    <hr>
    <p style='color: #666; font-size: 12px;'>Cet email a été généré automatiquement.</p>
</body>
</html>";
    }
}