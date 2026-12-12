using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Data;
using Hollow.Server.Infrastructure.Data.Entities;
using Hollow.Server.Infrastructure.Data.Queries;
using Hollow.Server.Infrastructure.Storage;
using Hollow.Server.Services.Exceptions;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.Options;

namespace Hollow.Server.Services;

/// <summary>
/// A stored file that is open for reading. <see cref="Inline"/> files may be shown, others only saved.
/// <see cref="Version"/> identifies the content for caching.
/// </summary>
public sealed record AttachmentContent(Stream Content, string ContentType, string FileName, bool Inline, string Version);

/// <summary>
/// Uploading and opening files. A file is uploaded first and then sent with a message. Files the caller may not
/// open count as not found, like conversations.
/// </summary>
public sealed class AttachmentService(
    HollowDbContext db, IFileStore files, ImageProcessor images, DownloadLinks links, IOptions<AttachmentOptions> options)
{
    /// <summary>
    /// The longest voice message.
    /// </summary>
    public const int MaxVoiceDurationMs = 5 * 60 * 1000;

    /// <summary>
    /// How many parts of a voice message its waveform has.
    /// </summary>
    public const int WaveformLength = 48;

    public const string VoiceFileName = "Voice message";

    private static readonly FileExtensionContentTypeProvider ContentTypes = new();

    public async Task<AttachmentDto> UploadAsync(Guid userId, string originalFileName, Stream upload, CancellationToken ct)
    {
        if (upload.Length > options.Value.MaxFileBytes)
        {
            throw new FileTooLargeException();
        }

        var fileName = FileNames.Clean(originalFileName);
        if (ImageMetadata.Detect(upload) is not { } format)
        {
            // By the name, not the client's claim. Browsers never run these: they are only offered for saving.
            var contentType = ContentTypes.TryGetContentType(fileName, out var known) ? known : "application/octet-stream";
            var id = Ids.New();
            return await StoreAsync(new Attachment
            {
                Id = id,
                UploaderId = userId,
                FileName = fileName,
                ContentType = contentType,
                SizeBytes = upload.Length,
                StorageKey = StorageKeyFor(id),
            }, upload, thumbnail: null, ct);
        }

        await using var image = new FileStream(
            Path.Combine(Path.GetTempPath(), $"hollow-{Ids.New():N}"),
            FileMode.CreateNew,
            FileAccess.ReadWrite,
            FileShare.None,
            bufferSize: 64 * 1024,
            FileOptions.DeleteOnClose);
        Thumbnail? thumbnail;
        try
        {
            thumbnail = await images.ProcessAsync(upload, image, format, ct);
        }
        catch (InvalidDataException)
        {
            // Storing it as it is could give away its metadata.
            throw new ValidationException("file", "This image is damaged.");
        }

        var imageId = Ids.New();
        return await StoreAsync(new Attachment
        {
            Id = imageId,
            UploaderId = userId,
            FileName = fileName,
            ContentType = ContentTypeOf(format),
            SizeBytes = image.Length,
            Width = thumbnail?.Width,
            Height = thumbnail?.Height,
            StorageKey = StorageKeyFor(imageId),
        }, image, thumbnail, ct);
    }

    /// <summary>
    /// Uploads a voice message as the webview recorded it. Its length and waveform come from the app, which measured
    /// them while recording: WebM files from a recording often don't say how long they are.
    /// </summary>
    public async Task<AttachmentDto> UploadVoiceAsync(
        Guid userId, Stream upload, int durationMs, string? waveform, CancellationToken ct)
    {
        if (upload.Length > options.Value.MaxFileBytes)
        {
            throw new FileTooLargeException();
        }

        var errors = new Dictionary<string, string[]>();
        var format = VoiceRecording.Detect(upload);
        if (format is null)
        {
            errors["file"] = ["Record the voice message as WebM or MP4."];
        }

        if (durationMs is < 1 or > MaxVoiceDurationMs)
        {
            errors["durationMs"] = [$"A voice message can be up to {MaxVoiceDurationMs / 60_000} minutes long."];
        }

        var levels = DecodeWaveform(waveform);
        if (levels is null)
        {
            errors["waveform"] = [$"Give {WaveformLength} levels in Base64."];
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }

        var id = Ids.New();
        return await StoreAsync(new Attachment
        {
            Id = id,
            UploaderId = userId,
            FileName = VoiceFileName + format!.Extension,
            ContentType = format.ContentType,
            SizeBytes = upload.Length,
            VoiceDurationMs = durationMs,
            Waveform = levels,
            StorageKey = StorageKeyFor(id),
        }, upload, thumbnail: null, ct);
    }

    private static byte[]? DecodeWaveform(string? waveform)
    {
        var levels = new byte[WaveformLength];
        return Convert.TryFromBase64String(waveform ?? "", levels, out var written) && written == WaveformLength
            ? levels
            : null;
    }

    /// <summary>
    /// Spreads files over folders by the random end of the ID; its start is the time.
    /// </summary>
    private static string StorageKeyFor(Guid id)
    {
        var key = id.ToString("N");
        return $"{key[^2..]}/{key}";
    }

    /// <summary>
    /// Saves the file and its thumbnail and adds the attachment.
    /// </summary>
    private async Task<AttachmentDto> StoreAsync(Attachment attachment, Stream content, Thumbnail? thumbnail, CancellationToken ct)
    {
        try
        {
            await files.SaveAsync(attachment.StorageKey, content, ct);
            if (thumbnail is not null)
            {
                using var webp = new MemoryStream(thumbnail.Webp);
                await files.SaveAsync(attachment.ThumbnailKey, webp, ct);
            }

            db.Attachments.Add(attachment);
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            await files.DeleteAsync(attachment.StorageKey, CancellationToken.None);
            await files.DeleteAsync(attachment.ThumbnailKey, CancellationToken.None);
            throw;
        }

        return AttachmentDto.From(attachment);
    }

    public async Task<AttachmentContent> OpenAsync(Guid id, Guid userId, CancellationToken ct)
    {
        var attachment = await FindAsync(id, userId, ct);
        return await OpenFileAsync(attachment, inline: attachment.IsImage || attachment.IsVoice, ct);
    }

    public async Task<AttachmentContent> OpenThumbnailAsync(Guid id, Guid userId, CancellationToken ct)
    {
        var attachment = await FindAsync(id, userId, ct);
        if (!attachment.IsImage || await files.OpenReadAsync(attachment.ThumbnailKey, ct) is not { } content)
        {
            throw new NotFoundException();
        }

        var fileName = Path.ChangeExtension(attachment.FileName, ".webp");
        return new AttachmentContent(content, "image/webp", fileName, Inline: true, $"{id:N}-thumbnail");
    }

    /// <summary>
    /// A link that downloads the file without an access token, for a minute.
    /// </summary>
    public async Task<DownloadLinkDto> CreateLinkAsync(Guid id, Guid userId, CancellationToken ct)
    {
        await FindAsync(id, userId, ct);
        return links.Create(id);
    }

    /// <summary>
    /// Opens the file for anyone who has a valid link from <see cref="CreateLinkAsync"/>.
    /// </summary>
    public async Task<AttachmentContent> OpenLinkAsync(Guid id, long? expires, string? signature, CancellationToken ct)
    {
        if (!links.IsValid(id, expires ?? 0, signature ?? "")
            || await db.Attachments.FindAsync([id], ct) is not { } attachment)
        {
            throw new NotFoundException();
        }

        return await OpenFileAsync(attachment, inline: false, ct);
    }

    private async Task<Attachment> FindAsync(Guid id, Guid userId, CancellationToken ct) =>
        await db.FindAttachmentForUserAsync(id, userId, ct) ?? throw new NotFoundException();

    private async Task<AttachmentContent> OpenFileAsync(Attachment attachment, bool inline, CancellationToken ct)
    {
        var content = await files.OpenReadAsync(attachment.StorageKey, ct) ?? throw new NotFoundException();
        return new AttachmentContent(content, attachment.ContentType, attachment.FileName, inline, $"{attachment.Id:N}");
    }

    private static string ContentTypeOf(ImageFormat format) => format switch
    {
        ImageFormat.Jpeg => "image/jpeg",
        ImageFormat.Png => "image/png",
        ImageFormat.Gif => "image/gif",
        ImageFormat.Webp => "image/webp",
        _ => throw new ArgumentOutOfRangeException(nameof(format)),
    };
}
