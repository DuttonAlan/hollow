using System.Linq.Expressions;
using Hollow.Server.Infrastructure.Data.Entities;

namespace Hollow.Server.Contracts;

/// <summary>
/// A file. <see cref="Width"/> and <see cref="Height"/> are only set for images that have a thumbnail,
/// <see cref="Voice"/> only for voice messages.
/// </summary>
public sealed record AttachmentDto(
    Guid Id, string FileName, string ContentType, long SizeBytes, int? Width, int? Height, VoiceDto? Voice)
{
    /// <summary>
    /// EF projection, translated to SQL. Nested in other projections with <c>.AsQueryable().Select(Projection)</c>.
    /// </summary>
    public static readonly Expression<Func<Attachment, AttachmentDto>> Projection = a => new AttachmentDto(
        a.Id,
        a.FileName,
        a.ContentType,
        a.SizeBytes,
        a.Width,
        a.Height,
        a.VoiceDurationMs == null ? null : new VoiceDto(a.VoiceDurationMs.Value, a.Waveform!));

    private static readonly Func<Attachment, AttachmentDto> FromEntity = Projection.Compile();

    public static AttachmentDto From(Attachment a) => FromEntity(a);
}

/// <summary>
/// A recorded voice message. <see cref="Waveform"/> is how loud each equal part of it is, from 0 to 255; in JSON it is
/// Base64.
/// </summary>
public sealed record VoiceDto(int DurationMs, byte[] Waveform);

/// <summary>
/// Where to download a file without an access token until <see cref="ExpiresAt"/>. <see cref="Url"/> is relative
/// to the server's address.
/// </summary>
public sealed record DownloadLinkDto(string Url, DateTimeOffset ExpiresAt);
