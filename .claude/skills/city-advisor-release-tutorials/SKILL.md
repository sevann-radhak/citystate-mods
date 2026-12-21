---
name: city-advisor-release-tutorials
description: Use before every City Advisor release to players on Steam (new version, patch, hotfix or any build uploaded to the Workshop). Updates the Welcome tour (max 30 s) and the "What's new" window (max 15 s for any player, whatever version they had).
---

# City Advisor: tutorials at every Steam release

Owner rule (2026-12-18). It applies to EVERY release, patch or deliverable that goes to players on Steam. Do it before the upload. Do not skip it.

## 1. Welcome tour (the full tutorial)

- Code: `mods/CityAdvisor/src/CityAdvisor/src/Core/Analysis/WelcomeTour.cs`, `src/UI/WelcomePanel.cs`, texts `cityadvisor.welcome.*` in the 14 `Loc/*.json`.
- Maximum 30 seconds to read and click through, for the whole tour. This limit never changes.
- Show only the main things of the mod, as it is NOW: what the player gains most, the hooks, what is most useful to know in the first minute. Remove steps about old or less useful features to keep the limit.
- Every release: check that each step is still true for the new version (names of buttons, tabs, cards). Add a step for a new main feature only if it is more useful than a step that goes out.

## 2. "What's new" window (the update tutorial)

- Code: `mods/CityAdvisor/src/CityAdvisor/src/Core/Analysis/WhatsNew.cs` (`Table`, `CurrentVersion`, `ChipIds`, `BaselineVersion`), `NewsSession.cs`, texts `cityadvisor.whatsNew.*`.
- A player sees the changes between the version they last saw (`lastSeenVersion` in settings.json) and the new version. Players can be several versions behind: the window must cover the whole gap.
- Maximum 15 seconds to read, for ANY gap: also for the oldest player (`BaselineVersion` -> `CurrentVersion`). This limit never changes.
- When the gap is long, the newest and most useful changes win. Merge or drop older, smaller cards so the window still fits 15 s. Never show a card about a feature that was later removed or changed.
- Every release: add the cards of the new version, raise `CurrentVersion` (= mod.json version), set `ChipIds`, and check the 15 s limit for each possible `lastSeenVersion`.

## How to measure the time

- Reading speed: 4 words per second in English (about 240 words a minute), plus 1 s for each click (next / button).
- Welcome tour: (all step words / 4) + steps <= 30.
- What's new: for each possible `lastSeenVersion`, (words of the cards shown / 4) + cards <= 15.
- Count the English texts. Other languages follow English. Write a unit test that checks both limits, and keep it in the suite.

## Steps at release time

1. List what changed since the last Steam release (git log of the release branch, DESIGN-vX.Y.Z.md in the private docs repo).
2. Update the Welcome tour (section 1). Keep it <= 30 s.
3. Update the What's new table (section 2). Keep every gap <= 15 s.
4. Write the texts in English, then the other 13 languages (UTF-8, LF, no BOM). Machine translations: tell the owner which ones to review.
5. Run `dotnet test -c Release` (unit + contract). The time-limit test must pass.
6. Deploy locally and test with settings.json: `welcomeDone=false` (tour) and `lastSeenVersion` set to an old version (What's new). See the pc2-setup memory for how to reset.
7. Report to the owner: tour time, What's new time for the oldest gap, the cards, the files. Give git commands with branch and tag; the owner commits and pushes.
