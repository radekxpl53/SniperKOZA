using Microsoft.EntityFrameworkCore;
using SniperKOZA.Modules.Squads.Contracts;
using SniperKOZA.Modules.Squads.Entities;
using SniperKOZA.Modules.Squads.Persistence;

namespace SniperKOZA.Modules.Squads.Services;

public sealed class SquadsService(
    SquadsDbContext dbContext,
    SquadLogoStorageService logoStorage)
{
    public const int MaxMembersPerSquad = 5;

    private static readonly Dictionary<string, string> AllowedRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Entry"] = "Entry",
        ["Anchor"] = "Anchor",
        ["Support"] = "Support",
        ["Lurker"] = "Lurker",
        ["IGL"] = "IGL",
        ["Flex"] = "Flex",
        ["AWPer"] = "AWPer"
    };

    public sealed record SquadResult<T>(bool Success, int StatusCode, T? Data = default, string? Error = null);

    public async Task<IReadOnlyList<SquadDto>> ListSquadsAsync(CancellationToken cancellationToken = default)
    {
        var squads = await dbContext.Squads
            .AsNoTracking()
            .Include(s => s.Members)
            .OrderByDescending(s => s.UpdatedAtUtc)
            .ToListAsync(cancellationToken);

        return squads.Select(MapSquad).ToList();
    }

    public async Task<SquadResult<SquadDto>> GetSquadByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var squad = await dbContext.Squads
            .AsNoTracking()
            .Include(s => s.Members)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

        return squad is null
            ? Fail<SquadDto>(404, "squad nie istnieje")
            : new(true, 200, MapSquad(squad));
    }

    public async Task<SquadResult<SquadDto>> CreateSquadAsync(
        Guid leaderId,
        CreateSquadRequest request,
        CancellationToken cancellationToken = default)
    {
        var name = (request.Name ?? string.Empty).Trim();
        if (name.Length is < 3 or > 80)
        {
            return Fail<SquadDto>(422, "nazwa squadu musi mieć od 3 do 80 znaków");
        }

        if (!TryNormalizeRole(request.CaptainRole ?? "IGL", out var normalizedRole))
        {
            return Fail<SquadDto>(422, "nieprawidłowa rola taktyczna");
        }

        var nameTaken = await dbContext.Squads
            .AnyAsync(s => s.Name.ToLower() == name.ToLower(), cancellationToken);
        if (nameTaken)
        {
            return Fail<SquadDto>(409, "squad o tej nazwie już istnieje");
        }

        var now = DateTime.UtcNow;
        var squad = new Squad
        {
            Id = Guid.NewGuid(),
            LeaderId = leaderId,
            Name = name,
            Tag = NormalizeOptional(request.Tag, 12),
            Description = NormalizeOptional(request.Description, 500),
            TargetRank = NormalizeOptional(request.TargetRank, 64),
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        var captainName = string.IsNullOrWhiteSpace(request.CaptainDisplayName)
            ? "Lider"
            : request.CaptainDisplayName.Trim();

        squad.Members.Add(new SquadMember
        {
            Id = Guid.NewGuid(),
            SquadId = squad.Id,
            UserId = leaderId,
            DisplayName = captainName.Length > 80 ? captainName[..80] : captainName,
            TacticalRole = normalizedRole,
            IsCaptain = true,
            JoinedAtUtc = now
        });

        dbContext.Squads.Add(squad);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new(true, 201, MapSquad(squad));
    }

    public async Task<SquadResult<SquadDto>> UpdateSquadAsync(
        Guid squadId,
        Guid actingUserId,
        bool isAdmin,
        UpdateSquadRequest request,
        CancellationToken cancellationToken = default)
    {
        var squad = await dbContext.Squads
            .Include(s => s.Members)
            .FirstOrDefaultAsync(s => s.Id == squadId, cancellationToken);

        if (squad is null)
        {
            return Fail<SquadDto>(404, "squad nie istnieje");
        }

        if (!isAdmin && squad.LeaderId != actingUserId)
        {
            return Fail<SquadDto>(403, "tylko lider squadu lub administrator może go edytować");
        }

        if (request.Name is not null)
        {
            var newName = request.Name.Trim();
            if (newName.Length is < 3 or > 80)
            {
                return Fail<SquadDto>(422, "nazwa squadu musi mieć od 3 do 80 znaków");
            }

            if (!string.Equals(squad.Name, newName, StringComparison.OrdinalIgnoreCase))
            {
                var taken = await dbContext.Squads
                    .AnyAsync(s => s.Id != squadId && s.Name.ToLower() == newName.ToLower(), cancellationToken);
                if (taken)
                {
                    return Fail<SquadDto>(409, "squad o tej nazwie już istnieje");
                }

                squad.Name = newName;
            }
        }

        if (request.Tag is not null)
        {
            squad.Tag = NormalizeOptional(request.Tag, 12);
        }

        if (request.Description is not null)
        {
            squad.Description = NormalizeOptional(request.Description, 500);
        }

        if (request.TargetRank is not null)
        {
            squad.TargetRank = NormalizeOptional(request.TargetRank, 64);
        }

        squad.UpdatedAtUtc = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);

        return new(true, 200, MapSquad(squad));
    }

    public async Task<SquadResult<object>> DeleteSquadAsync(
        Guid squadId,
        Guid actingUserId,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        var squad = await dbContext.Squads.FirstOrDefaultAsync(s => s.Id == squadId, cancellationToken);
        if (squad is null)
        {
            return Fail<object>(404, "squad nie istnieje");
        }

        if (!isAdmin && squad.LeaderId != actingUserId)
        {
            return Fail<object>(403, "tylko lider squadu lub administrator może go usunąć");
        }

        logoStorage.RemoveLogoFileIfPresent(squad.LogoPath);
        dbContext.Squads.Remove(squad);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new(true, 204);
    }

    public async Task<SquadResult<IReadOnlyList<SquadMemberDto>>> GetMembersAsync(
        Guid squadId,
        CancellationToken cancellationToken = default)
    {
        var exists = await dbContext.Squads.AnyAsync(s => s.Id == squadId, cancellationToken);
        if (!exists)
        {
            return Fail<IReadOnlyList<SquadMemberDto>>(404, "squad nie istnieje");
        }

        var members = await dbContext.SquadMembers
            .AsNoTracking()
            .Where(m => m.SquadId == squadId)
            .OrderByDescending(m => m.IsCaptain)
            .ThenBy(m => m.JoinedAtUtc)
            .Select(m => MapMember(m))
            .ToListAsync(cancellationToken);

        return new(true, 200, members);
    }

    public async Task<SquadResult<SquadMemberDto>> AddMemberAsync(
        Guid squadId,
        Guid actingUserId,
        bool isAdmin,
        AddSquadMemberRequest request,
        CancellationToken cancellationToken = default)
    {
        var squad = await dbContext.Squads
            .Include(s => s.Members)
            .FirstOrDefaultAsync(s => s.Id == squadId, cancellationToken);

        if (squad is null)
        {
            return Fail<SquadMemberDto>(404, "squad nie istnieje");
        }

        if (!isAdmin && squad.LeaderId != actingUserId)
        {
            return Fail<SquadMemberDto>(403, "tylko lider squadu lub administrator może dodawać członków");
        }

        if (squad.Members.Count >= MaxMembersPerSquad)
        {
            return Fail<SquadMemberDto>(422, $"squad może liczyć maksymalnie {MaxMembersPerSquad} członków");
        }

        if (request.UserId == Guid.Empty)
        {
            return Fail<SquadMemberDto>(422, "identyfikator gracza jest wymagany");
        }

        var displayName = (request.DisplayName ?? string.Empty).Trim();
        if (displayName.Length is < 2 or > 80)
        {
            return Fail<SquadMemberDto>(422, "nazwa gracza musi mieć od 2 do 80 znaków");
        }

        if (!TryNormalizeRole(request.TacticalRole, out var normalizedRole))
        {
            return Fail<SquadMemberDto>(422, "dozwolone role: Entry, Anchor, Support, Lurker, IGL, Flex, AWPer");
        }

        if (squad.Members.Any(m => m.UserId == request.UserId))
        {
            return Fail<SquadMemberDto>(409, "ten gracz należy już do squadu");
        }

        var now = DateTime.UtcNow;
        var member = new SquadMember
        {
            Id = Guid.NewGuid(),
            SquadId = squadId,
            UserId = request.UserId,
            DisplayName = displayName,
            TacticalRole = normalizedRole,
            IsCaptain = false,
            JoinedAtUtc = now
        };

        squad.UpdatedAtUtc = now;
        dbContext.SquadMembers.Add(member);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new(true, 201, MapMember(member));
    }

    public async Task<SquadResult<SquadMemberDto>> UpdateMemberAsync(
        Guid squadId,
        Guid memberId,
        Guid actingUserId,
        bool isAdmin,
        UpdateSquadMemberRequest request,
        CancellationToken cancellationToken = default)
    {
        var squad = await dbContext.Squads
            .Include(s => s.Members)
            .FirstOrDefaultAsync(s => s.Id == squadId, cancellationToken);

        if (squad is null)
        {
            return Fail<SquadMemberDto>(404, "squad nie istnieje");
        }

        if (!isAdmin && squad.LeaderId != actingUserId)
        {
            return Fail<SquadMemberDto>(403, "tylko lider squadu lub administrator może edytować skład");
        }

        var member = squad.Members.FirstOrDefault(m => m.Id == memberId);
        if (member is null)
        {
            return Fail<SquadMemberDto>(404, "członek squadu nie istnieje");
        }

        if (!TryNormalizeRole(request.TacticalRole, out var normalizedRole))
        {
            return Fail<SquadMemberDto>(422, "dozwolone role: Entry, Anchor, Support, Lurker, IGL, Flex, AWPer");
        }

        if (!string.IsNullOrWhiteSpace(request.DisplayName))
        {
            var trimmed = request.DisplayName.Trim();
            if (trimmed.Length is < 2 or > 80)
            {
                return Fail<SquadMemberDto>(422, "nazwa gracza musi mieć od 2 do 80 znaków");
            }

            member.DisplayName = trimmed;
        }

        member.TacticalRole = normalizedRole;
        squad.UpdatedAtUtc = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);

        return new(true, 200, MapMember(member));
    }

    public async Task<SquadResult<object>> RemoveMemberAsync(
        Guid squadId,
        Guid memberId,
        Guid actingUserId,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        var squad = await dbContext.Squads
            .Include(s => s.Members)
            .FirstOrDefaultAsync(s => s.Id == squadId, cancellationToken);

        if (squad is null)
        {
            return Fail<object>(404, "squad nie istnieje");
        }

        if (!isAdmin && squad.LeaderId != actingUserId)
        {
            return Fail<object>(403, "tylko lider squadu lub administrator może usuwać członków");
        }

        var member = squad.Members.FirstOrDefault(m => m.Id == memberId);
        if (member is null)
        {
            return Fail<object>(404, "członek squadu nie istnieje");
        }

        if (member.IsCaptain)
        {
            return Fail<object>(422, "nie można usunąć kapitana squadu — usuń cały squad");
        }

        dbContext.SquadMembers.Remove(member);
        squad.UpdatedAtUtc = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);

        return new(true, 204);
    }

    private static bool TryNormalizeRole(string? role, out string normalized)
    {
        if (!string.IsNullOrWhiteSpace(role) && AllowedRoles.TryGetValue(role.Trim(), out var match))
        {
            normalized = match;
            return true;
        }

        normalized = string.Empty;
        return false;
    }

    private static string? NormalizeOptional(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length > maxLength ? trimmed[..maxLength] : trimmed;
    }

    private static SquadDto MapSquad(Squad squad) =>
        new(
            squad.Id,
            squad.LeaderId,
            squad.Name,
            squad.Tag,
            squad.Description,
            squad.TargetRank,
            squad.LogoPath,
            squad.RoleBalanceIndex,
            squad.PredictedWinShare,
            squad.Members.Count,
            squad.CreatedAtUtc,
            squad.UpdatedAtUtc,
            squad.Members
                .OrderByDescending(m => m.IsCaptain)
                .ThenBy(m => m.JoinedAtUtc)
                .Select(MapMember)
                .ToList());

    private static SquadMemberDto MapMember(SquadMember member) =>
        new(
            member.Id,
            member.SquadId,
            member.UserId,
            member.DisplayName,
            member.TacticalRole,
            member.IsCaptain,
            member.JoinedAtUtc);

    private static SquadResult<T> Fail<T>(int statusCode, string error) => new(false, statusCode, default, error);
}
