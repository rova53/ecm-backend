namespace Catalog.Service.DTOs;

public record ProductDto(
    Guid Id,
    string Name,
    string Description,
    string Sku,
    decimal Price,
    decimal? CompareAtPrice,
    int StockQuantity,
    bool IsAvailable,
    string? ImageUrl,
    List<string> ImageUrls,
    Guid CategoryId,
    string CategoryName,
    Guid? BrandId,
    string? BrandName
);

public record CreateProductRequest(
    string Name,
    string Description,
    string Sku,
    decimal Price,
    decimal? CompareAtPrice,
    int StockQuantity,
    Guid CategoryId,
    Guid? BrandId,
    string? TenantId
);

public record CategoryDto(
    Guid Id,
    string Name,
    string Slug,
    string? Description,
    Guid? ParentCategoryId,
    int ProductCount
);

public record BrandDto(
    Guid Id,
    string Name,
    string Slug,
    string? Description,
    string? LogoUrl
);
