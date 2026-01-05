using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using Notification.Service.Models;
using Notification.Service.Data;
using Notification.Service.DTOs;
using BuildingBlocks.Infrastructure.Repository;

namespace Notification.Service.Services;

public interface IEmailService
{
    Task<bool> SendEmailAsync(string to, string subject, string htmlBody, List<AttachmentDto>? attachments = null);
    Task<bool> SendTemplatedEmailAsync(string to, string templateName, Dictionary<string, object> data);
    Task<bool> SendWithRetryAsync(Guid logId, int maxRetries = 3);
}

public class EmailService : IEmailService
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<EmailService> _logger;
    private readonly IRepository<NotificationLog> _logRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ITemplateService _templateService;

    public EmailService(
        IConfiguration configuration,
        ILogger<EmailService> logger,
        IRepository<NotificationLog> logRepository,
        IUnitOfWork unitOfWork,
        ITemplateService templateService)
    {
        _configuration = configuration;
        _logger = logger;
        _logRepository = logRepository;
        _unitOfWork = unitOfWork;
        _templateService = templateService;
    }

    public async Task<bool> SendEmailAsync(string to, string subject, string htmlBody, List<AttachmentDto>? attachments = null)
    {
        try
        {
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(
                _configuration["Smtp:FromName"],
                _configuration["Smtp:FromEmail"]));
            message.To.Add(MailboxAddress.Parse(to));
            message.Subject = subject;

            var bodyBuilder = new BodyBuilder { HtmlBody = htmlBody };

            // Ajouter les pièces jointes
            if (attachments != null)
            {
                foreach (var attachment in attachments)
                {
                    bodyBuilder.Attachments.Add(
                        attachment.FileName,
                        attachment.Content,
                        ContentType.Parse(attachment.ContentType));
                }
            }

            message.Body = bodyBuilder.ToMessageBody();

            using var client = new SmtpClient();

            await client.ConnectAsync(
                _configuration["Smtp:Host"],
                int.Parse(_configuration["Smtp:Port"]!),
                SecureSocketOptions.StartTls);

            await client.AuthenticateAsync(
                _configuration["Smtp:Username"],
                _configuration["Smtp:Password"]);

            await client.SendAsync(message);
            await client.DisconnectAsync(true);

            _logger.LogInformation("Email sent successfully to {To}", to);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send email to {To}", to);
            return false;
        }
    }

    public async Task<bool> SendTemplatedEmailAsync(string to, string templateName, Dictionary<string, object> data)
    {
        try
        {
            var htmlBody = await _templateService.RenderTemplateAsync(templateName, data);
            var subject = await _templateService.GetSubjectAsync(templateName, data);

            // Logger l'envoi
            var log = new NotificationLog
            {
                Type = "Email",
                Recipient = to,
                Subject = subject,
                Body = htmlBody.Length > 5000 ? htmlBody.Substring(0, 5000) : htmlBody,
                Status = "Pending",
                RetryCount = 0,
                UserId = data.ContainsKey("UserId") ? data["UserId"]?.ToString() : null,
                OrderNumber = data.ContainsKey("OrderNumber") ? data["OrderNumber"]?.ToString() : null,
                EventId = data.ContainsKey("EventId") ? data["EventId"]?.ToString() : null
            };

            await _logRepository.AddAsync(log);
            await _unitOfWork.SaveChangesAsync();

            var success = await SendEmailAsync(to, subject, htmlBody);

            log.Status = success ? "Sent" : "Failed";
            log.SentAt = success ? DateTime.UtcNow : null;

            if (!success)
            {
                log.ErrorMessage = "SMTP send failed";
            }

            await _logRepository.UpdateAsync(log);
            await _unitOfWork.SaveChangesAsync();

            return success;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send templated email to {To} using template {Template}", to, templateName);
            return false;
        }
    }

    public async Task<bool> SendWithRetryAsync(Guid logId, int maxRetries = 3)
    {
        var log = await _logRepository.GetByIdAsync(logId);
        if (log == null)
        {
            _logger.LogWarning("NotificationLog {LogId} not found", logId);
            return false;
        }

        if (log.RetryCount >= maxRetries)
        {
            log.Status = "Failed";
            log.ErrorMessage = $"Max retries ({maxRetries}) exceeded";
            await _logRepository.UpdateAsync(log);
            await _unitOfWork.SaveChangesAsync();
            return false;
        }

        log.RetryCount++;
        log.Status = "Retrying";
        await _logRepository.UpdateAsync(log);
        await _unitOfWork.SaveChangesAsync();

        var success = await SendEmailAsync(log.Recipient, log.Subject, log.Body);

        log.Status = success ? "Sent" : "Failed";
        log.SentAt = success ? DateTime.UtcNow : null;

        if (!success)
        {
            log.ErrorMessage = $"Retry {log.RetryCount} failed";
        }

        await _logRepository.UpdateAsync(log);
        await _unitOfWork.SaveChangesAsync();

        return success;
    }
}