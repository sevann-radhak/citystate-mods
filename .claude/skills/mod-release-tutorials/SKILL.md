---
name: mod-release-tutorials
description: Use before every Steam release of ANY mod in this repo (City Advisor, Save Guard, Fire Department, City Challenges and every new mod), for a new version, patch, hotfix or any build uploaded to the Workshop. Updates the Welcome guide (max 30 s) and the "What's new in <mod> <version>" window (with pictures, max 15 s for any player, whatever version they had), and runs check_release.py before delivery.
---

# All mods: tutorials at every Steam release

Owner rule (2026-12-18, extended to all mods on 2026-12-26). It applies to EVERY mod in `mods/`, present and future, and to EVERY release, patch or deliverable that goes to players on Steam. Do it before the upload. Do not skip it.

Each mod has two tutorials: the Welcome guide and the "What's new" window. A new mod has the Welcome guide in its first version. It has the "What's new" window from its first update.

## 1. Welcome guide (the full tutorial)

- Maximum 30 seconds to read and click through, for the whole guide. This limit never changes.
- Show only the main things of the mod, as it is NOW: what the player gains most, the hooks, what is most useful to know in the first minute. Remove steps about old or less useful features to keep the limit.
- Every release: check that each step is still true for the new version (names of buttons, tabs, cards). Add a step for a new main feature only if it is more useful than a step that goes out.

## 2. "What's new" window (the update tutorial)

- The title always has the name of the mod and the version that is published: "What's new in <mod name> <version>", for example "What's new in Fire Department 1.6.0". Never only "What's new". This applies to all mods and all translations. The number comes from the version constant of the mod, through a {0} placeholder in the text, never typed in the translations. Check that the longest translation fits.
- A player sees the changes between the version they last saw and the new version. Players can be several versions behind: the window must cover the whole gap.
- Maximum 15 seconds to read, for ANY gap: also for the oldest player. This limit never changes.
- When the gap is long, the newest and most useful changes win. Merge or drop older, smaller changes so the window still fits 15 s. Never show a feature that was later removed or changed.
- A new player sees the Welcome guide, not the "What's new" window.
- The card of the new version in every "What's new" shows pictures of the most important new things of the version, with the main one first. Example: City Transit 2.1.0 shows the Medellín cable car. The pictures come from the game, in English, and belong to this version (file names start with "new" and the version digits, for example `new210.jpg`). Older cards, for players who come from older versions, can stay without a picture. A mod whose window has no pictures yet gets them in its next release.
- Look at the window in the game before delivery, and keep a screenshot: title with the version, pictures, texts that fit. Do not put the screenshot in the `Images` folder: it would be installed with the mod.
- Every release: add the texts of the new version, raise the version constants of the mod (= mod.json version), and check the 15 s limit for each possible last seen version.

## Cover (preview.png) of each new version

- Every new version of every mod gets a new cover, `preview.png` in the folder of the mod, before the release.
- The cover shows the version number (for example "v1.6 UPDATE") and what is new.
- Start from the cleanest approved cover of the mod and change texts and panels by code. Same style as the other mods: the version number in the badge and what is new in the news box. The owner approves the cover before it goes into the mod.

## Compatibility line and mentions of other mods

- One short, plain line in the "Good to know" part of every Steam description. Example: "[b]Tested with:[/b] Fire Department 1.6.0 and City Challenges 1.2.0 (all optional)."
- Name all my other mods that the game test of this release really used, also City Transit and Save Guard. Say that they are optional: every mod works by itself.
- No game build number.
- Name only the mods and versions that the game test of this release really used.
- In public texts (Steam description, change note, README, replies), do not name third-party mods unless it is strictly necessary or it helps this mod.

## Change note: one template for all mods

Short, plain text, in this order. A part with no content is left out, **except FOR MOD AUTHORS**: every change note has it.

1. Title: "<Mod> X.Y.Z: a few words".
2. NEW.
3. CHANGED AND FIXED (or only CHANGED or FIXED). When players must know what happens to their saved city, a short YOUR CITY part follows.
4. Thanks to players, by name, only with a source.
5. TESTED WITH (all optional), in the title only, not on each mod: my own mods with the versions that this release was tested with, then mods of other authors with name, version and date. Name a mod of another author only if it was tested, or tested again, for this release: never repeat a test that an earlier change note already published. Only tests with a record; if a version is not recorded, say so, do not guess.
6. FOR MOD AUTHORS, in every change note: 1 to 4 lines in a kind tone, complete in themselves. When nothing technical changed, say so in one line, for example "No new patches. No change to saves or shared data." Say only what was checked. The lines are complete in themselves: no pointer to GitHub or to more details. The details (shared data, patches, saves, what happens without the mod, tests) stay in the "For mod authors" section of the README. Check each fact in the code. No decompiled game code.
7. Closing line, for example: "Do you make mods and need something from mine? Tell me in the comments. Thanks for playing!"

- Mandatory: change notes and Steam descriptions never name the owner or the GitHub account, and never link to it.
- Do not criticise a mod of another author in public. Prepare a kind private draft for its author instead.
- The line in the Steam description keeps its own rule (see "Compatibility line and mentions of other mods"). The change note and the README are the exception for naming mods of other authors.

## Steam description: one short template for all mods

Keep it short: only what matters most to a player, about half of a long page (Fire Department: about 3,100 characters). The game adds the "Contains code" warning by itself: do not type it. Order:

