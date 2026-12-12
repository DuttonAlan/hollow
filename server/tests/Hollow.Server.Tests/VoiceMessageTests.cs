using System.Net;
using System.Net.Http.Json;
using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Gateway;
using Hollow.Server.Services;

namespace Hollow.Server.Tests;

public sealed class VoiceMessageTests(HollowFactory factory) : IClassFixture<HollowFactory>
{
    /// <summary>
    /// The start of a WebM file, as Chromium's MediaRecorder writes it.
    /// </summary>
    private static readonly byte[] WebM = [0x1A, 0x45, 0xDF, 0xA3, 0x9F, 0x42, 0x86, 0x81, 0x01, 0x42, 0xF7, 0x81, 0x01];

    /// <summary>
    /// The start of an MP4 file, as WebKit's MediaRecorder writes it.
    /// </summary>
    private static readonly byte[] Mp4 = [0, 0, 0, 0x18, .. "ftypisom"u8, 0, 0, 2, 0, .. "isomiso2"u8];

    private static readonly byte[] Waveform = [.. Enumerable.Range(0, AttachmentService.WaveformLength).Select(i => (byte)(i * 5))];

    [Fact]
    public async Task A_voice_message_carries_its_length_and_waveform()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        using var bobSocket = await factory.ConnectReadyAsync(bob);

        var voice = await alice.UploadVoiceAsync(WebM, 4200, Waveform);
        var message = await alice.SendFilesAsync(conversation.Id, "", voice.Id);

        Assert.Equal("Voice message.webm", voice.FileName);
        Assert.Equal("audio/webm", voice.ContentType);
        Assert.Equal(new VoiceDto(4200, Waveform), voice.Voice, VoiceComparer.Instance);
        Assert.Equal(voice.Voice, message.Attachments.Single().Voice, VoiceComparer.Instance);
        var received = await bobSocket.ExpectAsync<MessageDto>(GatewayEvents.MessageCreated);
        Assert.Equal(voice.Voice, received.Attachments.Single().Voice, VoiceComparer.Instance);
        Assert.Equal(voice.Voice, (await bob.ListAsync()).Single().LastMessage!.Attachments.Single().Voice, VoiceComparer.Instance);

        using var played = await bob.Client.GetAsync(new Uri($"/attachments/{voice.Id}", UriKind.Relative));
        Assert.Equal("audio/webm", played.Content.Headers.ContentType?.MediaType);
        Assert.Equal("inline", played.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal(WebM, await played.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task Recordings_from_WebKit_are_MP4()
    {
        using var alice = await factory.CreateUserAsync();

        var voice = await alice.UploadVoiceAsync(Mp4, 1000, Waveform);

        Assert.Equal("Voice message.m4a", voice.FileName);
        Assert.Equal("audio/mp4", voice.ContentType);
    }

    [Fact]
    public async Task Replies_tell_that_they_answer_a_voice_message()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var voice = await alice.SendFilesAsync(conversation.Id, "", (await alice.UploadVoiceAsync(WebM, 1000, Waveform)).Id);

        var reply = await bob.ReplyAsync(conversation.Id, voice.Id, "Nice");

        Assert.True(reply.ReplyTo!.IsVoice);
        Assert.False(reply.ReplyTo.IsGif);
    }

    [Theory]
    [InlineData(false, 1000, AttachmentService.WaveformLength)]
    [InlineData(true, 0, AttachmentService.WaveformLength)]
    [InlineData(true, AttachmentService.MaxVoiceDurationMs + 1, AttachmentService.WaveformLength)]
    [InlineData(true, 1000, AttachmentService.WaveformLength - 1)]
    public async Task Voice_messages_need_a_recording_a_length_and_a_waveform(bool isRecording, int durationMs, int levels)
    {
        using var alice = await factory.CreateUserAsync();

        var response = await alice.TryUploadVoiceAsync(
            isRecording ? WebM : "RIFF....WAVE"u8.ToArray(), durationMs, Convert.ToBase64String(new byte[levels]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await alice.TryUploadVoiceAsync(WebM, 1000, waveform: null)).StatusCode);
    }

    [Fact]
    public async Task A_voice_message_is_sent_on_its_own_and_not_edited()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var voice = await alice.UploadVoiceAsync(WebM, 1000, Waveform);
        var file = await alice.UploadAsync("notes.txt", "hi"u8.ToArray());

        Assert.Equal(HttpStatusCode.BadRequest, (await alice.TrySendFilesAsync(conversation.Id, "Listen", voice.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await alice.TrySendFilesAsync(conversation.Id, "", voice.Id, file.Id)).StatusCode);

        var message = await alice.SendFilesAsync(conversation.Id, "", voice.Id);
        var edit = await alice.Client.PatchAsJsonAsync($"/messages/{message.Id}", new EditMessageRequest("Text"));
        Assert.Equal(HttpStatusCode.BadRequest, edit.StatusCode);
    }

    private sealed class VoiceComparer : IEqualityComparer<VoiceDto?>
    {
        public static readonly VoiceComparer Instance = new();

        public bool Equals(VoiceDto? x, VoiceDto? y) =>
            x is not null && y is not null && x.DurationMs == y.DurationMs && x.Waveform.SequenceEqual(y.Waveform);

        public int GetHashCode(VoiceDto? obj) => obj?.DurationMs ?? 0;
    }
}
