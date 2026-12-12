using System.Net;
using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Data.Entities;
using Hollow.Server.Infrastructure.Gateway;
using Hollow.Server.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Hollow.Server.Tests;

public sealed class EventTests(HollowFactory factory) : IClassFixture<HollowFactory>
{
    /// <summary>
    /// A time in whole minutes, as the app plans them.
    /// </summary>
    private static DateTimeOffset InDays(double days)
    {
        var t = DateTimeOffset.UtcNow.AddDays(days);
        return new DateTimeOffset(t.Year, t.Month, t.Day, t.Hour, t.Minute, 0, TimeSpan.Zero);
    }

    [Fact]
    public async Task An_event_is_a_message_with_a_time()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var group = await alice.CreateGroupAsync("Game night", bob);
        using var bobSocket = await factory.ConnectReadyAsync(bob);
        var startsAt = InDays(2);
        // In another time zone, stored as the same moment.
        var local = startsAt.ToOffset(TimeSpan.FromHours(2));

        var planned = await alice.SendEventAsync(group.Id, "Board games", local, local.AddHours(3));

        Assert.Equal("Board games", planned.Content);
        Assert.Equal((startsAt, startsAt.AddHours(3)), (planned.Event!.StartsAt, planned.Event.EndsAt));
        Assert.Empty(planned.Event.Responses);
        Assert.Null(planned.Poll);
        Assert.Equal(startsAt, (await bobSocket.ExpectAsync<MessageDto>(GatewayEvents.MessageCreated)).Event!.StartsAt);
        Assert.Equal(planned.Id, Assert.Single(await bob.UpcomingEventsAsync()).Id);
    }

    [Fact]
    public async Task Events_need_a_title_and_a_sensible_time()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var start = InDays(1);

        Assert.Equal(HttpStatusCode.BadRequest, (await alice.TrySendEventAsync(conversation.Id, "", start)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await alice.TrySendEventAsync(conversation.Id, "Lunch", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await alice.TrySendEventAsync(conversation.Id, "Lunch", InDays(-1))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await alice.TrySendEventAsync(conversation.Id, "Lunch", InDays(800))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await alice.TrySendEventAsync(conversation.Id, "Lunch", start, start)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await alice.TrySendEventAsync(conversation.Id, "Lunch", start, start.AddDays(8))).StatusCode);
        Assert.Empty((await alice.PageAsync(conversation.Id)).Messages);
    }

    [Fact]
    public async Task Members_accept_decline_and_take_back()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var planned = await alice.SendEventAsync(conversation.Id, "Lunch", InDays(1));
        using var aliceSocket = await factory.ConnectReadyAsync(alice);

        Assert.Equal(HttpStatusCode.NoContent, (await bob.RespondAsync(planned.Id, EventAnswer.Accepted)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await bob.RespondAsync(planned.Id, EventAnswer.Accepted)).StatusCode);
        var accepted = await aliceSocket.ExpectAsync<EventRespondedData>(GatewayEvents.EventResponded);
        Assert.Equal((conversation.Id, planned.Id, bob.Id, (EventAnswer?)EventAnswer.Accepted), (accepted.ConversationId, accepted.MessageId, accepted.UserId, accepted.Answer));
        await aliceSocket.ExpectNothingAsync();

        Assert.Equal(HttpStatusCode.NoContent, (await bob.RespondAsync(planned.Id, EventAnswer.Declined)).StatusCode);
        Assert.Equal(EventAnswer.Declined, (await aliceSocket.ExpectAsync<EventRespondedData>(GatewayEvents.EventResponded)).Answer);
        Assert.Equal(HttpStatusCode.NoContent, (await alice.RespondAsync(planned.Id, EventAnswer.Accepted)).StatusCode);
        await aliceSocket.ExpectAsync(GatewayEvents.EventResponded);
        var stored = Assert.Single((await alice.PageAsync(conversation.Id)).Messages).Event!;
        Assert.Equal([new EventResponseDto(bob.Id, EventAnswer.Declined), new EventResponseDto(alice.Id, EventAnswer.Accepted)], stored.Responses);

        Assert.Equal(HttpStatusCode.NoContent, (await bob.TakeBackResponseAsync(planned.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await bob.TakeBackResponseAsync(planned.Id)).StatusCode);
        Assert.Null((await aliceSocket.ExpectAsync<EventRespondedData>(GatewayEvents.EventResponded)).Answer);
        await aliceSocket.ExpectNothingAsync();
        Assert.Equal(alice.Id, Assert.Single(Assert.Single(await bob.UpcomingEventsAsync()).Event!.Responses).UserId);
    }

    [Fact]
    public async Task Only_members_answer_events()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var eve = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var planned = await alice.SendEventAsync(conversation.Id, "Lunch", InDays(1));
        var plain = await alice.SendAsync(conversation.Id, "hi");

        Assert.Equal(HttpStatusCode.NotFound, (await eve.RespondAsync(planned.Id, EventAnswer.Accepted)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.RespondAsync(plain.Id, EventAnswer.Accepted)).StatusCode);
        Assert.Empty(await eve.UpcomingEventsAsync());
    }

    [Fact]
    public async Task The_author_moves_the_event()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var planned = await alice.SendEventAsync(conversation.Id, "Lunch", InDays(1));
        using var bobSocket = await factory.ConnectReadyAsync(bob);
        var later = InDays(2);

        Assert.Equal(HttpStatusCode.Forbidden, (await bob.MoveEventAsync(planned.Id, later)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await alice.MoveEventAsync(planned.Id, InDays(-1))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await alice.MoveEventAsync(planned.Id, later, later.AddHours(1))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await alice.MoveEventAsync(planned.Id, later, later.AddHours(1))).StatusCode);

        var moved = await bobSocket.ExpectAsync<EventMovedData>(GatewayEvents.EventMoved);
        Assert.Equal((planned.Id, later, (DateTimeOffset?)later.AddHours(1)), (moved.MessageId, moved.StartsAt, moved.EndsAt));
        await bobSocket.ExpectNothingAsync();
        var stored = Assert.Single(await bob.UpcomingEventsAsync()).Event!;
        Assert.Equal((later, (DateTimeOffset?)later.AddHours(1)), (stored.StartsAt, stored.EndsAt));
    }

    [Fact]
    public async Task Upcoming_events_are_the_ones_not_over_soonest_first()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var later = await alice.SendEventAsync(conversation.Id, "Later", InDays(3));
        var sooner = await alice.SendEventAsync(conversation.Id, "Sooner", InDays(1));
        var running = await alice.SendEventAsync(conversation.Id, "Running", InDays(0.01), InDays(1));
        var over = await alice.SendEventAsync(conversation.Id, "Over", InDays(0.01));
        // Started long enough ago: one without an end counts as over after an hour, one with an end when it ends.
        await factory.WithDbAsync(db => db.Events
            .Where(e => e.MessageId == running.Id || e.MessageId == over.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.StartsAt, DateTimeOffset.UtcNow.AddHours(-2))));

        Assert.Equal([running.Id, sooner.Id, later.Id], (await bob.UpcomingEventsAsync()).Select(m => m.Id));

        using var socket = await factory.ConnectAsync(bob);
        await socket.ExpectAsync(GatewayEvents.Hello);
        var ready = await socket.ExpectAsync<ReadyData>(GatewayEvents.Ready);
        Assert.Equal([running.Id, sooner.Id, later.Id], ready.Events.Select(m => m.Id));
    }

    [Fact]
    public async Task Members_who_havent_declined_get_a_reminder()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var carol = await factory.CreateUserAsync();
        var group = await alice.CreateGroupAsync("Crew", bob, carol);
        var planned = await alice.SendEventAsync(group.Id, "Raid", InDays(1));
        await bob.RespondAsync(planned.Id, EventAnswer.Accepted);
        await carol.RespondAsync(planned.Id, EventAnswer.Declined);
        using var aliceSocket = await factory.ConnectReadyAsync(alice);
        using var bobSocket = await factory.ConnectReadyAsync(bob);
        using var carolSocket = await factory.ConnectReadyAsync(carol);

        await factory.WithDbAsync(db => db.Events
            .Where(e => e.MessageId == planned.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.RemindAt, DateTimeOffset.UtcNow.AddSeconds(-1))));
        await SendDueRemindersAsync();
        await SendDueRemindersAsync();

        var reminder = await bobSocket.ExpectAsync<EventReminderData>(GatewayEvents.EventReminder);
        Assert.Equal((group.Id, planned.Id, "Raid", planned.Event!.StartsAt), (reminder.ConversationId, reminder.MessageId, reminder.Title, reminder.StartsAt));
        await aliceSocket.ExpectAsync(GatewayEvents.EventReminder);
        await bobSocket.ExpectNothingAsync();
        await carolSocket.ExpectNothingAsync();
    }

    [Fact]
    public async Task Reminders_wait_for_their_time_and_follow_a_moved_event()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var soon = InDays(0.005);
        var tooSoon = await alice.SendEventAsync(conversation.Id, "Now-ish", soon);
        var planned = await alice.SendEventAsync(conversation.Id, "Lunch", InDays(1));

        var remindAt = await RemindAtAsync();
        Assert.Null(remindAt[tooSoon.Id]);
        Assert.Equal(planned.Event!.StartsAt - EventService.ReminderLead, remindAt[planned.Id]);

        var moved = InDays(2);
        await alice.MoveEventAsync(planned.Id, moved);
        Assert.Equal(moved - EventService.ReminderLead, (await RemindAtAsync())[planned.Id]);

        using var bobSocket = await factory.ConnectReadyAsync(bob);
        await SendDueRemindersAsync();
        await bobSocket.ExpectNothingAsync();

        Task<Dictionary<Guid, DateTimeOffset?>> RemindAtAsync() =>
            factory.WithDbAsync(db => db.Events.AsNoTracking().ToDictionaryAsync(e => e.MessageId, e => e.RemindAt));
    }

    private async Task SendDueRemindersAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<EventService>().SendDueRemindersAsync(CancellationToken.None);
    }
}