1. Hook in bold and one short paragraph.
2. "New in X.Y.Z": up to 5 points.
3. "What you get": up to 6 points.
4. "Start here": up to 3 steps, the first one "Restart the game after you subscribe".
5. "Good to know": safety and removal, limits, the "Tested with" line, languages (end that line with "Corrections are welcome!").
6. "Coming next": what is in development, then what is planned, each as one short point. No dates or version numbers. When nothing is planned, only ask for ideas: never invent a feature. End with: "What should come first? Tell me in the comments. Your ideas shape the next version."
7. "Found a bug?": F7, Copy, paste in the comments.
8. Closing sentence, the same for all mods: "[b]If you're enjoying <mod>, a thumbs up and a favorite help other mayors find it. Thanks for playing![/b]".

The owner approves the text before it goes into `mod.json`.

## Check before delivery

`check_release.py`, beside this file, reads the release files and fails when something is missing. Run it on the final files, and again after any change to a text, a picture or the version.

```
python check_release.py --mod "<mod>" --version X.Y.Z
  --note <change note> --description <Steam description> --mod-json <mod.json>
  --changelog <CHANGELOG.md, or the README of the mod>
  --version-file <source file> --version-constant <Class.Name, for example WhatsNew.CurrentVersion>
  --loc <Loc folder> --images <Images folder>
  --pictures newXYZ.jpg [more, main one first] --seen <screenshot of What's new in the game>
  --cover <preview.png>
```

- It checks: the sections and order of the change note (FOR MOD AUTHORS included), the parts of the Steam description, no personal name, account name or repository link, "I" and not "we", the "What's new in <mod> <version>" title in every language, its pictures and screenshot, the same version in the change note, "New in", mod.json, changelog ("## X.Y.Z" or "## Changes in X.Y.Z") and the named version constant, the same mods and versions of mine in both "Tested with", and no pending placeholder such as [FILL].
- It reads the names that must not be public from git (user name and owner of the remote). Outside a clone, pass them with `--forbid`.
- It cannot judge a picture. Check by eye: the cover shows this version, the main picture shows the main new thing, the screenshot is of this build, and every thanked name has a source.
- A `FAIL` stops the delivery. A `WARN` goes into the report. Do not change the script to make a release pass: ask the owner.

## Where the code is

Paths start at `mods/<Mod>/src/<Mod>/`. Texts are in the 14 `Loc/*.json` of each mod. Checked on 2026-12-26: check again before you use this table.

| Mod | Welcome guide | "What's new" | Saved in settings.json |
|---|---|---|---|
| City Advisor | `src/Core/Analysis/WelcomeTour.cs`, `src/UI/WelcomePanel.cs`, texts `cityadvisor.welcome.*` | `src/Core/Analysis/WhatsNew.cs` (`Table`, `CurrentVersion`, `ChipIds`, `BaselineVersion`), `NewsSession.cs`, texts `cityadvisor.whatsNew.*` | `welcomeDone`, `lastSeenVersion` |
| Fire Department | `src/Core/GuideRules.cs`, `src/UI/GuideWindow.cs`, texts `fd_guide_*` | same files (`CurrentVersion`, `NewsVersion`, `NewsText`), texts `fd_new_*` | `guideSeen`, `seenVersion` |
| Save Guard | `src/Core/GuideRules.cs`, `src/UI/GuideWindow.cs`, texts `sg_guide_*` | same files (`CurrentVersion`, `NewsVersion`, `NewsHeads`, `NewsBodies`), texts `sg_new_*` | `guideSeen`, `seenVersion` |
| City Challenges | `src/Logic/GuideCards.cs`, `src/UI/WelcomeGuide.cs`, texts `cc_guide.*` | `src/Logic/WhatsNewRule.cs` (`CardVersion`), `src/UI/WhatsNew.cs`, texts `cc_whatsnew.*` | `guideSeen`, `seenVersion` |

Add a row for each new mod. Work only in the mod of the release: do not change the other mods. If the change affects another mod, follow `mods-in-sync`: record it and plan it in that mod's own release.

## How to measure the time

- Reading speed: 4 words per second in English (about 240 words a minute), plus 1 s for each click (next / button).
- Welcome guide: (all step words / 4) + steps <= 30.
- What's new: for each possible last seen version, (words of the cards shown / 4) + cards <= 15.
- Count the English texts. Other languages follow English. Each mod has a unit test that checks both limits. If a mod does not have it, write it and keep it in the suite.

## Steps at release time

1. List what changed in this mod since its last Steam release (git log of the paths of the mod since its last tag `<Mod>-v<version>`).
2. Update the Welcome guide (section 1). Keep it <= 30 s.
3. Update the "What's new" window (section 2). Keep every gap <= 15 s.
4. Write the texts in English and Spanish (the two originals), then the other 12 languages (UTF-8, no BOM, the line endings the file already has). In texts for players say: English and Spanish are the originals, the others are machine translated. Tell the owner which machine translations to review.
5. Run `dotnet test -c Release` for the mod (unit + contract). The time-limit test must pass.
6. Deploy locally with the game closed and test with the settings.json of the mod: guide not seen (Welcome guide), and an old last seen version ("What's new"). Look at both, and save a screenshot of "What's new".
7. Make the new cover (`preview.png`) of this version, see "Cover (preview.png) of each new version". The owner approves the picture before the upload.
8. Run the check list of the `mods-in-sync` skill.
9. Run the check script, see "Check before delivery". Nothing goes to the owner while it fails.
10. Report to the owner: the result of the check script, mod, guide time, "What's new" time for the oldest gap, the cards, the files, and what was not tested in the game. Give git commands with branch and tag `<Mod>-v<version>`; the owner commits and pushes. When a change comes from a proposal or comment of players, the change note thanks them briefly by name; check the name and the request in a source first. Public texts (Steam description, change notes, README, replies to players) speak as the only author: "I", "me", "my", never "we" or "us". The Steam description always has a short "Coming next" block with the next planned items: no dates or version numbers, drop what is now published, and ask players to tell me what they want.
