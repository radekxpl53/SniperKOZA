using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using SniperKOZA.Modules.Identity.Options;
using SniperKOZA.Modules.Identity.Persistence;

namespace SniperKOZA.Modules.Identity.Services;

public sealed class AvatarStorageService(
    IdentityDbContext dbContext,
    IOptions<MediaOptions> mediaOptions,
    IHostEnvironment environment)
{
    private static readonly Dictionary<string, string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        [".png"] = "image/png",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".webp"] = "image/webp"
    };

    public sealed record AvatarUploadResult(bool Success, int StatusCode, string? AvatarUrl = null, string? Error = null);
    public sealed record AvatarFileResult(bool Found, Stream? Stream = null, string? ContentType = null);

    public async Task<AvatarUploadResult> SaveAvatarAsync(
        Guid userId,
        IFormFile? file,
        CancellationToken cancellationToken = default)
    {
        if (file is null || file.Length == 0)
        {
            return new(false, 422, Error: "plik avatara jest pusty");
        }

        var maxBytes = mediaOptions.Value.MaxAvatarBytes;
        if (file.Length > maxBytes)
        {
            return new(false, 422, Error: $"maksymalny rozmiar avatara to {maxBytes / (1024 * 1024)} MB");
        }

        var ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrEmpty(ext) || !AllowedExtensions.ContainsKey(ext))
        {
            return new(false, 422, Error: "dozwolone formaty obrazków to PNG, JPG i WebP");
        }

        var user = await dbContext.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
        {
            return new(false, 404, Error: "użytkownik nie istnieje");
        }

        await using var inputStream = file.OpenReadStream();
        if (!await HasValidImageSignatureAsync(inputStream, ext, cancellationToken))
        {
            return new(false, 422, Error: "zawartość pliku nie odpowiada deklarowanemu formatowi obrazu");
        }

        inputStream.Position = 0;

        var storageDir = ResolveStorageDirectory();
        Directory.CreateDirectory(storageDir);

        DeletePhysicalAvatarIfExists(storageDir, user.AvatarPath);

        var fileName = $"{userId:N}_{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
        var fullPath = Path.Combine(storageDir, fileName);

        await using (var output = File.Create(fullPath))
        {
            await inputStream.CopyToAsync(output, cancellationToken);
        }

        user.AvatarPath = $"/api/identity/avatars/{fileName}";
        await dbContext.SaveChangesAsync(cancellationToken);

        return new(true, 200, user.AvatarPath);
    }

    public async Task<bool> DeleteAvatarAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null || string.IsNullOrWhiteSpace(user.AvatarPath))
        {
            return false;
        }

        DeletePhysicalAvatarIfExists(ResolveStorageDirectory(), user.AvatarPath);
        user.AvatarPath = null;
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public AvatarFileResult OpenAvatar(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName) || Path.GetFileName(fileName) != fileName)
        {
            return new(false);
        }

        var ext = Path.GetExtension(fileName);
        if (!AllowedExtensions.TryGetValue(ext, out var contentType))
        {
            return new(false);
        }

        var fullPath = Path.Combine(ResolveStorageDirectory(), fileName);
        if (!File.Exists(fullPath))
        {
            return new(false);
        }

        return new(true, File.OpenRead(fullPath), contentType);
    }

    private string ResolveStorageDirectory()
    {
        var configured = mediaOptions.Value.AvatarStoragePath;
        return Path.IsPathRooted(configured)
            ? configured
            : Path.Combine(environment.ContentRootPath, configured);
    }

    private static void DeletePhysicalAvatarIfExists(string storageDir, string? avatarUrl)
    {
        if (string.IsNullOrWhiteSpace(avatarUrl))
        {
            return;
        }

        var existingName = Path.GetFileName(avatarUrl);
        if (string.IsNullOrWhiteSpace(existingName))
        {
            return;
        }

        var existingPath = Path.Combine(storageDir, existingName);
        if (File.Exists(existingPath))
        {
            File.Delete(existingPath);
        }
    }

    private static async Task<bool> HasValidImageSignatureAsync(Stream stream, string ext, CancellationToken cancellationToken)
    {
        var header = new byte[12];
        var read = await stream.ReadAsync(header.AsMemory(0, header.Length), cancellationToken);
        if (read < 4)
        {
            return false;
        }

        if (ext.Equals(".png", StringComparison.OrdinalIgnoreCase))
        {
            return read >= 8
                && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47
                && header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A;
        }

        if (ext.Equals(".jpg", StringComparison.OrdinalIgnoreCase) || ext.Equals(".jpeg", StringComparison.OrdinalIgnoreCase))
        {
            return header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
        }

        if (ext.Equals(".webp", StringComparison.OrdinalIgnoreCase))
        {
            return read >= 12
                && header[0] == (byte)'R' && header[1] == (byte)'I' && header[2] == (byte)'F' && header[3] == (byte)'F'
                && header[8] == (byte)'W' && header[9] == (byte)'E' && header[10] == (byte)'B' && header[11] == (byte)'P';
        }

        return false;
    }
}
