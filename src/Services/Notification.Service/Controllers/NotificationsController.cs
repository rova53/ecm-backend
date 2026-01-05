using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Notification.Service.DTOs;
using Notification.Service.Models;
using Notification.Service.Services;
using BuildingBlocks.Infrastructure.Repository;
using BuildingBlocks.Common.Models;
using Microsoft.EntityFrameworkCore;

namespace Notification.Service.Controllers;

[ApiController]
[Route("api/notifications")]
[Authorize]
public class NotificationsController : ControllerBase
{
    private readonly IEmailService _emailService;
    private readonly IRepository<NotificationLog> _logRepository;
    private readonly ILogger<NotificationsController> _logger;

    public NotificationsController(
        IEmailService emailService,
        IRepository<NotificationLog> logRepository,
        ILogger<NotificationsController> logger)
    {
        _emailService = emailService;
        _logRepository = logRepository;
        _logger = logger;
    }

    /// <summary>
    /// Envoyer un email manuellement (admin uniquement)
    /// </summary>
    [HttpPost("send")]
    public async Task<IActionResult> SendEmail([FromBody] SendEmailRequest request)
    {
        try
        {
            var success = await _emailService.SendTemplatedEmailAsync(
                request.To,
                request.TemplateName,
                request.Data);

            if (success)
            {
                return Ok(ApiResponse<bool>.SuccessResponse(true, "Email sent successfully"));
            }

            return BadRequest(ApiResponse<bool>.ErrorResponse("Failed to send email"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending email to {To}", request.To);
            return StatusCode(500, ApiResponse<bool>.ErrorResponse("Internal server error"));
        }
    }

    /// <summary>
    /// Récupérer l'historique des notifications
    /// </summary>
    [HttpGet("logs")]
    public async Task<IActionResult> GetLogs(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? status = null,
        [FromQuery] string? recipient = null)
    {
        try
        {
            var query = _logRepository.GetQueryable();

            if (!string.IsNullOrEmpty(status))
            {
                query = query.Where(l => l.Status == status);
            }

            if (!string.IsNullOrEmpty(recipient))
            {
                query = query.Where(l => l.Recipient.Contains(recipient));
            }

            var totalCount = await query.CountAsync();

            var logs = await query
                .OrderByDescending(l => l.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var logDtos = logs.Select(l => new NotificationLogListDto
            {
                Id = l.Id,
                Type = l.Type,
                Recipient = l.Recipient,
                Subject = l.Subject,
                Status = l.Status,
                CreatedAt = l.CreatedAt
            }).ToList();

            var result = new PaginatedResult<NotificationLogListDto>
            {
                Items = logDtos,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount,
                TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize)
            };

            return Ok(ApiResponse<PaginatedResult<NotificationLogListDto>>.SuccessResponse(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving notification logs");
            return StatusCode(500, ApiResponse<PaginatedResult<NotificationLogListDto>>.ErrorResponse("Internal server error"));
        }
    }

    /// <summary>
    /// Récupérer les détails d'un log
    /// </summary>
    [HttpGet("logs/{id}")]
    public async Task<IActionResult> GetLogById(Guid id)
    {
        try
        {
            var log = await _logRepository.GetByIdAsync(id);

            if (log == null)
            {
                return NotFound(ApiResponse<EmailDto>.ErrorResponse("Log not found"));
            }

            var dto = new EmailDto
            {
                Id = log.Id,
                Type = log.Type,
                Recipient = log.Recipient,
                Subject = log.Subject,
                Status = log.Status,
                RetryCount = log.RetryCount,
                SentAt = log.SentAt,
                CreatedAt = log.CreatedAt,
                ErrorMessage = log.ErrorMessage
            };

            return Ok(ApiResponse<EmailDto>.SuccessResponse(dto));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving log {LogId}", id);
            return StatusCode(500, ApiResponse<EmailDto>.ErrorResponse("Internal server error"));
        }
    }

    /// <summary>
    /// Retry un email qui a échoué
    /// </summary>
    [HttpPost("logs/{id}/retry")]
    public async Task<IActionResult> RetryEmail(Guid id)
    {
        try
        {
            var success = await _emailService.SendWithRetryAsync(id);

            if (success)
            {
                return Ok(ApiResponse<bool>.SuccessResponse(true, "Email retried successfully"));
            }

            return BadRequest(ApiResponse<bool>.ErrorResponse("Retry failed or max retries exceeded"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrying email {LogId}", id);
            return StatusCode(500, ApiResponse<bool>.ErrorResponse("Internal server error"));
        }
    }

    /// <summary>
    /// Statistiques des notifications
    /// </summary>
    [HttpGet("stats")]
    public async Task<IActionResult> GetStats()
    {
        try
        {
            var totalSent = await _logRepository.GetQueryable().CountAsync(l => l.Status == "Sent");
            var totalFailed = await _logRepository.GetQueryable().CountAsync(l => l.Status == "Failed");
            var totalPending = await _logRepository.GetQueryable().CountAsync(l => l.Status == "Pending");
            var totalRetrying = await _logRepository.GetQueryable().CountAsync(l => l.Status == "Retrying");

            var stats = new
            {
                totalSent,
                totalFailed,
                totalPending,
                totalRetrying,
                total = totalSent + totalFailed + totalPending + totalRetrying
            };

            return Ok(ApiResponse<object>.SuccessResponse(stats));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving stats");
            return StatusCode(500, ApiResponse<object>.ErrorResponse("Internal server error"));
        }
    }
}