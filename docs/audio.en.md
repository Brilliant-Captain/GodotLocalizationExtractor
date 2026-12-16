# Audio localization

[简体中文](audio.md) · [Documentation](index.en.md)

## Browse and listen

1. Create or open a workspace, then select **Scan audio** on the Audio localization page. Text extraction and replacement files are not prerequisites.
2. Filter by name, folder or assignment status. Select a resource to inspect its format, duration and loop state.
3. Listen to originals and replacements separately. Previous/next navigation and continuous original playback are available. Long previews play the first 60 seconds.
4. Export the selected original or filtered originals as WAV, preserving relative folders. A path map accompanies exports; exported audio keeps its full length.

## Assign and batch import

Choose **Assign replacement** or drop a file onto that button. Converted audio is stored in the workspace, so moving the external input file does not affect packaging.

For a collection of voice files, choose **Match a folder**. Relative paths take priority over unique basenames, with extensions ignored. Duplicate candidates and ambiguous source names remain unresolved. Review the results and select **Import matched files**. Changes are committed together; failure or cancellation preserves existing assignments.

| Original resource | Accepted replacement |
| --- | --- |
| WAV / .sample | WAV, OGG or MP3; converted to PCM16 at the original sample rate and channel count |
| OGG Vorbis / .oggvorbisstr | WAV, OGG or MP3; non-OGG input uses the built-in Vorbis encoder |
| MP3 / .mp3str | MP3 |

The workflow supports these standalone Godot 4 audio resources and their .import source mappings. Standalone audio referenced by interactive/random streams can also be replaced; active playback is refreshed. Godot 3, embedded scene audio and structural editing of composite containers are outside the current scope. Resource-version differences can affect loading; unsupported entries show a reason.

Limits: 128 MiB and 10 minutes per file, 10,000 scanned resources and 5,000 files per import/export operation. Compiled streams retain their resource type and loop settings, with loop boundaries constrained to the new duration. WAV-to-OGG encoding is lossy. Changed voice duration affects dialogue, subtitle and animation timing; the page shows both durations.

## Save and package

Assignments and enabled states are saved with the workspace. Rescans retain assignments when the original resource is unchanged; changed resources need a new assignment. Uncheck a replacement to exclude it temporarily, or clear it to remove the staged file.

Choose **Send to packaging** to combine enabled audio with text, fonts and images, or create an audio-only patch. Standard and encrypted packages share the packaging page. Patches include resource overrides and a cache-refresh script to preserve game references. Source game files and external voice files remain read-only.

Audio components are included in the single EXE. No separate encoder installation is needed. See the [workflow](guide.en.md) and the patch instructions for installation and removal.
