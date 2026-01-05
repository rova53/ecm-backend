using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Order.Service.DTOs;
using Order.Service.Models;
using BuildingBlocks.Infrastructure.Repositories;
using BuildingBlocks.Infrastructure.UnitOfWork;
using BuildingBlocks.Common.Models;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace Order.Service.Controllers;

[ApiController]
[Route("api/addresses")]
[Authorize]
public class AddressesController : ControllerBase
{
    private readonly IRepository<UserAddress> _addressRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<AddressesController> _logger;

    public AddressesController(
        IRepository<UserAddress> addressRepository,
        IUnitOfWork unitOfWork,
        ILogger<AddressesController> logger)
    {
        _addressRepository = addressRepository;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    /// <summary>
    /// Récupérer toutes les adresses de l'utilisateur
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetAddresses()
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "anonymous";

        var addresses = await _addressRepository
            .GetQueryable()
            .Where(a => a.UserId == userId)
            .OrderByDescending(a => a.IsDefault)
            .ThenByDescending(a => a.CreatedAt)
            .ToListAsync();

        var addressDtos = addresses.Select(MapToDto).ToList();

        return Ok(ApiResponse<List<UserAddressDto>>.SuccessResponse(addressDtos));
    }

    /// <summary>
    /// Créer une nouvelle adresse
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> CreateAddress([FromBody] CreateAddressRequest request)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "anonymous";

        // Si isDefault = true, retirer le flag des autres adresses
        if (request.IsDefault)
        {
            await UnsetDefaultAddresses(userId);
        }

        var address = new UserAddress
        {
            UserId = userId,
            Type = Enum.Parse<AddressType>(request.Type, true),
            FirstName = request.FirstName,
            LastName = request.LastName,
            Street = request.Street,
            City = request.City,
            State = request.State,
            ZipCode = request.ZipCode,
            Country = request.Country,
            Phone = request.Phone,
            IsDefault = request.IsDefault
        };

        await _addressRepository.AddAsync(address);
        await _unitOfWork.SaveChangesAsync();

        _logger.LogInformation("Address {AddressId} created for user {UserId}", address.Id, userId);

        return CreatedAtAction(nameof(GetAddresses), new { }, ApiResponse<UserAddressDto>.SuccessResponse(MapToDto(address)));
    }

    /// <summary>
    /// Mettre à jour une adresse
    /// </summary>
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateAddress(Guid id, [FromBody] UpdateAddressRequest request)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "anonymous";

        var address = await _addressRepository.GetByIdAsync(id);

        if (address == null || address.UserId != userId)
        {
            return NotFound(ApiResponse<AddressDto>.ErrorResponse("Address not found"));
        }

        address.FirstName = request.FirstName;
        address.LastName = request.LastName;
        address.Street = request.Street;
        address.City = request.City;
        address.State = request.State;
        address.ZipCode = request.ZipCode;
        address.Country = request.Country;
        address.Phone = request.Phone;

        await _addressRepository.UpdateAsync(address);
        await _unitOfWork.SaveChangesAsync();

        _logger.LogInformation("Address {AddressId} updated by user {UserId}", id, userId);

        return Ok(ApiResponse<UserAddressDto>.SuccessResponse(MapToDto(address), "Address updated"));
    }

    /// <summary>
    /// Supprimer une adresse
    /// </summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteAddress(Guid id)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "anonymous";

        var address = await _addressRepository.GetByIdAsync(id);

        if (address == null || address.UserId != userId)
        {
            return NotFound(ApiResponse<bool>.ErrorResponse("Address not found"));
        }

        await _addressRepository.DeleteAsync(id);
        await _unitOfWork.SaveChangesAsync();

        _logger.LogInformation("Address {AddressId} deleted by user {UserId}", id, userId);

        return Ok(ApiResponse<bool>.SuccessResponse(true, "Address deleted"));
    }

    /// <summary>
    /// Définir une adresse comme adresse par défaut
    /// </summary>
    [HttpPut("{id}/default")]
    public async Task<IActionResult> SetDefaultAddress(Guid id)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "anonymous";

        var address = await _addressRepository.GetByIdAsync(id);

        if (address == null || address.UserId != userId)
        {
            return NotFound(ApiResponse<bool>.ErrorResponse("Address not found"));
        }

        // Retirer le flag des autres adresses
        await UnsetDefaultAddresses(userId);

        address.IsDefault = true;
        await _addressRepository.UpdateAsync(address);
        await _unitOfWork.SaveChangesAsync();

        _logger.LogInformation("Address {AddressId} set as default for user {UserId}", id, userId);

        return Ok(ApiResponse<bool>.SuccessResponse(true, "Default address updated"));
    }

    private async Task UnsetDefaultAddresses(string userId)
    {
        var defaultAddresses = await _addressRepository
            .GetQueryable()
            .Where(a => a.UserId == userId && a.IsDefault)
            .ToListAsync();

        foreach (var addr in defaultAddresses)
        {
            addr.IsDefault = false;
            await _addressRepository.UpdateAsync(addr);
        }
    }

    private UserAddressDto MapToDto(UserAddress address)
    {
        return new UserAddressDto
        {
            Id = address.Id,
            Type = address.Type.ToString(),
            FirstName = address.FirstName,
            LastName = address.LastName,
            Street = address.Street,
            City = address.City,
            State = address.State,
            ZipCode = address.ZipCode,
            Country = address.Country,
            Phone = address.Phone,
            IsDefault = address.IsDefault
        };
    }
}