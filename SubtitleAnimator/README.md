# Subtitle Edit - Animation Studio

An unofficial Subtitle Edit extension for creating animated subtitles for YouTube Shorts, Instagram Reels and TikTok.

## Features

- Native Animation Studio interface integrated into Subtitle Edit.
- Offline word-level transcription using Faster Whisper.
- Five animation presets: Highlight, Bounce, Karaoke, Single Word and Fade.
- Custom fonts, colors, outlines, shadows and subtitle positions.
- Cached word timestamps for faster editing.
- Animated ASS subtitle export.
- Video preview and 1080x1920 animated MP4 export.
- CPU-based processing without paid APIs or a dedicated GPU.

## Requirements

- Windows 10 or 11 (64-bit).
- Python 3.13 (tested with 3.13.17).
- .NET 10 SDK for building from source.
- Internet connection for initial dependency and model downloads.

## Installation

From the repository root, run:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\SubtitleAnimator\install.ps1"
dotnet build ".\src\ui\UI.csproj" -c Release
dotnet ".\src\ui\bin\Release\net10.0\SubtitleEdit.dll"
```

## Usage

1. Open Tools > Animation Studio.
2. Select an audio or narration source.
3. Generate word timestamps.
4. Customize your animation preset and subtitle appearance.
5. Export animated ASS subtitles or select a video and export animated MP4.

## Offline Operation

The Whisper base.en model downloads on first use. Subsequent transcription can run offline. No API key is required.

## Current Limitations

- Windows implementation.
- English transcription using the base.en model.
- MP4 export uses vertical 1080x1920 resolution at 30 FPS.
- Final MP4 export preserves the selected video audio; separate narration is used for subtitle timing.
- Processing speed depends on CPU performance.

## Credits and License

Based on Subtitle Edit by Nikolaj Olsson and contributors.

Original project: https://github.com/SubtitleEdit/subtitleedit

This is an unofficial modification and is not affiliated with the official Subtitle Edit project.

See THIRD_PARTY_NOTICES.md for dependency licensing information. The original MIT license is preserved.
