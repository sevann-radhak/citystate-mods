---
name: mod-videos
description: One look and one method for the videos of all the mods (YouTube, Steam gallery, Shorts). Use before you write, record, edit or change a video of any mod in this repo, City Advisor included.
---

# Videos of the mods

All the videos look like one brand: same colours, same letters, same captions, same end card. Only the scene, the logo and the story change with the mod.

## Look

| Part | Value |
|---|---|
| Background of captions and end card | solid `#114649`, no transparency |
| Thin line, small titles | aqua `#85DBD9` |
| Text | white `#FFFFFF`, bold, no black outline |
| One accent line for each picture | orange `#EA9A66` |
| Font | Roboto Bold, `roboto-bold.ttf` (the font of the covers, Apache License 2.0, for example the copy that comes with the Flutter SDK). One file for all the videos |

These are the colours of the covers. No source says that they are official colours of the game: do not say so.

**Caption, at 1080p:** a box as wide as its text, centred low. Text 48 px, padding 32 px left and right and 16 px above and below, corners 8 px, aqua line 3 px on top, bottom of the box 8 % above the picture edge. The line sits inside the top of the box and stops where the corners start. A text wider than 90 % of the picture gets smaller in steps of 2 px. The first caption has the same size as the others.

**Caption, vertical cut (1080x1920):** the same box, text 48 px, padding, corners and line. The top of the box is at 72 % of the picture height, so the box stays above the buttons of the app.

**Caption words:** 2 to 6 words, simple, one idea. One caption at a time.

**End card, 3.5 to 5 s:** solid background, current logo (in a white circle) or current approved cover, all text centred. Lines at 1080 px (height in 16:9, width in the vertical cut):

| Line | Size | Colour |
|---|---|---|
| Name of the mod, in capitals | 110 px | white |
| `Citystate Metropolis mod` | 46 px | aqua |
| `Free on the Steam Workshop: search "<mod name>"` | 48 px | white |
| One question to the players | 44 px | orange |

A line wider than 92 % of the picture gets smaller.

Keep these values in one place in the edit script. Change them here first, then in the videos.

## Story

1. Hook in the first 3 seconds: the strongest picture of the mod.
2. A small story that a player understands with no sound: a problem, what the mod does, the result.
3. Two or three useful functions.
4. End card.

Length: 45 to 60 s, 16:9, 1080p. A vertical cut of 15 to 20 s is optional.
The picture must show the thing that the caption names. If the caption says "ladder", the ladder is in the picture.

## Picture and sound

- Real recordings of the game, game and mods in English, on a copy of a city. Never the main city of the owner.
- Show only functions of the released version. No plans and no test builds.
- A rough cut may use still pictures. Then each one has a "PLACEHOLDER" label, and the cut is never published.
- Same size and frame rate for all takes. Hide the interface when it is not the subject. Slow camera.
- Export: H.264 and AAC, colours in BT.709 and tagged as BT.709. Without this, the background colour shifts in the player.
- Sounds: from the game, from the mod, or with a free licence that allows this use. Music: a track with "No attribution required". Keep a note of its name, author and licence.
- If a voice is made with AI, say so in the description of the video.
- Only my own mods in the picture. No names of other authors' mods.

## Texts

- First person singular ("I", "me"). No personal name, no links to repositories.
- English title and description. State the languages as in the Steam description.
- No claim that was not seen in the game.

## Steps

1. Script and scene list. 2. Rough cut. 3. The owner approves the story, sound and look. 4. Recording. 5. Final cut: no placeholder, current version and cover. 6. The owner approves and publishes. Claude does not publish.

## Check before you deliver

- [ ] Colours, font and caption size are the values of this page
- [ ] Each caption agrees with its picture
- [ ] No placeholder, no old version number, no old logo
- [ ] Music and sound rights are written down
- [ ] Checked on stills from the start, middle and end, and listened to by the owner
- [ ] New address: Steam gallery and descriptions point to the new video
