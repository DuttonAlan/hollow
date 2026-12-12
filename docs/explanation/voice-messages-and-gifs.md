# Voice messages and GIFs

Why voice messages and GIFs work the way they do. The endpoints are in the [protocol reference](../reference/protocol.md#voice-messages), the settings in the [configuration reference](../reference/configuration.md#gifs).

## A voice message is a file

A voice message is uploaded and sent like any other [file](files-and-images.md): it is uploaded when the recording stops, and the message only carries its ID. It comes with what files already do: only members of the conversation can play it, deleting the message deletes it, and an upload that is never sent is cleaned up. What makes it a voice message is its length and waveform, which the server keeps next to the file, and the rule that it is sent on its own, so it always has a message to itself.

## Recorded in the webview's own format

Each webview records audio in a format of its own choosing. The app asks for MP4 first, because every webview can play it, and falls back to WebM with Opus where MP4 isn't available. The server only checks which of the two it is and stores the file as it is. Converting everything to one format would take a tool like ffmpeg on the server and in the Docker image, for files that both webviews already play.

## The app measures the length and the waveform

A WebM file from a recording is written as it goes, so it usually doesn't say how long it is, and a player can't show the length before it has read the whole file. The app knows the length anyway, because it was recording, and it measures how loud the microphone is a few times a second for the live display. It sends both along with the file. The waveform is 48 levels, scaled so the loudest part is full height: it is only for drawing, so it is as small as the drawing needs. That makes it the sender's claim rather than a measurement of the file. Among friends that's enough: someone who sends a wrong waveform only confuses their friends.

The file is fetched with the access token and played from memory, like images, the first time someone presses play. Only one voice message plays at a time, on the speakers chosen for calls.

## GIFs stay at Klipy

GIF search uses [Klipy](https://klipy.com), because Google shut down the Tenor API. Klipy's terms ask that apps call Klipy and load GIFs from Klipy's servers directly, and that GIFs aren't copied or re-hosted. So the app searches Klipy itself, and a GIF message stores only the GIF's address, its size and its title. Klipy therefore sees what people search for and their IP addresses, and a GIF that Klipy removes stops loading in messages that showed it.

The server still decides whether GIFs are on: it holds the key and gives it to signed-in users in `ready`, and refuses GIF messages while they are off. It also checks that a GIF's address is on Klipy's servers, so a message can't make every member's app load an address of the sender's choosing.

Klipy wants the same customer ID for a user on every request. The server derives it from the user's ID and the key, so it stays the same for the user but tells Klipy nothing it could link to anything else.

## A GIF is a short video

Klipy offers each GIF as a GIF, a WebP image and an MP4 video. Messages use the video where there is one: it is several times smaller than the same GIF and looks the same. The picker shows small images, as it shows many at once. With reduced motion turned on in the system, GIFs in messages only move while the pointer is on them.
