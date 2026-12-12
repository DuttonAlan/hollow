using System.Net;
using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Gateway;
using Hollow.Server.Services;

namespace Hollow.Server.Tests;

public sealed class PollTests(HollowFactory factory) : IClassFixture<HollowFactory>
{
    [Fact]
    public async Task A_poll_is_a_message_with_options()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        using var bobSocket = await factory.ConnectReadyAsync(bob);

        var poll = await alice.SendPollAsync(conversation.Id, "When do we play?", " Friday 8pm ", "Saturday 3pm");

        Assert.Equal("When do we play?", poll.Content);
        Assert.Equal(["Friday 8pm", "Saturday 3pm"], poll.Poll!.Options.Select(o => o.Text));
        Assert.All(poll.Poll.Options, o => Assert.Empty(o.VoterIds));
        Assert.Null(poll.Poll.ClosedAt);
        Assert.Null(poll.Event);
        Assert.Equal(poll.Poll.Options.Select(o => o.Id), (await bobSocket.ExpectAsync<MessageDto>(GatewayEvents.MessageCreated)).Poll!.Options.Select(o => o.Id));
        Assert.Equal(2, (await bob.ListAsync()).Single(c => c.Id == conversation.Id).LastMessage!.Poll!.Options.Count);
    }

    [Theory]
    [InlineData("", "a", "b")]
    [InlineData("Question?", "only one")]
    [InlineData("Question?", "same", "SAME")]
    [InlineData("Question?", "a", " ")]
    public async Task Polls_need_a_question_and_different_options(string question, params string[] options)
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);

        Assert.Equal(HttpStatusCode.BadRequest, (await alice.TrySendPollAsync(conversation.Id, question, options)).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await alice.TrySendPollAsync(conversation.Id, "Too many?", [.. Enumerable.Range(0, PollService.MaxOptions + 1).Select(i => $"{i}")])).StatusCode);
    }

    [Fact]
    public async Task Members_vote_for_any_number_of_options()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var poll = await alice.SendPollAsync(conversation.Id, "When?", "Fri", "Sat", "Sun");
        using var aliceSocket = await factory.ConnectReadyAsync(alice);

        Assert.Equal(HttpStatusCode.NoContent, (await bob.VoteAsync(poll, 0)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await bob.VoteAsync(poll, 0)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await bob.VoteAsync(poll, 2)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await alice.VoteAsync(poll, 2)).StatusCode);

        var voted = await aliceSocket.ExpectAsync<PollVoteData>(GatewayEvents.PollVoted);
        Assert.Equal((conversation.Id, poll.Id, poll.Poll!.Options[0].Id, bob.Id), (voted.ConversationId, voted.MessageId, voted.OptionId, voted.UserId));
        Assert.Equal(poll.Poll.Options[2].Id, (await aliceSocket.ExpectAsync<PollVoteData>(GatewayEvents.PollVoted)).OptionId);
        Assert.Equal(alice.Id, (await aliceSocket.ExpectAsync<PollVoteData>(GatewayEvents.PollVoted)).UserId);
        await aliceSocket.ExpectNothingAsync();

        var stored = Assert.Single((await alice.PageAsync(conversation.Id)).Messages).Poll!;
        Assert.Equal([[bob.Id], [], [bob.Id, alice.Id]], stored.Options.Select(o => o.VoterIds));

        Assert.Equal(HttpStatusCode.NoContent, (await bob.UnvoteAsync(poll, 0)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await bob.UnvoteAsync(poll, 0)).StatusCode);
        Assert.Equal(bob.Id, (await aliceSocket.ExpectAsync<PollVoteData>(GatewayEvents.PollUnvoted)).UserId);
        await aliceSocket.ExpectNothingAsync();
        Assert.Empty(Assert.Single((await bob.PageAsync(conversation.Id)).Messages).Poll!.Options[0].VoterIds);
    }

    [Fact]
    public async Task Only_members_vote_on_options_of_the_poll()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var eve = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var poll = await alice.SendPollAsync(conversation.Id, "When?", "Fri", "Sat");
        var other = await alice.SendPollAsync(conversation.Id, "Where?", "Here", "There");

        Assert.Equal(HttpStatusCode.NotFound, (await eve.VoteAsync(poll, 0)).StatusCode);
        var mixed = poll with { Poll = other.Poll };
        Assert.Equal(HttpStatusCode.NotFound, (await bob.VoteAsync(mixed, 0)).StatusCode);
        var plain = await alice.SendAsync(conversation.Id, "no poll here");
        Assert.Equal(HttpStatusCode.NotFound, (await alice.ClosePollAsync(plain.Id)).StatusCode);
    }

    [Fact]
    public async Task The_author_closes_the_poll()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var poll = await alice.SendPollAsync(conversation.Id, "When?", "Fri", "Sat");
        await bob.VoteAsync(poll, 1);
        using var bobSocket = await factory.ConnectReadyAsync(bob);

        Assert.Equal(HttpStatusCode.Forbidden, (await bob.ClosePollAsync(poll.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await alice.ClosePollAsync(poll.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await alice.ClosePollAsync(poll.Id)).StatusCode);

        var closed = await bobSocket.ExpectAsync<PollClosedData>(GatewayEvents.PollClosed);
        Assert.Equal(poll.Id, closed.MessageId);
        await bobSocket.ExpectNothingAsync();

        var stored = Assert.Single((await bob.PageAsync(conversation.Id)).Messages).Poll!;
        Assert.Equal(closed.ClosedAt, stored.ClosedAt);
        Assert.Equal([bob.Id], stored.Options[1].VoterIds);
        Assert.Equal(HttpStatusCode.Forbidden, (await bob.VoteAsync(poll, 0)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await bob.UnvoteAsync(poll, 1)).StatusCode);
    }

    [Fact]
    public async Task The_question_is_edited_as_the_message_text()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var poll = await alice.SendPollAsync(conversation.Id, "When?", "Fri", "Sat");

        Assert.Equal(HttpStatusCode.OK, (await alice.EditAsync(poll.Id, "When do we play?")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await alice.EditAsync(poll.Id, new string('x', MessageService.MaxTitleLength + 1))).StatusCode);
        var stored = Assert.Single((await alice.PageAsync(conversation.Id)).Messages);
        Assert.Equal(("When do we play?", 2), (stored.Content, stored.Poll!.Options.Count));
    }

    [Fact]
    public async Task Deleting_the_message_deletes_the_poll()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var poll = await alice.SendPollAsync(conversation.Id, "When?", "Fri", "Sat");
        await bob.VoteAsync(poll, 0);

        Assert.Equal(HttpStatusCode.NoContent, (await alice.DeleteAsync(poll.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.VoteAsync(poll, 1)).StatusCode);
        var optionIds = poll.Poll!.Options.Select(o => o.Id).ToList();
        Assert.Equal(0, await factory.WithDbAsync(db => Task.FromResult(
            db.PollVotes.Count(v => optionIds.Contains(v.OptionId))
            + db.PollOptions.Count(o => o.MessageId == poll.Id)
            + db.Polls.Count(p => p.MessageId == poll.Id))));
    }
}
