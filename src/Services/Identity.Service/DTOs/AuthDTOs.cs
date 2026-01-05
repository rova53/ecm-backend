namespace Identity.Service.DTOs;

public record RegisterRequest(
    string Email,
    string Password,
    string FirstName,
    string LastName,
    string? TenantId
);

public record LoginRequest(
    string Email,
    string Password
);

public record LoginResponse(
    string Token,
    string RefreshToken,
    DateTime ExpiresAt,
    UserDto User
);

public record UserDto(
    string Id,
    string Email,
    string FirstName,
    string LastName,
    string? TenantId
);

public record ChangePasswordRequest(
    string CurrentPassword,
    string NewPassword
);
