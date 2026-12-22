# HxH Custom Music

Play your own music in **HUNTER×HUNTER NEN×IMPACT!**

HxH Custom Music allows you to replace the game's soundtrack with your favorite songs. Customize your menus, battle stages and story music simply by dragging and dropping audio files into folders.

## Download

[Download the latest release](https://github.com/cce2955/HxH-Custom-Music/releases)

## Features

- Replace music across menus and battle stages.
- Create your own randomized playlists.
- Customize all 12 battle stages individually.
- Supports MP3, OGG and WAV files.
- Automatically caches music for faster loading.
- Keeps the original soundtrack wherever you haven't added custom music.

No programming, audio conversion or complicated configuration required.

## How to install

### Step 1 — Install BepInEx

This mod requires **BepInEx 6 IL2CPP (Windows x64)**.

If you already have BepInEx installed for another HxH mod, you can skip this step.

Otherwise:

1. Download the appropriate IL2CPP Windows x64 build from [BepInEx](https://builds.bepinex.dev/projects/bepinex_be).
2. Extract it into your HxH game folder.
3. Launch the game once, then close it.

You can find your game folder through Steam by right-clicking the game in your library and selecting **Manage → Browse local files**.

### Step 2 — Install HxH Custom Music

1. Download the mod ZIP from the [Releases page](https://github.com/cce2955/HxH-Custom-Music/releases).
2. Close the game.
3. Extract the ZIP into your HxH game folder.
4. Allow Windows to merge the BepInEx folders if prompted.

That's it! The mod is installed.

### Step 3 — Add your music

Open the following folder inside your game directory:

`BepInEx/plugins/CustomMusic`

Inside, you'll find three categories:

| Folder | What it changes |
|---|---|
| Menus | Main menu, character select, online menus and more |
| Stages | Music for individual battle stages |
| Story | Background music used during story mode |

Simply place your songs inside the appropriate folders.

For example:

```
CustomMusic/
├── Menus/
│   └── Main Menu/
│       ├── My Favorite Song.mp3
│       └── Another Song.mp3
└── Stages/
    └── Heavens Arena/
        ├── Battle Theme.mp3
        └── Boss Music.ogg
```

Launch the game and enjoy your new soundtrack!

## Supported stages

| | |
|---|---|
| Heavens Arena | Masadora |
| Forest (Day) | Razor's Hideout |
| Forest (Night) | Weapons Testing Site B1 |
| Wasteland (Day) | Hide and Seek |
| Wasteland (Night) | East Gorteau Palace: Garden |
| Testing Gate | Cemetery Building Interior |

## Frequently asked questions

**Do I need to rename my songs?**

No. You can keep their original filenames.

**Can I add multiple songs to the same folder?**

Yes! The mod randomly selects music from that folder when the game requests its soundtrack.

**Do I have to replace every song?**

No. Leave any folder empty to keep the original music for that area.

**Can I use this alongside other mods?**

It is designed to work alongside other BepInEx mods, including HxH Costume Picker. Mods that also modify music playback may conflict.

**Why does my custom music take a moment to start?**

New songs need to be loaded before they can play. You may briefly hear the original soundtrack or experience a short loading hitch. Previously cached songs should load faster.

**Why does the game still show the original song name?**

Custom song titles are not currently displayed in the game's music selector. The audio itself is still replaced.

**Do I need FFmpeg or any other software?**

No. Everything needed for custom audio playback is included in the release, apart from BepInEx itself.

## Updating

Close the game, download the latest release and extract it into your game folder, replacing existing mod files when prompted.

Your custom music files can stay where they are.

## Uninstalling

Close the game and delete `HxHCustomMusic.dll` from `BepInEx/plugins`.

The original soundtrack will return. Your custom music files will remain available if you decide to reinstall the mod later.

## Known issues

This mod is currently in beta.

- Newly added songs may take a moment to load.
- Initial audio loading may cause temporary stuttering.
- Original music may briefly play before custom music starts.
- Custom song titles are not yet supported in the game's music selector.

Found a bug or have a suggestion? [Open an issue here](https://github.com/cce2955/HxH-Custom-Music/issues).

## Credits

- HxH Custom Music — cce2955
- BepInEx — Mod loading framework
- Harmony — Game method patching
- NLayer — MP3 decoding
- NVorbis — OGG Vorbis decoding

This is an unofficial fan-made mod and is not affiliated with the game's developers or publishers.

No music or original game assets are included. Bring your own music!
