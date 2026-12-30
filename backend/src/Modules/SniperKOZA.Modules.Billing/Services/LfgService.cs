using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SniperKOZA.Modules.Billing.Contracts;
using SniperKOZA.Modules.Billing.Entities;
using SniperKOZA.Modules.Billing.Persistence;
using SniperKOZA.Shared.Contracts.Fuzzy;
using SniperKOZA.Shared.Contracts.Matches;
using SniperKOZA.Shared.Contracts.Squads;

namespace SniperKOZA.Modules.Billing.Services;

public sealed class LfgService(
    BillingDbContext dbContext,
    ISquadProfileReader squadProfileReader,
    IPlayerFcmProfileReader playerFcmProfileReader)
{
    private static readonly string[] CanonicalRoles = ["Entry", "Support", "Anchor", "AWPer", "IGL"];
    private static readonly HashSet<string> AllowedRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        "Entry", "Support", "Anchor", "AWPer", "IGL", "Flex"
    };

    public async Task<PagedResult<LfgPostDto>> GetPostsAsync(
        Guid? squadId,
        LfgPostQueryParameters query,
        CancellationToken cancellationToken)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var baseQuery = dbContext.LfgPosts.AsNoTracking();

        if (squadId.HasValue)
        {
            baseQuery = baseQuery.Where(p => p.SquadId == squadId.Value);
        }

        if (query.OnlyActive ?? true)
        {
            baseQuery = baseQuery.Where(p => p.IsActive);
        }

        if (!string.IsNullOrWhiteSpace(query.DesiredRole))
        {
            var role = query.DesiredRole.Trim();
            baseQuery = baseQuery.Where(p => EF.Functions.ILike(p.DesiredRole, role));
        }

        if (query.MinRank.HasValue)
        {
            baseQuery = baseQuery.Where(p => p.MinRank >= query.MinRank.Value);
        }

        if (query.MaxRank.HasValue)
        {
            baseQuery = baseQuery.Where(p => p.MinRank <= query.MaxRank.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Map))
        {
            var map = query.Map.Trim();
            baseQuery = baseQuery.Where(p => EF.Functions.ILike(p.PreferredMaps, $"%{map}%"));
        }

        if (query.IsPromoted.HasValue)
        {
            baseQuery = baseQuery.Where(p => p.IsPromoted == query.IsPromoted.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            baseQuery = baseQuery.Where(p =>
                EF.Functions.ILike(p.Title, $"%{term}%") ||
                EF.Functions.ILike(p.Description, $"%{term}%") ||
                EF.Functions.ILike(p.SquadName, $"%{term}%"));
        }

        var descending = !string.Equals(query.SortDirection, "asc", StringComparison.OrdinalIgnoreCase);
        var sortBy = query.SortBy?.Trim().ToLowerInvariant();

        baseQuery = sortBy switch
        {
            "minrank" => descending
                ? baseQuery.OrderByDescending(p => p.IsPromoted).ThenByDescending(p => p.MinRank).ThenByDescending(p => p.CreatedAtUtc)
                : baseQuery.OrderByDescending(p => p.IsPromoted).ThenBy(p => p.MinRank).ThenBy(p => p.CreatedAtUtc),
            "desiredrole" => descending
                ? baseQuery.OrderByDescending(p => p.IsPromoted).ThenByDescending(p => p.DesiredRole).ThenByDescending(p => p.CreatedAtUtc)
                : baseQuery.OrderByDescending(p => p.IsPromoted).ThenBy(p => p.DesiredRole).ThenBy(p => p.CreatedAtUtc),
            "title" => descending
                ? baseQuery.OrderByDescending(p => p.IsPromoted).ThenByDescending(p => p.Title).ThenByDescending(p => p.CreatedAtUtc)
                : baseQuery.OrderByDescending(p => p.IsPromoted).ThenBy(p => p.Title).ThenBy(p => p.CreatedAtUtc),
            _ => descending
                ? baseQuery.OrderByDescending(p => p.IsPromoted).ThenByDescending(p => p.CreatedAtUtc).ThenByDescending(p => p.Id)
                : baseQuery.OrderByDescending(p => p.IsPromoted).ThenBy(p => p.CreatedAtUtc).ThenBy(p => p.Id)
        };

        var totalCount = await baseQuery.CountAsync(cancellationToken);
        var totalPages = totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize);

        var rawItems = await baseQuery
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = rawItems.Select(ToDto).ToList();

        return new PagedResult<LfgPostDto>(items, page, pageSize, totalCount, totalPages);
    }

    public async Task<LfgPostDto?> GetPostByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var post = await dbContext.LfgPosts
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        return post is null ? null : ToDto(post);
    }

    public async Task<BillingOperationResult<LfgPostDto>> CreatePostAsync(
        Guid actorUserId,
        bool isAdmin,
        CreateLfgPostRequest request,
        CancellationToken cancellationToken)
    {
        var validationError = ValidatePostInput(request.Title, request.Description, request.DesiredRole, request.MinRank, request.PreferredMaps);
        if (validationError is not null)
        {
            return BillingOperationResult<LfgPostDto>.Fail(422, validationError);
        }

        var squad = await squadProfileReader.GetSquadForLfgAsync(request.SquadId, cancellationToken);
        if (squad is null)
        {
            return BillingOperationResult<LfgPostDto>.Fail(404, $"Squad {request.SquadId} was not found.");
        }

        if (!isAdmin && squad.LeaderId != actorUserId)
        {
            return BillingOperationResult<LfgPostDto>.Fail(403, "Only the squad leader or an administrator can publish LFG posts for this squad.");
        }

        var now = DateTime.UtcNow;
        var post = new LfgPost
        {
            Id = Guid.NewGuid(),
            SquadId = squad.Id,
            AuthorUserId = actorUserId,
            SquadName = squad.Name,
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            DesiredRole = NormalizeRole(request.DesiredRole),
            MinRank = request.MinRank,
            PreferredMaps = SerializeMaps(request.PreferredMaps),
            IsActive = true,
            IsPromoted = false,
            PromotedUntilUtc = null,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        dbContext.LfgPosts.Add(post);
        await dbContext.SaveChangesAsync(cancellationToken);

        return BillingOperationResult<LfgPostDto>.Created(ToDto(post));
    }

    public async Task<BillingOperationResult<LfgPostDto>> UpdatePostAsync(
        Guid id,
        Guid actorUserId,
        bool isAdmin,
        UpdateLfgPostRequest request,
        CancellationToken cancellationToken)
    {
        var validationError = ValidatePostInput(request.Title, request.Description, request.DesiredRole, request.MinRank, request.PreferredMaps);
        if (validationError is not null)
        {
            return BillingOperationResult<LfgPostDto>.Fail(422, validationError);
        }

        var post = await dbContext.LfgPosts.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (post is null)
        {
            return BillingOperationResult<LfgPostDto>.Fail(404, $"LFG post {id} was not found.");
        }

        if (!isAdmin && post.AuthorUserId != actorUserId)
        {
            var squad = await squadProfileReader.GetSquadForLfgAsync(post.SquadId, cancellationToken);
            if (squad is null || squad.LeaderId != actorUserId)
            {
                return BillingOperationResult<LfgPostDto>.Fail(403, "You do not have permission to update this LFG post.");
            }
        }

        post.Title = request.Title.Trim();
        post.Description = request.Description.Trim();
        post.DesiredRole = NormalizeRole(request.DesiredRole);
        post.MinRank = request.MinRank;
        post.PreferredMaps = SerializeMaps(request.PreferredMaps);
        post.IsActive = request.IsActive;
        post.UpdatedAtUtc = DateTime.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken);

        return BillingOperationResult<LfgPostDto>.Ok(ToDto(post));
    }

    public async Task<BillingOperationResult<bool>> DeletePostAsync(
        Guid id,
        Guid actorUserId,
        bool isAdmin,
        CancellationToken cancellationToken)
    {
        var post = await dbContext.LfgPosts.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (post is null)
        {
            return BillingOperationResult<bool>.Fail(404, $"LFG post {id} was not found.");
        }

        if (!isAdmin && post.AuthorUserId != actorUserId)
        {
            var squad = await squadProfileReader.GetSquadForLfgAsync(post.SquadId, cancellationToken);
            if (squad is null || squad.LeaderId != actorUserId)
            {
                return BillingOperationResult<bool>.Fail(403, "You do not have permission to delete this LFG post.");
            }
        }

        dbContext.LfgPosts.Remove(post);
        await dbContext.SaveChangesAsync(cancellationToken);

        return BillingOperationResult<bool>.Ok(true);
    }

    public async Task<BillingOperationResult<LfgMatchmakingResponse>> MatchCandidatesAsync(
        Guid postId,
        int limit,
        CancellationToken cancellationToken)
    {
        var post = await dbContext.LfgPosts
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == postId, cancellationToken);

        if (post is null)
        {
            return BillingOperationResult<LfgMatchmakingResponse>.Fail(404, $"LFG post {postId} was not found.");
        }

        var squad = await squadProfileReader.GetSquadForLfgAsync(post.SquadId, cancellationToken);
        var existingRoles = squad?.MemberRoles ?? Array.Empty<string>();
        var missingRoles = CanonicalRoles
            .Where(role => !existingRoles.Any(r => string.Equals(r, role, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        var profiles = await playerFcmProfileReader.GetPlayerProfilesAsync(null, cancellationToken);
        var maxResults = Math.Clamp(limit, 1, 50);

        var ranked = profiles
            .Select(profile => ScoreCandidate(profile, post.DesiredRole, missingRoles))
            .OrderByDescending(c => c.MatchScore)
            .ThenByDescending(c => c.RoleMembershipScore)
            .ThenByDescending(c => c.Ema5Adr)
            .Take(maxResults)
            .ToList();

        return BillingOperationResult<LfgMatchmakingResponse>.Ok(
            new LfgMatchmakingResponse(
                post.Id,
                post.SquadId,
                post.DesiredRole,
                missingRoles,
                ranked));
    }

    private static LfgCandidateMatchDto ScoreCandidate(
        PlayerFcmProfileDto profile,
        string desiredRole,
        IReadOnlyList<string> missingRoles)
    {
        var memberships = ParseFcmMembership(profile.FcmMembershipJson, profile.DominantTacticalRole, profile.DominantWeaponRole);
        var dominantRole = string.IsNullOrWhiteSpace(profile.DominantTacticalRole)
            ? memberships.OrderByDescending(kv => kv.Value).Select(kv => kv.Key).FirstOrDefault() ?? "Flex"
            : profile.DominantTacticalRole;

        double targetMembership;
        if (string.Equals(desiredRole, "Flex", StringComparison.OrdinalIgnoreCase))
        {
            targetMembership = memberships.Count > 0 ? memberships.Values.Max() : 0.5;
        }
        else
        {
            targetMembership = memberships.TryGetValue(desiredRole, out var directValue)
                ? directValue
                : (string.Equals(dominantRole, desiredRole, StringComparison.OrdinalIgnoreCase) ? 0.75 : 0.15);
        }

        var roleMembershipScore = Math.Round(Math.Clamp(targetMembership * 100.0, 0.0, 100.0), 2);

        var coveredGaps = missingRoles
            .Where(gap => memberships.TryGetValue(gap, out var val) && val >= 0.25)
            .ToList();

        var gapCoverageBonus = missingRoles.Count == 0
            ? 0.0
            : Math.Round(Math.Min(25.0, coveredGaps.Count * (25.0 / missingRoles.Count)), 2);

        var adrComponent = Math.Clamp(profile.Ema5Adr / 110.0, 0.0, 1.0) * 10.0;
        var kastComponent = Math.Clamp(profile.Ema5Kast / 100.0, 0.0, 1.0) * 5.0;
        var totalScore = Math.Round(
            Math.Clamp((roleMembershipScore * 0.65) + gapCoverageBonus + adrComponent + kastComponent, 0.0, 100.0),
            2);

        var gapNote = coveredGaps.Count > 0
            ? $"Covers squad tactical gaps: {string.Join(", ", coveredGaps)}."
            : "No extra tactical gap coverage beyond primary role.";

        var explanation = $"FCM membership for {desiredRole} is {targetMembership:P0} (dominant: {dominantRole}). {gapNote} Recent EMA-5 form: {profile.Ema5Adr:F1} ADR, {profile.Ema5Kast:F1}% KAST.";

        return new LfgCandidateMatchDto(
            profile.UserId,
            profile.SteamId64,
            dominantRole,
            totalScore,
            roleMembershipScore,
            gapCoverageBonus,
            Math.Round(profile.Ema5Adr, 2),
            Math.Round(profile.Ema5Kast, 2),
            explanation);
    }

    private static Dictionary<string, double> ParseFcmMembership(
        string? json,
        string? dominantRole,
        string? dominantWeaponRole = null)
    {
        var raw = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(json))
        {
            try
            {
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.ValueKind == JsonValueKind.Object)
                {
                    foreach (var prop in doc.RootElement.EnumerateObject())
                    {
                        if (prop.Value.TryGetDouble(out var val))
                        {
                            raw[prop.Name] = Math.Clamp(val, 0.0, 1.0);
                        }
                    }
                }
                else if (doc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    var index = 0;
                    foreach (var item in doc.RootElement.EnumerateArray())
                    {
                        if (index >= CanonicalRoles.Length)
                        {
                            break;
                        }

                        if (item.TryGetDouble(out var val))
                        {
                            raw[CanonicalRoles[index]] = Math.Clamp(val, 0.0, 1.0);
                        }
                        index++;
                    }
                }
            }
            catch (JsonException)
            {
            }
        }

        if (raw.Count == 0 && !string.IsNullOrWhiteSpace(dominantRole))
        {
            raw[dominantRole] = 0.70;
        }

        return FcmRoleMapper.ToCanonicalMemberships(raw, dominantWeaponRole);
    }

    private static string? ValidatePostInput(
        string title,
        string description,
        string desiredRole,
        int minRank,
        IReadOnlyList<string> preferredMaps)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length < 4 || title.Trim().Length > 140)
        {
            return "Title must be between 4 and 140 characters.";
        }

        if (string.IsNullOrWhiteSpace(description) || description.Trim().Length < 10 || description.Trim().Length > 1200)
        {
            return "Description must be between 10 and 1200 characters.";
        }

        if (string.IsNullOrWhiteSpace(desiredRole) || !AllowedRoles.Contains(desiredRole.Trim()))
        {
            return "DesiredRole must be one of: Entry, Support, Anchor, AWPer, IGL, Flex.";
        }

        if (minRank < 0 || minRank > 40000)
        {
            return "MinRank must be between 0 and 40000.";
        }

        if (preferredMaps is null || preferredMaps.Count == 0)
        {
            return "At least one preferred map is required.";
        }

        return null;
    }

    private static string NormalizeRole(string role) =>
        AllowedRoles.FirstOrDefault(r => string.Equals(r, role.Trim(), StringComparison.OrdinalIgnoreCase)) ?? "Flex";

    private static string SerializeMaps(IReadOnlyList<string> maps) =>
        string.Join(",", maps.Select(m => m.Trim()).Where(m => m.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase));

    private static LfgPostDto ToDto(LfgPost post) =>
        new(
            post.Id,
            post.SquadId,
            post.AuthorUserId,
            post.SquadName,
            post.Title,
            post.Description,
            post.DesiredRole,
            post.MinRank,
            post.PreferredMaps.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            post.IsActive,
            post.IsPromoted,
            post.PromotedUntilUtc,
            post.CreatedAtUtc,
            post.UpdatedAtUtc);
}
