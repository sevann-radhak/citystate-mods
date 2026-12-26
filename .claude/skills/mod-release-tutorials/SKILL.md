---
name: mod-release-tutorials
description: Use before every Steam release of ANY mod in this repo (City Advisor, Save Guard, Fire Department, City Challenges and every new mod), for a new version, patch, hotfix or any build uploaded to the Workshop. Updates the Welcome guide (max 30 s) and the "What's new in <mod>" window (max 15 s for any player, whatever version they had).
---

# All mods: tutorials at every Steam release

Owner rule (2026-12-18, extended to all mods on 2026-12-26). It applies to EVERY mod in `mods/`, present and future, and to EVERY release, patch or deliverable that goes to players on Steam. Do it before the upload. Do not skip it.

Each mod has two tutorials: the Welcome guide and the "What's new" window. A new mod has the Welcome guide in its first version. It has the "What's new" window from its first update.

## 1. Welcome guide (the full tutorial)

- Maximum 30 seconds to read and click through, for the whole guide. This limit never changes.
- Show only the main things of the mod, as it is NOW: what the player gains most, the hooks, what is most useful to know in the first minute. Remove steps about old or less useful features to keep the limit.
- Every release: check that each step is still true for the new version (names of buttons, tabs, cards). Add a step for a new main feature only if it is more useful than a step that goes out.

## 2. "What's new" window (the update tutorial)

- The title always has the name of the mod: "What's new in <mod name>", for example "What's new in Fire Department". Never only "What's new". This applies to all mods and all translations.
- A player sees the changes between the version they last saw and the new version. Players can be several versions behind: the window must cover the whole gap.
- Maximum 15 seconds to read, for ANY gap: also for the oldest player. This limit never changes.
- When the gap is long, the newest and most useful changes win. Merge or drop older, smaller changes so the window still fits 15 s. Never show a feature that was later removed or changed.
- A new player sees the Welcome guide, not the "What's new" window.
- Every release: add the texts of the new version, raise the version constants of the mod (= mod.json version), and check the 15 s limit for each possible last seen version.

## Where the code is

Paths start at `mods/<Mod>/src/<Mod>/`. Texts are in the 14 `Loc/*.json` of each mod. Checked on 2026-12-26: check again before you use this table.

| Mod | Welcome guide | "What's new" | Saved in settings.json |
|---|---|---|---|
| City Advisor | `src/Core/Analysis/WelcomeTour.cs`, `src/UI/WelcomePanel.cs`, texts `cityadvisor.welcome.*` | `src/Core/Analysis/WhatsNew.cs` (`Table`, `CurrentVersion`, `ChipIds`, `BaselineVersion`), `NewsSession.cs`, texts `cityadvisor.whatsNew.*` | `welcomeDone`, `lastSeenVersion` |
| Fire Department | `src/Core/GuideRules.cs`, `src/UI/GuideWindow.cs`, texts `fd_guide_*` | same files (`CurrentVersion`, `NewsVersion`, `NewsText`), texts `fd_new_*` | `guideSeen`, `seenVersion` |
| Save Guard | `src/Core/GuideRules.cs`, `src/UI/GuideWindow.cs`, texts `sg_guide_*` | same files (`CurrentVersion`, `NewsVersion`, `NewsHeads`, `NewsBodies`), texts `sg_new_*` | `guideSeen`, `seenVersion` |
| City Challenges | `src/Logic/GuideCards.cs`, `src/UI/WelcomeGuide.cs`, texts `cc_guide.*` | `src/Logic/WhatsNewRule.cs` (`CardVersion`), `src/UI/WhatsNew.cs`, texts `cc_whatsnew.*` | `guideSeen`, `seenVersion` |

Add a row for each new mod. Work only in the mod of the release: do not change the other mods.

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
6. Deploy locally with the game closed and test with the settings.json of the mod: guide not seen (Welcome guide), and an old last seen version ("What's new").
7. Report to the owner: mod, guide time, "What's new" time for the oldest gap, the cards, the files, and what was not tested in the game. Give git commands with branch and tag `<Mod>-v<version>`; the owner commits and pushes. When a change comes from a proposal or comment of players, the change note thanks them briefly by name; check the name and the request in a source first. Public texts (Steam description, change notes, README, replies to players) speak as the only author: "I", "me", "my", never "we" or "us". The Steam description always has a short "Coming next" block with the next planned items: no dates or version numbers, drop what is now published, and ask players to tell me what they want.
