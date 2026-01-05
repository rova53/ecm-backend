using Order.Service.DTOs;
using BuildingBlocks.Common.Models;
using Polly;
using Polly.CircuitBreaker;
using Polly.Retry;
using System.Net;

namespace Order.Service.Services;

public interface ICartClient
{
    Task<ApiResponse<CartDto>> GetCartAsync(string userId, string? sessionId = null);
    Task<ApiResponse<CartTotalsDto>> GetCartTotalsAsync(string userId, string? sessionId = null, string shippingMethod = "standard");
    Task<bool> ClearCartAsync(string userId, string? sessionId = null);
}

public class CartClient : ICartClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<CartClient> _logger;
    private readonly AsyncRetryPolicy<HttpResponseMessage> _retryPolicy;
    private readonly AsyncCircuitBreakerPolicy<HttpResponseMessage> _circuitBreakerPolicy;

    public CartClient(HttpClient httpClient, ILogger<CartClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;

        // Retry policy: 3 tentatives avec délai exponentiel
        _retryPolicy = Policy
            .HandleResult<HttpResponseMessage>(r => !r.IsSuccessStatusCode && r.StatusCode != HttpStatusCode.NotFound)
            .WaitAndRetryAsync(
                retryCount: 3,
                sleepDurationProvider: attempt => TimeSpan.FromSeconds(Math.Pow(2, attempt)),
                onRetry: (outcome, timespan, retryCount, context) =>
                {
                    _logger.LogWarning(
                        "Retry {RetryCount} for Cart Service after {Delay}s. Status: {StatusCode}",
                        retryCount, timespan.TotalSeconds, outcome.Result?.StatusCode);
                });

        // Circuit breaker: ouvre après 5 échecs, reste ouvert 30s
        _circuitBreakerPolicy = Policy
            .HandleResult<HttpResponseMessage>(r => !r.IsSuccessStatusCode)
            .CircuitBreakerAsync(
                handledEventsAllowedBeforeBreaking: 5,
                durationOfBreak: TimeSpan.FromSeconds(30),
                onBreak: (outcome, duration) =>
                {
                    _logger.LogError("Circuit breaker opened for Cart Service for {Duration}s", duration.TotalSeconds);
                },
                onReset: () =>
                {
                    _logger.LogInformation("Circuit breaker reset for Cart Service");
                });
    }

    public async Task<ApiResponse<CartDto>> GetCartAsync(string userId, string? sessionId = null)
    {
        try
        {
            var queryParams = sessionId != null ? $"?sessionId={sessionId}" : "";
            var url = $"/api/cart{queryParams}";

            var response = await _retryPolicy.ExecuteAsync(() =>
                _circuitBreakerPolicy.ExecuteAsync(() => _httpClient.GetAsync(url)));

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return ApiResponse<CartDto>.ErrorResponse("Cart not found");
            }

            response.EnsureSuccessStatusCode();
            var result = await response.Content.ReadFromJsonAsync<ApiResponse<CartDto>>();
            return result ?? ApiResponse<CartDto>.ErrorResponse("Empty response from Cart Service");
        }
        catch (BrokenCircuitException)
        {
            _logger.LogError("Circuit breaker is open for Cart Service");
            return ApiResponse<CartDto>.ErrorResponse("Cart Service is temporarily unavailable");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting cart from Cart Service");
            return ApiResponse<CartDto>.ErrorResponse($"Error: {ex.Message}");
        }
    }

    public async Task<ApiResponse<CartTotalsDto>> GetCartTotalsAsync(string userId, string? sessionId = null, string shippingMethod = "standard")
    {
        try
        {
            var queryParams = sessionId != null
                ? $"?sessionId={sessionId}&shippingMethod={shippingMethod}"
                : $"?shippingMethod={shippingMethod}";
            var url = $"/api/cart/totals{queryParams}";

            var response = await _retryPolicy.ExecuteAsync(() =>
                _circuitBreakerPolicy.ExecuteAsync(() => _httpClient.GetAsync(url)));

            response.EnsureSuccessStatusCode();
            var result = await response.Content.ReadFromJsonAsync<ApiResponse<CartTotalsDto>>();
            return result ?? ApiResponse<CartTotalsDto>.ErrorResponse("Empty response from Cart Service");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting cart totals from Cart Service");
            return ApiResponse<CartTotalsDto>.ErrorResponse($"Error: {ex.Message}");
        }
    }

    public async Task<bool> ClearCartAsync(string userId, string? sessionId = null)
    {
        try
        {
            var queryParams = sessionId != null ? $"?sessionId={sessionId}" : "";
            var url = $"/api/cart{queryParams}";

            var response = await _httpClient.DeleteAsync(url);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error clearing cart from Cart Service");
            return false;
        }
    }
}