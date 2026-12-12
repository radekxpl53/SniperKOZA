namespace SniperKOZA.Modules.Identity.Contracts;

public sealed record AdminUserDto(
    Guid Id,
    string Email,
    string Role,
    bool IsActive,
    bool TotpEnabled,
    string? AvatarUrl,
    bool SteamLinked,
    string? SteamId64,
    DateTime CreatedAtUtc);

public sealed record AdminUsersQuery(
    string? Search = null,
    string? Role = null,
    bool? IsActive = null,
    string SortBy = "createdAt",
    string SortDirection = "desc",
    int Page = 1,
    int PageSize = 15);

public sealed record AdminUsersPageDto(
    IReadOnlyList<AdminUserDto> Items,
    int TotalCount,
    int Page,
    int PageSize);

public sealed record AdminCreateUserRequest(
    string Email,
    string Password,
    string Role = "Player",
    bool IsActive = true);

public sealed record AdminUpdateUserRequest(
    string? Email,
    string? Role,
    bool? IsActive,
    string? NewPassword = null);
