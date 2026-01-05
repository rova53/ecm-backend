using Order.Service.DTOs;
using BuildingBlocks.Common.Models;
using Polly;
using Polly.CircuitBreaker;
using Polly.Retry;
using System.Net;

namespace Order.Service.Services;

public interface ICatalogClient
{
    Task<ApiResponse<ProductDto>> GetProductByIdAsync(Guid productId);
    Task<ApiResponse<StockCheckDto>> CheckStockAvailabilityAsync(Guid productId, int quantity);
    Task<bool> DeductStockAsync(Guid productId, int quantity);
}

public class CatalogClient : ICatalogClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<CatalogClient> _logger;
    private readonly AsyncRetryPolicy<HttpResponseMessage> _retryPolicy;
    private readonly AsyncCircuitBreakerPolicy<HttpResponseMessage> _circuitBreakerPolicy;

    public CatalogClient(HttpClient httpClient, ILogger<CatalogClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;

        // Retry policy
        _retryPolicy = Policy
            .HandleResult<HttpResponseMessage>(r => !r.IsSuccessStatusCode && r.StatusCode != HttpStatusCode.NotFound)
            .WaitAndRetryAsync(
                retryCount: 3,
                sleepDurationProvider: attempt => TimeSpan.FromSeconds(Math.Pow(2, attempt)),
                onRetry: (outcome, timespan, retryCount, context) =>
                {
                    _logger.LogWarning(
                        "Retry {RetryCount} for Catalog Service after {Delay}s. Status: {StatusCode}",
                        retryCount, timespan.TotalSeconds, outcome.Result?.StatusCode);
                });

        // Circuit breaker
        _circuitBreakerPolicy = Policy
            .HandleResult<HttpResponseMessage>(r => !r.IsSuccessStatusCode)
            .CircuitBreakerAsync(
                handledEventsAllowedBeforeBreaking: 5,
                durationOfBreak: TimeSpan.FromSeconds(30),
                onBreak: (outcome, duration) =>
                {
                    _logger.LogError("Circuit breaker opened for Catalog Service for {Duration}s", duration.TotalSeconds);
                },
                onReset: () =>
                {
                    _logger.LogInformation("Circuit breaker reset for Catalog Service");
                });
    }

    public async Task<ApiResponse<ProductDto>> GetProductByIdAsync(Guid productId)
    {
        try
        {
            var response = await _retryPolicy.ExecuteAsync(() =>
                _circuitBreakerPolicy.ExecuteAsync(() =>
                    _httpClient.GetAsync($"/api/products/{productId}")));

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return ApiResponse<ProductDto>.ErrorResponse("Product not found");
            }

            response.EnsureSuccessStatusCode();
            var result = await response.Content.ReadFromJsonAsync<ApiResponse<ProductDto>>();
            return result ?? ApiResponse<ProductDto>.ErrorResponse("Empty response from Catalog Service");
        }
        catch (BrokenCircuitException)
        {
            _logger.LogError("Circuit breaker is open for Catalog Service");
            return ApiResponse<ProductDto>.ErrorResponse("Catalog Service is temporarily unavailable");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting product from Catalog Service");
            return ApiResponse<ProductDto>.ErrorResponse($"Error: {ex.Message}");
        }
    }

    public async Task<ApiResponse<StockCheckDto>> CheckStockAvailabilityAsync(Guid productId, int quantity)
    {
        try
        {
            var response = await _retryPolicy.ExecuteAsync(() =>
                _circuitBreakerPolicy.ExecuteAsync(() =>
                    _httpClient.GetAsync($"/api/products/{productId}/stock?quantity={quantity}")));

            response.EnsureSuccessStatusCode();
            var result = await response.Content.ReadFromJsonAsync<ApiResponse<StockCheckDto>>();
            return result ?? ApiResponse<StockCheckDto>.ErrorResponse("Empty response from Catalog Service");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking stock from Catalog Service");
            return ApiResponse<StockCheckDto>.ErrorResponse($"Error: {ex.Message}");
        }
    }

    public async Task<bool> DeductStockAsync(Guid productId, int quantity)
    {
        try
        {
            var request = new { quantity };
            var response = await _httpClient.PutAsJsonAsync($"/api/products/{productId}/stock/deduct", request);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Failed to deduct stock for product {ProductId}: {StatusCode}",
                    productId, response.StatusCode);
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deducting stock from Catalog Service for product {ProductId}", productId);
            return false;
        }
    }
}