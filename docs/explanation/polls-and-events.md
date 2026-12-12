# Polls and events

Why polls and events work the way they do. The endpoints and events are in the [protocol reference](../reference/protocol.md#polls-and-events).

## They are messages

A poll or an event belongs to a conversation, and the moment it was asked is part of that conversation. So each one is a message whose text is the question or the title, with the poll or event attached to it. That way it comes with what messages already do: it shows in the log where it was asked, can be answered, reacted to, pinned, searched and jumped to, it is the conversation's last message in the list, and deleting the message deletes it. An event planned from a poll answers the poll, so the two stay linked.

## Polls are for finding a time

The typical poll is "When do we play?" with a few times as options. People can usually make several of them, so everyone votes for as many options as they like, and everyone sees who voted for what: in a group of friends, knowing that the one person who can only do Saturday voted is what decides it. Options can't be changed once the poll is out, so nobody's vote ends up on an option they didn't choose.

The author closes the poll when the group has decided. The options with the most votes then stand out, and the author can plan the event from there.

## Events have an answer, not a guest list

Every member of the conversation is invited. Each one can accept or decline, change their mind or take the answer back, and everyone sees the answers. Times are stored as moments in UTC, and each client shows them in its own time zone, so friends in different places see the same event at their own time. The end is optional, because "Friday at 8" is usually all there is to say. An event without an end counts as going on for an hour.

Only the author can move an event. Changing the time under everyone who already accepted is a decision for whoever planned it, and they can say why in the conversation.

## The server sends the reminder

Fifteen minutes before an event starts, the server sends a reminder to everyone who hasn't declined it. Someone who hasn't answered may still come, so they are reminded too. The server sends it, not each client, so the reminder doesn't depend on which events a client happened to load, and it goes out once even if the event was moved. A moved event gets a new reminder before its new time.

Like every notification, a reminder only reaches the app while it is running and connected, and it isn't delivered later: a reminder for something that already started is of no use. It shows even while Hollow's window is focused, because it is about the time and not about a conversation the user is reading. In a muted conversation, only an event the user accepted reminds them, and Do not disturb silences reminders too.

## Home shows the coming week

Home lists the events of the next seven days from all conversations, soonest first, with buttons to answer them. Declined events don't appear there: they are only still in the conversation. Further ahead is usually too early to plan around, and the conversation keeps every event, so nothing is lost by leaving them out.
