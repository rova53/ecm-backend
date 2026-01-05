using Catalog.Service.Data;
using Catalog.Service.DTOs;
using Catalog.Service.Models;
using BuildingBlocks.Common.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Catalog.Service.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProductsController : ControllerBase
{
    private readonly CatalogDbContext _context;
    private readonly ILogger<ProductsController> _logger;

    public ProductsController(CatalogDbContext context, ILogger<ProductsController> logger)
    {
        _context = context;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PaginatedResult<ProductDto>>>> GetProducts(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] Guid? categoryId = null,
        [FromQuery] string? search = null)
    {
        var query = _context.Products
            .Include(p => p.Category)
            .Include(p => p.Brand)
            .AsQueryable();

        if (categoryId.HasValue)
            query = query.Where(p => p.CategoryId == categoryId.Value);

        if (!string.IsNullOrEmpty(search))
            query = query.Where(p => p.Name.Contains(search) || p.Description.Contains(search));

        var totalCount = await query.CountAsync();
        var items = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(p => new ProductDto(
                p.Id,
                p.Name,
                p.Description,
                p.Sku,
                p.Price,
                p.CompareAtPrice,
                p.StockQuantity,
                p.IsAvailable,
                p.ImageUrl,
                p.ImageUrls,
                p.CategoryId,
                p.Category!.Name,
                p.BrandId,
                p.Brand != null ? p.Brand.Name : null
            ))
            .ToListAsync();

        var result = new PaginatedResult<ProductDto>
        {
            Items = items,
            PageNumber = pageNumber,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize)
        };

        return Ok(ApiResponse<PaginatedResult<ProductDto>>.SuccessResponse(result));
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<ApiResponse<ProductDto>>> GetProduct(Guid id)
    {
        var product = await _context.Products
            .Include(p => p.Category)
            .Include(p => p.Brand)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (product == null)
            return NotFound(ApiResponse<ProductDto>.ErrorResponse("Product not found"));

        var dto = new ProductDto(
            product.Id,
            product.Name,
            product.Description,
            product.Sku,
            product.Price,
            product.CompareAtPrice,
            product.StockQuantity,
            product.IsAvailable,
            product.ImageUrl,
            product.ImageUrls,
            product.CategoryId,
            product.Category!.Name,
            product.BrandId,
            product.Brand?.Name
        );

        return Ok(ApiResponse<ProductDto>.SuccessResponse(dto));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<ProductDto>>> CreateProduct([FromBody] CreateProductRequest request)
    {
        var product = new Product
        {
            Name = request.Name,
            Description = request.Description,
            Sku = request.Sku,
            Price = request.Price,
            CompareAtPrice = request.CompareAtPrice,
            StockQuantity = request.StockQuantity,
            CategoryId = request.CategoryId,
            BrandId = request.BrandId,
            TenantId = request.TenantId
        };

        _context.Products.Add(product);
        await _context.SaveChangesAsync();

        var createdProduct = await _context.Products
            .Include(p => p.Category)
            .Include(p => p.Brand)
            .FirstAsync(p => p.Id == product.Id);

        var dto = new ProductDto(
            createdProduct.Id,
            createdProduct.Name,
            createdProduct.Description,
            createdProduct.Sku,
            createdProduct.Price,
            createdProduct.CompareAtPrice,
            createdProduct.StockQuantity,
            createdProduct.IsAvailable,
            createdProduct.ImageUrl,
            createdProduct.ImageUrls,
            createdProduct.CategoryId,
            createdProduct.Category!.Name,
            createdProduct.BrandId,
            createdProduct.Brand?.Name
        );

        return CreatedAtAction(nameof(GetProduct), new { id = product.Id },
            ApiResponse<ProductDto>.SuccessResponse(dto, "Product created successfully"));
    }
}
