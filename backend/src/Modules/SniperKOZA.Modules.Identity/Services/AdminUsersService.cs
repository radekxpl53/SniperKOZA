using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SniperKOZA.Modules.Identity.Contracts;
using SniperKOZA.Modules.Identity.Entities;
using SniperKOZA.Modules.Identity.Persistence;

namespace SniperKOZA.Modules.Identity.Services;

public sealed partial class AdminUsersService(
    IdentityDbContext dbContext,
    PasswordHasherService passwordHasher,
    AvatarStorageService avatarStorage)
{
    private static readonly HashSet<string> AllowedRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        "Admin",
        "Leader",
        "Player"
    };

    public sealed record AdminResult<T>(bool Success, int StatusCode, T? Data = default, string? Error = null);

    public async Task<AdminUsersPageDto> GetUsersAsync(
        AdminUsersQuery queryParams,
        CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, queryParams.Page);
        var pageSize = Math.Clamp(queryParams.PageSize, 1, 100);

        var query = dbContext.Users
            .AsNoTracking()
            .Include(u => u.SteamLink)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(queryParams.Search))
        {
            var term = queryParams.Search.Trim().ToLowerInvariant();
            query = query.Where(u =>
                u.Email.ToLower().Contains(term)
                || u.Role.ToLower().Contains(term)
                || (u.SteamLink != null && u.SteamLink.SteamId64.Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(queryParams.Role))
        {
            var roleFilter = NormalizeRole(queryParams.Role);
            if (roleFilter is not null)
            {
                query = query.Where(u => u.Role == roleFilter);
            }
        }

        if (queryParams.IsActive.HasValue)
        {
            query = query.Where(u => u.IsActive == queryParams.IsActive.Value);
        }

        var desc = string.Equals(queryParams.SortDirection, "desc", StringComparison.OrdinalIgnoreCase);
        query = (queryParams.SortBy?.ToLowerInvariant()) switch
        {
            "email" => desc ? query.OrderByDescending(u => u.Email) : query.OrderBy(u => u.Email),
            "role" => desc ? query.OrderByDescending(u => u.Role) : query.OrderBy(u => u.Role),
            "isactive" => desc ? query.OrderByDescending(u => u.IsActive) : query.OrderBy(u => u.IsActive),
            _ => desc ? query.OrderByDescending(u => u.CreatedAtUtc) : query.OrderBy(u => u.CreatedAtUtc)
        };

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(u => new AdminUserDto(
                u.Id,
                u.Email,
                u.Role,
                u.IsActive,
                u.TotpEnabled,
                u.AvatarPath,
                u.SteamLink != null,
                u.SteamLink != null ? u.SteamLink.SteamId64 : null,
                u.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        return new AdminUsersPageDto(items, totalCount, page, pageSize);
    }

    public async Task<AdminResult<AdminUserDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users
            .AsNoTracking()
            .Include(u => u.SteamLink)
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken);

        if (user is null)
        {
            return new(false, 404, Error: "użytkownik nie istnieje");
        }

        return new(true, 200, MapDto(user));
    }

    public async Task<AdminResult<AdminUserDto>> CreateUserAsync(
        AdminCreateUserRequest request,
        CancellationToken cancellationToken = default)
    {
        var email = (request.Email ?? string.Empty).Trim().ToLowerInvariant();
        if (!EmailRegex().IsMatch(email))
        {
            return new(false, 422, Error: "nieprawidłowy adres e-mail");
        }

        if (!IsStrongPassword(request.Password))
        {
            return new(false, 422, Error: "hasło musi mieć co najmniej 8 znaków, literę i cyfrę");
        }

        var role = NormalizeRole(request.Role);
        if (role is null)
        {
            return new(false, 422, Error: "dozwolone role to Admin, Leader lub Player");
        }

        var exists = await dbContext.Users.AnyAsync(u => u.Email == email, cancellationToken);
        if (exists)
        {
            return new(false, 409, Error: "użytkownik z tym e-mailem już istnieje");
        }

        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = email,
            PasswordHash = passwordHasher.HashPassword(request.Password),
            Role = role,
            IsActive = request.IsActive,
            TotpEnabled = false,
            CreatedAtUtc = DateTime.UtcNow
        };

        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new(true, 201, MapDto(user));
    }

    public async Task<AdminResult<AdminUserDto>> UpdateUserAsync(
        Guid id,
        Guid actingAdminId,
        AdminUpdateUserRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users
            .Include(u => u.SteamLink)
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken);

        if (user is null)
        {
            return new(false, 404, Error: "użytkownik nie istnieje");
        }

        if (!string.IsNullOrWhiteSpace(request.Email))
        {
            var email = request.Email.Trim().ToLowerInvariant();
            if (!EmailRegex().IsMatch(email))
            {
                return new(false, 422, Error: "nieprawidłowy adres e-mail");
            }

            if (!string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase))
            {
                var taken = await dbContext.Users.AnyAsync(u => u.Email == email && u.Id != id, cancellationToken);
                if (taken)
                {
                    return new(false, 409, Error: "adres e-mail jest już zajęty");
                }
                user.Email = email;
            }
        }

        if (!string.IsNullOrWhiteSpace(request.Role))
        {
            var normalizedRole = NormalizeRole(request.Role);
            if (normalizedRole is null)
            {
                return new(false, 422, Error: "dozwolone role to Admin, Leader lub Player");
            }

            if (user.Id == actingAdminId && !string.Equals(normalizedRole, "Admin", StringComparison.Ordinal))
            {
                return new(false, 422, Error: "administrator nie może odebrać sobie roli Admin");
            }

            user.Role = normalizedRole;
        }

        if (request.IsActive.HasValue)
        {
            if (user.Id == actingAdminId && !request.IsActive.Value)
            {
                return new(false, 422, Error: "administrator nie może zablokować własnego konta");
            }

            user.IsActive = request.IsActive.Value;
            if (!user.IsActive)
            {
                var now = DateTime.UtcNow;
                var activeTokens = await dbContext.RefreshTokens
                    .Where(t => t.UserId == user.Id && t.RevokedAtUtc == null)
                    .ToListAsync(cancellationToken);

                foreach (var token in activeTokens)
                {
                    token.RevokedAtUtc = now;
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(request.NewPassword))
        {
            if (!IsStrongPassword(request.NewPassword))
            {
                return new(false, 422, Error: "nowe hasło musi mieć co najmniej 8 znaków, literę i cyfrę");
            }

            user.PasswordHash = passwordHasher.HashPassword(request.NewPassword);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return new(true, 200, MapDto(user));
    }

    public async Task<AdminResult<object>> DeleteUserAsync(
        Guid id,
        Guid actingAdminId,
        CancellationToken cancellationToken = default)
    {
        if (id == actingAdminId)
        {
            return new(false, 422, Error: "administrator nie może usunąć własnego konta");
        }

        var user = await dbContext.Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        if (user is null)
        {
            return new(false, 404, Error: "użytkownik nie istnieje");
        }

        if (string.Equals(user.Role, "Admin", StringComparison.OrdinalIgnoreCase))
        {
            var otherActiveAdmins = await dbContext.Users
                .CountAsync(u => u.Role == "Admin" && u.IsActive && u.Id != id, cancellationToken);
            if (otherActiveAdmins == 0)
            {
                return new(false, 422, Error: "nie można usunąć ostatniego administratora");
            }
        }

        await avatarStorage.DeleteAvatarAsync(id, cancellationToken);
        dbContext.Users.Remove(user);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new(true, 204);
    }

    private static string? NormalizeRole(string? role)
    {
        if (string.IsNullOrWhiteSpace(role))
        {
            return null;
        }

        var trimmed = role.Trim();
        if (!AllowedRoles.Contains(trimmed))
        {
            return null;
        }

        return char.ToUpperInvariant(trimmed[0]) + trimmed[1..].ToLowerInvariant();
    }

    private static bool IsStrongPassword(string? password) =>
        !string.IsNullOrWhiteSpace(password)
        && password.Length >= 8
        && password.Any(char.IsLetter)
        && password.Any(char.IsDigit);

    private static AdminUserDto MapDto(User user) =>
        new(
            user.Id,
            user.Email,
            user.Role,
            user.IsActive,
            user.TotpEnabled,
            user.AvatarPath,
            user.SteamLink is not null,
            user.SteamLink?.SteamId64,
            user.CreatedAtUtc);

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex EmailRegex();
}
