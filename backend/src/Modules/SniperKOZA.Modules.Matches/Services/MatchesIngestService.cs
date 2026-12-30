using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SniperKOZA.Modules.Matches.Contracts;
using SniperKOZA.Modules.Matches.Entities;
using SniperKOZA.Modules.Matches.Options;
using SniperKOZA.Modules.Matches.Persistence;
using SniperKOZA.Shared.Contracts.Identity;

namespace SniperKOZA.Modules.Matches.Services;

public sealed class MatchesIngestService(
    MatchesDbContext dbContext,
    ISteamLinkReader steamLinkReader,
    IIngestQueuePublisher queuePublisher,
    IOptions<IngestOptions> ingestOptions,
    IFuzzyAiClient? fuzzyAiClient = null)
{
    private static readonly string[] AllowedExtensions = [".dem", ".bz2"];

    public async Task<ServiceResult<IngestSyncResponse>> QueueSteamSyncAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var link = await steamLinkReader.GetByUserIdAsync(userId, cancellationToken);
        if (link is null)
        {
            return ServiceResult<IngestSyncResponse>.Fail(404, "Konto nie ma podpietego SteamID64 i Game Authentication Code.");
        }

        if (string.IsNullOrWhiteSpace(link.AuthCodeEnc))
        {
            return ServiceResult<IngestSyncResponse>.Fail(422, "Zalogowales sie przez Steam OpenID, ale brakuje Game Authentication Code. Dodaj go w zakladce Account (/auth), aby uruchomic synchronizacje Steam GC.");
        }

        // nie dublujemy aktywnej synchronizacji dla tego samego gracza
        var hasPendingSync = await dbContext.IngestJobs
            .AsNoTracking()
            .AnyAsync(j =>
                j.UserId == userId &&
                j.SourceType == IngestSourceType.SteamGc &&
                (j.Status == IngestJobStatus.Queued || j.Status == IngestJobStatus.Resolving || j.Status == IngestJobStatus.Parsing),
                cancellationToken);

        if (hasPendingSync)
        {
            return ServiceResult<IngestSyncResponse>.Fail(409, "Synchronizacja Steam dla tego konta juz trwa.");
        }

        var now = DateTime.UtcNow;
        var job = new IngestJob
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            SteamId64 = link.SteamId64,
            SourceType = IngestSourceType.SteamGc,
            Status = IngestJobStatus.Queued,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        dbContext.IngestJobs.Add(job);
        await dbContext.SaveChangesAsync(cancellationToken);

        var queued = await queuePublisher.PublishGcResolveAsync(
            new GcResolveQueueMessage(job.Id, userId, link.SteamId64, link.AuthCodeEnc, link.KnownSharecode, now),
            cancellationToken);

        var msg = queued
            ? "Zadanie synchronizacji Steam zostalo zakolejkowane w Redis."
            : "Zadanie zapisane w bazie (Redis chwilowo niedostepny).";

        return ServiceResult<IngestSyncResponse>.Ok(
            new IngestSyncResponse(job.Id, link.SteamId64, job.Status.ToString(), queued, msg),
            202);
    }

    public async Task<ServiceResult<IngestUploadResponse>> QueueManualUploadAsync(
        Guid userId,
        string steamId64,
        Stream fileStream,
        string originalFileName,
        long fileLength,
        CancellationToken cancellationToken = default,
        DateTime? playedAtUtc = null)
    {
        if (!IsValidSteamId64(steamId64))
        {
            return ServiceResult<IngestUploadResponse>.Fail(422, "Niepoprawny format SteamID64 (wymagane 17 cyfr zaczynajacych sie od 7656119).");
        }

        if (fileLength <= 0)
        {
            return ServiceResult<IngestUploadResponse>.Fail(422, "Przeslany plik demo jest pusty.");
        }

        var options = ingestOptions.Value;
        var maxBytes = (long)options.MaxDemoSizeMb * 1024L * 1024L;
        if (fileLength > maxBytes)
        {
            return ServiceResult<IngestUploadResponse>.Fail(422, $"Plik przekracza limit {options.MaxDemoSizeMb} MB.");
        }

        var safeExtension = ExtractAllowedDemoExtension(originalFileName);
        if (safeExtension is null)
        {
            return ServiceResult<IngestUploadResponse>.Fail(422, "Dozwolone sa wylacznie pliki .dem oraz .dem.bz2.");
        }

        // losowa nazwa pliku zamiast nazwy od uzytkownika chroni przed Path Traversal
        Directory.CreateDirectory(options.DemoTempDirectory);
        var tempFileName = $"{Path.GetFileNameWithoutExtension(Path.GetRandomFileName())}{safeExtension}";
        var fullPath = Path.Combine(options.DemoTempDirectory, tempFileName);

        await using (var targetStream = File.Create(fullPath))
        {
            await fileStream.CopyToAsync(targetStream, cancellationToken);
        }

        var now = DateTime.UtcNow;
        var normalizedSteamId = steamId64.Trim();
        var job = new IngestJob
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            SteamId64 = normalizedSteamId,
            SourceType = IngestSourceType.ManualUpload,
            TempFilePath = fullPath,
            Status = IngestJobStatus.Queued,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        dbContext.IngestJobs.Add(job);
        await dbContext.SaveChangesAsync(cancellationToken);

        DateTime? normalizedPlayedAt = playedAtUtc.HasValue
            ? DateTime.SpecifyKind(playedAtUtc.Value.ToUniversalTime(), DateTimeKind.Utc)
            : null;

        var queued = await queuePublisher.PublishDemoParseAsync(
            new DemoParseQueueMessage(job.Id, userId, normalizedSteamId, fullPath, IngestSourceType.ManualUpload, now, normalizedPlayedAt),
            cancellationToken);

        var msg = queued
            ? "Plik demo zapisany i zakolejkowany do parsowania."
            : "Plik demo zapisany w kolejce DB (Redis chwilowo niedostepny).";

        return ServiceResult<IngestUploadResponse>.Ok(
            new IngestUploadResponse(job.Id, normalizedSteamId, job.Status.ToString(), queued, msg),
            202);
    }

    public async Task<ServiceResult<IngestCallbackResponse>> HandleCallbackAsync(
        IngestCallbackRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.MatchId))
        {
            return ServiceResult<IngestCallbackResponse>.Fail(422, "Brak wymaganego identyfikatora meczu MatchId.");
        }

        var normalizedMatchId = request.MatchId.Trim();
        if (normalizedMatchId.Length > 64)
        {
            return ServiceResult<IngestCallbackResponse>.Fail(422, "MatchId moze miec maksymalnie 64 znaki.");
        }

        if (request.ScoreTeamA < 0 || request.ScoreTeamB < 0)
        {
            return ServiceResult<IngestCallbackResponse>.Fail(422, "Wynik rund nie moze byc ujemny.");
        }

        var now = DateTime.UtcNow;

        // sprawdzenie idempotentnosci: ten sam mecz nie moze ponownie nabijac EMA-5
        var existingMatch = await dbContext.MatchRecords
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.MatchId == normalizedMatchId, cancellationToken);

        if (existingMatch is not null)
        {
            await MarkJobStatusAsync(request.JobId, normalizedMatchId, IngestJobStatus.Completed, null, now, cancellationToken);
            return ServiceResult<IngestCallbackResponse>.Ok(new IngestCallbackResponse(normalizedMatchId, true, 0));
        }

        if (request.ReplayStatus == ReplayStatus.Failed)
        {
            await MarkJobStatusAsync(
                request.JobId,
                normalizedMatchId,
                IngestJobStatus.Failed,
                request.ErrorMessage ?? "Blad parsowania pliku demo.",
                now,
                cancellationToken);

            return ServiceResult<IngestCallbackResponse>.Ok(new IngestCallbackResponse(normalizedMatchId, false, 0));
        }

        var playedAtUtc = request.PlayedAtUtc switch
        {
            null => now,
            { Kind: DateTimeKind.Utc } dt => dt,
            { Kind: DateTimeKind.Local } dt => dt.ToUniversalTime(),
            var dt => DateTime.SpecifyKind(dt.Value, DateTimeKind.Utc)
        };

        var match = new MatchRecord
        {
            Id = Guid.NewGuid(),
            MatchId = normalizedMatchId,
            MapName = string.IsNullOrWhiteSpace(request.MapName) ? "unknown" : request.MapName.Trim()[..Math.Min(request.MapName.Trim().Length, 64)],
            PlayedAtUtc = playedAtUtc,
            ScoreTeamA = request.ScoreTeamA,
            ScoreTeamB = request.ScoreTeamB,
            ReplayStatus = request.ReplayStatus,
            CreatedAtUtc = now
        };

        dbContext.MatchRecords.Add(match);

        var updatedPlayers = 0;
        var seenSteamIds = new HashSet<string>(StringComparer.Ordinal);
        var players = request.Players ?? [];

        foreach (var player in players)
        {
            if (string.IsNullOrWhiteSpace(player.SteamId64))
            {
                continue;
            }

            var steamId = player.SteamId64.Trim();
            if (!seenSteamIds.Add(steamId))
            {
                continue;
            }

            var linkedUserId = await steamLinkReader.FindUserIdBySteamIdAsync(steamId, cancellationToken);

            var stat = new MatchPlayerStat
            {
                Id = Guid.NewGuid(),
                MatchRecordId = match.Id,
                SteamId64 = steamId,
                UserId = linkedUserId,
                TeamSide = player.TeamSide,
                WonMatch = player.WonMatch,
                Kills = player.Kills,
                Deaths = player.Deaths,
                Assists = player.Assists,
                Adr = player.Adr,
                Kast = player.Kast,
                EntrySuccess = player.EntrySuccess,
                FirstKills = player.FirstKills,
                FirstDeaths = player.FirstDeaths,
                TradeKills = player.TradeKills,
                ClutchWinrate = player.ClutchWinrate,
                UtilityDamage = player.UtilityDamage,
                FlashAssists = player.FlashAssists,
                HeadshotPercent = player.HeadshotPercent,
                ImpactRating = player.ImpactRating,
                ConsistencyIndex = player.ConsistencyIndex,
                DominantWeaponCategory = player.DominantWeaponCategory,
                CreatedAtUtc = now
            };

            dbContext.MatchPlayerStats.Add(stat);

            var career = await dbContext.PlayerCareerStats
                .FirstOrDefaultAsync(c => c.SteamId64 == steamId, cancellationToken);

            if (career is null)
            {
                career = new PlayerCareerStat
                {
                    Id = Guid.NewGuid(),
                    SteamId64 = steamId,
                    UserId = linkedUserId
                };
                dbContext.PlayerCareerStats.Add(career);
            }

            var isQualifyingMatch = CareerStatsCalculator.HasEnoughRounds(match.ScoreTeamA, match.ScoreTeamB);
            var hasExistingQualifying = !isQualifyingMatch && await dbContext.MatchPlayerStats
                .AsNoTracking()
                .AnyAsync(
                    s => s.SteamId64 == steamId &&
                         s.MatchRecordId != match.Id &&
                         s.MatchRecord.ScoreTeamA + s.MatchRecord.ScoreTeamB >= CareerStatsCalculator.MinTotalRounds,
                    cancellationToken);

            if (isQualifyingMatch || !hasExistingQualifying)
            {
                CareerStatsCalculator.ApplyMatch(career, stat, now);
                await TryApplyFcmProfileAsync(career, stat.DominantWeaponCategory, cancellationToken);
            }
            else
            {
                // Krotki mecz (<10 rund): zachowujemy w historii i liczniku, ale nie psujemy EMA-5 ani roli FCM
                career.MatchesCount += 1;
                career.UserId ??= linkedUserId;
                career.UpdatedAtUtc = now;
            }
            updatedPlayers++;
        }

        await MarkJobStatusAsync(request.JobId, normalizedMatchId, IngestJobStatus.Completed, null, now, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        return ServiceResult<IngestCallbackResponse>.Ok(new IngestCallbackResponse(normalizedMatchId, false, updatedPlayers));
    }

    private async Task TryApplyFcmProfileAsync(
        PlayerCareerStat career,
        string? weaponCategory,
        CancellationToken cancellationToken)
    {
        if (fuzzyAiClient is null)
        {
            return;
        }

        var response = await fuzzyAiClient.ProfilePlayerAsync(
            new FuzzyProfileRequest(
                Adr: Math.Max(0.0, career.Ema5Adr),
                Kast: Math.Clamp(career.Ema5Kast, 0.0, 100.0),
                EntrySuccess: Math.Clamp(career.Ema5EntrySuccess, 0.0, 100.0),
                UtilityDamage: Math.Max(0.0, career.Ema5UtilityDamage),
                ClutchWinrate: Math.Clamp(career.Ema5ClutchWinrate, 0.0, 100.0),
                FlashAssists: Math.Max(0.0, career.Ema5FlashAssists),
                HeadshotPercent: Math.Clamp(career.Ema5HeadshotPercent, 0.0, 100.0),
                DominantWeaponCategory: string.IsNullOrWhiteSpace(weaponCategory) ? "Rifle" : weaponCategory.Trim()),
            cancellationToken);

        if (!response.Success || response.Data is null)
        {
            return;
        }

        career.FcmMembershipJson = JsonSerializer.Serialize(response.Data.Memberships);
        career.DominantTacticalRole = response.Data.IsFlex ? "Flex" : response.Data.DominantRole;
        career.DominantWeaponRole = response.Data.WeaponStyle;
    }

    /// <summary>Przelicza i zapisuje profil FCM dla istniejącego rekordu kariery gracza.</summary>
    public async Task<ServiceResult<PlayerCareerDto>> RecomputePlayerFcmAsync(
        string steamId64,
        CancellationToken cancellationToken = default)
    {
        if (!IsValidSteamId64(steamId64))
        {
            return ServiceResult<PlayerCareerDto>.Fail(422, "Niepoprawny format SteamID64.");
        }

        if (fuzzyAiClient is null)
        {
            return ServiceResult<PlayerCareerDto>.Fail(503, "Klient fuzzy-ai nie jest skonfigurowany.");
        }

        var normalized = steamId64.Trim();
        var career = await dbContext.PlayerCareerStats
            .FirstOrDefaultAsync(c => c.SteamId64 == normalized, cancellationToken);

        if (career is null)
        {
            return ServiceResult<PlayerCareerDto>.Fail(404, $"Brak statystyk dla gracza {normalized}.");
        }

        var weaponCategory = career.DominantWeaponRole switch
        {
            "AWPer" => "AWP",
            "Rifler" => "Rifle",
            "Eco / Pistol Specialist" => "Pistol",
            "SMG / Aggressive" => "SMG",
            "Heavy / Close-Quarters" => "Heavy",
            var raw when !string.IsNullOrWhiteSpace(raw) => raw.Trim(),
            _ => "Rifle"
        };

        var response = await fuzzyAiClient.ProfilePlayerAsync(
            new FuzzyProfileRequest(
                Adr: Math.Max(0.0, career.Ema5Adr),
                Kast: Math.Clamp(career.Ema5Kast, 0.0, 100.0),
                EntrySuccess: Math.Clamp(career.Ema5EntrySuccess, 0.0, 100.0),
                UtilityDamage: Math.Max(0.0, career.Ema5UtilityDamage),
                ClutchWinrate: Math.Clamp(career.Ema5ClutchWinrate, 0.0, 100.0),
                FlashAssists: Math.Max(0.0, career.Ema5FlashAssists),
                HeadshotPercent: Math.Clamp(career.Ema5HeadshotPercent, 0.0, 100.0),
                DominantWeaponCategory: weaponCategory),
            cancellationToken);

        if (!response.Success || response.Data is null)
        {
            return ServiceResult<PlayerCareerDto>.Fail(response.StatusCode, response.Error ?? "Nie udalo sie wyliczyc profilu FCM.");
        }

        career.FcmMembershipJson = JsonSerializer.Serialize(response.Data.Memberships);
        career.DominantTacticalRole = response.Data.IsFlex ? "Flex" : response.Data.DominantRole;
        career.DominantWeaponRole = response.Data.WeaponStyle;
        career.UpdatedAtUtc = DateTime.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken);

        return ServiceResult<PlayerCareerDto>.Ok(new PlayerCareerDto(
            career.SteamId64,
            career.UserId,
            career.MatchesCount,
            career.Ema5Adr,
            career.Ema5Kast,
            career.Ema5EntrySuccess,
            career.Ema5UtilityDamage,
            career.Ema5ClutchWinrate,
            career.Ema5FlashAssists,
            career.Ema5HeadshotPercent,
            career.FcmMembershipJson,
            career.DominantTacticalRole,
            career.DominantWeaponRole,
            career.UpdatedAtUtc));
    }

    private async Task MarkJobStatusAsync(
        Guid? jobId,
        string matchId,
        IngestJobStatus status,
        string? error,
        DateTime now,
        CancellationToken cancellationToken)
    {
        if (jobId is null)
        {
            return;
        }

        var job = await dbContext.IngestJobs.FirstOrDefaultAsync(j => j.Id == jobId.Value, cancellationToken);
        if (job is null)
        {
            return;
        }

        job.MatchId ??= matchId;
        job.Status = status;
        job.ErrorMessage = error;
        job.UpdatedAtUtc = now;
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public static bool IsValidSteamId64(string? steamId64)
    {
        if (string.IsNullOrWhiteSpace(steamId64))
        {
            return false;
        }

        var trimmed = steamId64.Trim();
        return trimmed.Length == 17 &&
               trimmed.StartsWith("7656119", StringComparison.Ordinal) &&
               trimmed.All(char.IsAsciiDigit);
    }

    public static string? ExtractAllowedDemoExtension(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return null;
        }

        if (fileName.EndsWith(".dem.bz2", StringComparison.OrdinalIgnoreCase))
        {
            return ".dem.bz2";
        }

        var ext = Path.GetExtension(fileName);
        return AllowedExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase) && ext.Equals(".dem", StringComparison.OrdinalIgnoreCase)
            ? ".dem"
            : null;
    }
}
