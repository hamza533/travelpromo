# Music library

Neither the Pexels nor the Pixabay API serves music, so soundtracks come from this folder.
Gemini picks a `musicMood` per concept; the renderer uses a track from the matching folder
(any folder if that one is empty, no music if all are empty). One campaign always gets the
same track for all its variants.

```
audio/
├── upbeat/      *.mp3 | *.m4a | *.wav | *.ogg
├── cinematic/
├── chill/
├── epic/
└── romantic/
```

Free source: <https://pixabay.com/music/> — the Pixabay Content License allows commercial use
in videos without attribution. Download a few 30–60 s tracks per mood and drop them in.
Track files are git-ignored; only this README and the folder placeholders are committed.
