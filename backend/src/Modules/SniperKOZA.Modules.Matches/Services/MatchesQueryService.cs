using Microsoft.EntityFrameworkCore;
using SniperKOZA.Modules.Matches.Contracts;
using SniperKOZA.Modules.Matches.Entities;
using SniperKOZA.Modules.Matches.Persistence;

namespace SniperKOZA.Modules.Matches.Services;

public sealed class MatchesQueryService(MatchesDbContext dbContext)
{
    public async Task<PagedResult<MatchSummaryDto>> GetMatchesAsync(
        MatchQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        var baseQuery = dbContext.MatchRecords.AsNoTracking().AsQueryable();

        baseQuery = ApplyFilters(baseQuery, query);
        baseQuery = ApplySorting(baseQuery, query);

        var (page, pageSize) = NormalizePaging(query.Page, query.PageSize);
        var totalCount = await baseQuery.CountAsync(cancellationToken);

        var items = await baseQuery
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(m => new MatchSummaryDto(
                m.Id,
                m.MatchId,
                m.MapName,
                m.PlayedAtUtc,
                m.ScoreTeamA,
                m.ScoreTeamB,
                m.ReplayStatus.ToString(),
                m.PlayerStats.Count))
            .ToListAsync(cancellationToken);

        var totalPages = totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize);
        return new PagedResult<MatchSummaryDto>(items, totalCount, page, pageSize, totalPages);
    }

    public async Task<MatchDetailDto?> GetMatchByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await dbContext.MatchRecords
            .AsNoTracking()
            .Where(m => m.Id == id)
            .Select(m => new MatchDetailDto(
                m.Id,
                m.MatchId,
                m.MapName,
                m.PlayedAtUtc,
                m.ScoreTeamA,
                m.ScoreTeamB,
                m.ReplayStatus.ToString(),
                m.CreatedAtUtc,
                m.PlayerStats
                    .OrderBy(p => p.TeamSide)
                    .ThenByDescending(p => p.Adr)
                    .Select(p => new MatchPlayerStatDto(
                        p.SteamId64,
                        p.UserId,
                        p.TeamSide,
                        p.WonMatch,
                        p.Kills,
                        p.Deaths,
                        p.Assists,
                        p.Adr,
                        p.Kast,
                        p.EntrySuccess,
                        p.ClutchWinrate,
                        p.UtilityDamage,
                        p.FlashAssists,
                        p.HeadshotPercent,
                        p.ImpactRating,
                        p.DominantWeaponCategory,
                        null,
                        null,
                        p.FirstKills,
                        p.FirstDeaths,
                        p.TradeKills,
                        p.ConsistencyIndex))
                    .ToList()))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<ServiceResult<MatchSummaryDto>> CreateMatchAsync(
        CreateMatchRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.MatchId) || string.IsNullOrWhiteSpace(request.MapName))
        {
            return ServiceResult<MatchSummaryDto>.Fail(422, "MatchId i MapName sa wymagane.");
        }

        var normalizedId = request.MatchId.Trim();
        var normalizedMap = request.MapName.Trim();
        if (normalizedId.Length > 64 || normalizedMap.Length > 64)
        {
            return ServiceResult<MatchSummaryDto>.Fail(422, "MatchId i MapName moga miec maksymalnie 64 znaki.");
        }

        if (request.ScoreTeamA < 0 || request.ScoreTeamB < 0)
        {
            return ServiceResult<MatchSummaryDto>.Fail(422, "Wynik rund nie moze byc ujemny.");
        }

        var exists = await dbContext.MatchRecords
            .AsNoTracking()
            .AnyAsync(m => m.MatchId == normalizedId, cancellationToken);

        if (exists)
        {
            return ServiceResult<MatchSummaryDto>.Fail(409, $"Mecz o identyfikatorze {normalizedId} juz istnieje.");
        }

        var now = DateTime.UtcNow;
        var entity = new MatchRecord
        {
            Id = Guid.NewGuid(),
            MatchId = normalizedId,
            MapName = normalizedMap,
            PlayedAtUtc = NormalizeUtc(request.PlayedAtUtc) ?? now,
            ScoreTeamA = request.ScoreTeamA,
            ScoreTeamB = request.ScoreTeamB,
            ReplayStatus = request.ReplayStatus,
            CreatedAtUtc = now
        };

        dbContext.MatchRecords.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        return ServiceResult<MatchSummaryDto>.Ok(
            new MatchSummaryDto(entity.Id, entity.MatchId, entity.MapName, entity.PlayedAtUtc, entity.ScoreTeamA, entity.ScoreTeamB, entity.ReplayStatus.ToString(), 0),
            201);
    }

    public async Task<ServiceResult<MatchSummaryDto>> UpdateMatchAsync(
        Guid id,
        UpdateMatchRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.MapName))
        {
            return ServiceResult<MatchSummaryDto>.Fail(422, "MapName jest wymagane.");
        }

        var normalizedMap = request.MapName.Trim();
        if (normalizedMap.Length > 64)
        {
            return ServiceResult<MatchSummaryDto>.Fail(422, "MapName moze miec maksymalnie 64 znaki.");
        }

        if (request.ScoreTeamA < 0 || request.ScoreTeamB < 0)
        {
            return ServiceResult<MatchSummaryDto>.Fail(422, "Wynik rund nie moze byc ujemny.");
        }

        var entity = await dbContext.MatchRecords.FirstOrDefaultAsync(m => m.Id == id, cancellationToken);
        if (entity is null)
        {
            return ServiceResult<MatchSummaryDto>.Fail(404, "Nie znaleziono meczu.");
        }

        entity.MapName = normalizedMap;
        entity.PlayedAtUtc = NormalizeUtc(request.PlayedAtUtc) ?? entity.PlayedAtUtc;
        entity.ScoreTeamA = request.ScoreTeamA;
        entity.ScoreTeamB = request.ScoreTeamB;
        entity.ReplayStatus = request.ReplayStatus;

        await dbContext.SaveChangesAsync(cancellationToken);

        var playerCount = await dbContext.MatchPlayerStats.CountAsync(s => s.MatchRecordId == entity.Id, cancellationToken);
        return ServiceResult<MatchSummaryDto>.Ok(
            new MatchSummaryDto(entity.Id, entity.MatchId, entity.MapName, entity.PlayedAtUtc, entity.ScoreTeamA, entity.ScoreTeamB, entity.ReplayStatus.ToString(), playerCount));
    }

    public async Task<ServiceResult<bool>> DeleteMatchAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await dbContext.MatchRecords
            .Include(m => m.PlayerStats)
            .FirstOrDefaultAsync(m => m.Id == id, cancellationToken);
        if (entity is null)
        {
            return ServiceResult<bool>.Fail(404, "Nie znaleziono meczu.");
        }

        var affectedSteamIds = entity.PlayerStats
            .Select(p => p.SteamId64)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        dbContext.MatchRecords.Remove(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        if (affectedSteamIds.Count > 0)
        {
            await RecalculateCareersAsync(affectedSteamIds, cancellationToken);
        }

        return ServiceResult<bool>.Ok(true, 204);
    }

    public async Task<int> RecalculateCareersAsync(
        IReadOnlyCollection<string>? steamIds = null,
        CancellationToken cancellationToken = default)
    {
        const double alpha = 2.0 / (5.0 + 1.0);
        var statsQuery = dbContext.MatchPlayerStats
            .AsNoTracking()
            .Include(s => s.MatchRecord)
            .AsQueryable();

        if (steamIds is not null && steamIds.Count > 0)
        {
            statsQuery = statsQuery.Where(s => steamIds.Contains(s.SteamId64));
        }

        var allStats = await statsQuery.ToListAsync(cancellationToken);
        var grouped = allStats
            .GroupBy(s => s.SteamId64, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.OrderBy(x => x.MatchRecord.PlayedAtUtc ?? x.MatchRecord.CreatedAtUtc).ToList(), StringComparer.Ordinal);

        var targetIds = steamIds is not null && steamIds.Count > 0
            ? steamIds.ToHashSet(StringComparer.Ordinal)
            : grouped.Keys.ToHashSet(StringComparer.Ordinal);

        var existingCareers = await dbContext.PlayerCareerStats
            .Where(c => targetIds.Contains(c.SteamId64))
            .ToListAsync(cancellationToken);
        var careerMap = existingCareers.ToDictionary(c => c.SteamId64, StringComparer.Ordinal);

        // Remove orphaned career rows for players who no longer have any matches
        if (steamIds is null || steamIds.Count == 0)
        {
            var orphans = await dbContext.PlayerCareerStats
                .Where(c => !grouped.Keys.Contains(c.SteamId64))
                .ToListAsync(cancellationToken);
            if (orphans.Count > 0)
            {
                dbContext.PlayerCareerStats.RemoveRange(orphans);
            }
        }
        else
        {
            foreach (var c in existingCareers.Where(c => !grouped.ContainsKey(c.SteamId64)))
            {
                dbContext.PlayerCareerStats.Remove(c);
            }
        }

        var updated = 0;
        var now = DateTime.UtcNow;
        foreach (var (sid, rows) in grouped)
        {
            if (rows.Count == 0) continue;
            var first = rows[0];
            double adr = first.Adr, kast = first.Kast, entry = first.EntrySuccess;
            double util = first.UtilityDamage, clutch = first.ClutchWinrate;
            double flash = first.FlashAssists, hs = first.HeadshotPercent;

            for (var i = 1; i < rows.Count; i++)
            {
                var r = rows[i];
                adr = alpha * r.Adr + (1.0 - alpha) * adr;
                kast = alpha * r.Kast + (1.0 - alpha) * kast;
                entry = alpha * r.EntrySuccess + (1.0 - alpha) * entry;
                util = alpha * r.UtilityDamage + (1.0 - alpha) * util;
                clutch = alpha * r.ClutchWinrate + (1.0 - alpha) * clutch;
                flash = alpha * r.FlashAssists + (1.0 - alpha) * flash;
                hs = alpha * r.HeadshotPercent + (1.0 - alpha) * hs;
            }

            if (!careerMap.TryGetValue(sid, out var career))
            {
                career = new PlayerCareerStat { Id = Guid.NewGuid(), SteamId64 = sid };
                dbContext.PlayerCareerStats.Add(career);
            }

            career.MatchesCount = rows.Count;
            career.Ema5Adr = Math.Round(adr, 2);
            career.Ema5Kast = Math.Round(kast, 2);
            career.Ema5EntrySuccess = Math.Round(entry, 2);
            career.Ema5UtilityDamage = Math.Round(util, 2);
            career.Ema5ClutchWinrate = Math.Round(clutch, 2);
            career.Ema5FlashAssists = Math.Round(flash, 2);
            career.Ema5HeadshotPercent = Math.Round(hs, 2);
            career.UpdatedAtUtc = now;
            updated++;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return updated;
    }

    public async Task<PagedResult<PlayerMatchHistoryItemDto>> GetPlayerMatchesAsync(
        string steamId64,
        MatchQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        var normalizedSteamId = steamId64.Trim();
        var baseQuery = dbContext.MatchPlayerStats
            .AsNoTracking()
            .Where(s => s.SteamId64 == normalizedSteamId);

        if (!string.IsNullOrWhiteSpace(query.MapName))
        {
            var map = query.MapName.Trim().ToLower();
            baseQuery = baseQuery.Where(s => s.MatchRecord.MapName.ToLower() == map);
        }

        if (query.ReplayStatus.HasValue)
        {
            baseQuery = baseQuery.Where(s => s.MatchRecord.ReplayStatus == query.ReplayStatus.Value);
        }

        if (query.FromUtc.HasValue)
        {
            var fromUtc = NormalizeUtc(query.FromUtc.Value);
            baseQuery = baseQuery.Where(s => s.MatchRecord.PlayedAtUtc >= fromUtc);
        }

        if (query.ToUtc.HasValue)
        {
            var toUtc = NormalizeUtc(query.ToUtc.Value);
            baseQuery = baseQuery.Where(s => s.MatchRecord.PlayedAtUtc <= toUtc);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            baseQuery = baseQuery.Where(s =>
                s.MatchRecord.MatchId.ToLower().Contains(term) ||
                s.MatchRecord.MapName.ToLower().Contains(term));
        }

        var desc = !string.Equals(query.SortDirection, "asc", StringComparison.OrdinalIgnoreCase);
        baseQuery = query.SortBy?.ToLowerInvariant() switch
        {
            "adr" => desc ? baseQuery.OrderByDescending(s => s.Adr) : baseQuery.OrderBy(s => s.Adr),
            "kast" => desc ? baseQuery.OrderByDescending(s => s.Kast) : baseQuery.OrderBy(s => s.Kast),
            "mapname" => desc ? baseQuery.OrderByDescending(s => s.MatchRecord.MapName) : baseQuery.OrderBy(s => s.MatchRecord.MapName),
            _ => desc ? baseQuery.OrderByDescending(s => s.MatchRecord.PlayedAtUtc) : baseQuery.OrderBy(s => s.MatchRecord.PlayedAtUtc)
        };

        var (page, pageSize) = NormalizePaging(query.Page, query.PageSize);
        var totalCount = await baseQuery.CountAsync(cancellationToken);

        var items = await baseQuery
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(s => new PlayerMatchHistoryItemDto(
                s.MatchRecordId,
                s.MatchRecord.MatchId,
                s.MatchRecord.MapName,
                s.MatchRecord.PlayedAtUtc,
                s.MatchRecord.ScoreTeamA,
                s.MatchRecord.ScoreTeamB,
                s.WonMatch,
                s.Kills,
                s.Deaths,
                s.Assists,
                s.Adr,
                s.Kast,
                s.HeadshotPercent,
                s.ImpactRating,
                s.TeamSide,
                s.DominantWeaponCategory))
            .ToListAsync(cancellationToken);

        var totalPages = totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize);
        return new PagedResult<PlayerMatchHistoryItemDto>(items, totalCount, page, pageSize, totalPages);
    }

    public async Task<PlayerCareerDto?> GetPlayerCareerAsync(string steamId64, CancellationToken cancellationToken = default)
    {
        var normalized = steamId64.Trim();
        return await dbContext.PlayerCareerStats
            .AsNoTracking()
            .Where(c => c.SteamId64 == normalized)
            .Select(c => new PlayerCareerDto(
                c.SteamId64,
                c.UserId,
                c.MatchesCount,
                c.Ema5Adr,
                c.Ema5Kast,
                c.Ema5EntrySuccess,
                c.Ema5UtilityDamage,
                c.Ema5ClutchWinrate,
                c.Ema5FlashAssists,
                c.Ema5HeadshotPercent,
                c.FcmMembershipJson,
                c.DominantTacticalRole,
                c.DominantWeaponRole,
                c.UpdatedAtUtc))
            .FirstOrDefaultAsync(cancellationToken);
    }

    private static IQueryable<MatchRecord> ApplyFilters(IQueryable<MatchRecord> queryable, MatchQueryParameters query)
    {
        if (!string.IsNullOrWhiteSpace(query.MapName))
        {
            var map = query.MapName.Trim().ToLower();
            queryable = queryable.Where(m => m.MapName.ToLower() == map);
        }

        if (query.ReplayStatus.HasValue)
        {
            queryable = queryable.Where(m => m.ReplayStatus == query.ReplayStatus.Value);
        }

        if (query.FromUtc.HasValue)
        {
            var fromUtc = NormalizeUtc(query.FromUtc.Value);
            queryable = queryable.Where(m => m.PlayedAtUtc >= fromUtc);
        }

        if (query.ToUtc.HasValue)
        {
            var toUtc = NormalizeUtc(query.ToUtc.Value);
            queryable = queryable.Where(m => m.PlayedAtUtc <= toUtc);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            queryable = queryable.Where(m =>
                m.MatchId.ToLower().Contains(term) ||
                m.MapName.ToLower().Contains(term));
        }

        return queryable;
    }

    private static IQueryable<MatchRecord> ApplySorting(IQueryable<MatchRecord> queryable, MatchQueryParameters query)
    {
        var desc = !string.Equals(query.SortDirection, "asc", StringComparison.OrdinalIgnoreCase);

        return query.SortBy?.ToLowerInvariant() switch
        {
            "mapname" => desc ? queryable.OrderByDescending(m => m.MapName) : queryable.OrderBy(m => m.MapName),
            "scorea" => desc ? queryable.OrderByDescending(m => m.ScoreTeamA) : queryable.OrderBy(m => m.ScoreTeamA),
            "createdat" => desc ? queryable.OrderByDescending(m => m.CreatedAtUtc) : queryable.OrderBy(m => m.CreatedAtUtc),
            _ => desc ? queryable.OrderByDescending(m => m.PlayedAtUtc) : queryable.OrderBy(m => m.PlayedAtUtc)
        };
    }

    private static (int Page, int PageSize) NormalizePaging(int page, int pageSize)
    {
        var safePage = Math.Max(1, page);
        var safeSize = Math.Clamp(pageSize, 1, 100);
        return (safePage, safeSize);
    }

    // Npgsql wymaga DateTimeKind.Utc przy kolumnach timestamptz
    private static DateTime? NormalizeUtc(DateTime? value)
    {
        if (!value.HasValue)
        {
            return null;
        }

        return value.Value.Kind switch
        {
            DateTimeKind.Utc => value.Value,
            DateTimeKind.Local => value.Value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value.Value, DateTimeKind.Utc)
        };
    }
}
