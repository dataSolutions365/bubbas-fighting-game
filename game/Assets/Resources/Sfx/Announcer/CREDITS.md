# Announcer

"Round one", "Round two", "Round three", "Final round" and "Fight!" are made with the
free Piper text-to-speech voice `en_US-libritts-high`, speaker 116
(https://github.com/rhasspy/piper), pitched down a little with an arena echo added in ffmpeg.
The voice is trained on LibriTTS (http://www.openslr.org/60/, CC BY 4.0), so it can be
used in a paid game as long as this credit stays.

Swap any file for a recording with the same name (for example Preston's own voice) and the
game uses it.

`lights_out` (not here yet): the "Lights out!" call at the start of every LIGHTS OUT, played by
GorillaFinisherMusic.cs as the lights go down. It is waiting for a real person's recording; until a file named
lights_out (.wav, .mp3 or .ogg) is added here, nothing is said. Keep it short (about a second) so "OUT!" lands
as the lights drop.
