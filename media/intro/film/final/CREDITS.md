# Champions of the Realm intro film: credits

Rendered in Blender (Cycles) from the game's own fighters and arenas.

## Music
- theme_epic.mp3: "epic-epic-music-642023" by Viacheslav Starostin, Pixabay Music (Pixabay Content License).

## Sound effects
All from Pixabay (https://pixabay.com/sound-effects/), under the Pixabay Content License. The full list, with each
sound's Pixabay page, is in game/Assets/Resources/Sfx/CREDITS.md. The film uses the punch, heavy impact, sword
clash, block knock, ground impact and cinematic boom sounds from that list.

## How it's put together
- tools/film/render_flow_final.ps1 renders each scene (after the flow and hits checks) to ../film_render_v6/.
- tools/film/sfx_map.py writes where each hit and impact lands in a scene (sfx/<scene>.json).
- tools/film/finish_film.py joins the scenes and mixes the music and hit sounds with ffmpeg.
- tools/film/finish_watch.ps1 runs both of the above on its own and pushes the results.

