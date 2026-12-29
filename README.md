# Enigma v1.0.1

[Download Enigma for Windows x64](https://github.com/CandleZA/Enigma/releases/latest/download/Enigma.zip)

Enigma is a Windows overlay for Company of Heroes 3. Compare each player's match Elo with their strongest mode for the same faction, check map resources and see an estimated win chance. The briefing rolls away when play starts. Press **F8** to bring it back.

![Enigma showing a sample 4v4 match on Mignano Gap](docs/overlay.png)

All four faction badges and all three resource icons are built in. No separate icon pack is needed.

## Install and configure

Requires Windows x64 and Company of Heroes 3 installed through Steam. Open **Releases** on GitHub and download **Enigma.zip** under **Assets**, not the source code archive. Extract the ZIP and run **Enigma.exe** before starting a match. No separate runtime installation is needed. Internet access is needed for player ratings. Use borderless windowed mode if the overlay is not visible.

Right-click the gold binoculars in the notification area and choose **Settings**. Choose whether to show player country flags and open automatically during loading. Click the shortcut button and press a function key (except F12), or Ctrl/Alt with a letter or number. Click **Save**. The default is **F8**. Use **Defaults** then **Save** to reset. Preferences live in %LOCALAPPDATA%/Enigma/settings.json. Country flags and faction badges are independent.

### Game detection

Enigma checks the current Windows Documents folder, local Documents, common OneDrive locations and the last working log location. When COH3 starts, it checks the log against the game launch time when available. If the active file disappears or stops updating, automatic mode looks for a newer copy. Detection does not scan entire drives.

If the overlay does not appear, open **Settings > Game detection** while COH3 is running. Check the path, or use **Browse** to select the current warnings.log and **Save**. Manual mode stays pinned to that file. Choose **Auto-detect** and **Save** to resume discovery.

![Enigma overlay settings](docs/settings.png)

If you preview the overlay before a match is detected, Enigma shows a compact waiting panel.

![Waiting for a match](docs/waiting.png)

## Data

- The game log under Documents/My Games/Company of Heroes 3 identifies the roster and scenario. Human profile IDs are sent to the Relic leaderboard API for ratings and country codes.
- Elo is for the selected faction and match size. Best / mode is the highest current rating for that faction across 1v1–4v4, not a historical peak. The win estimate uses team averages and a 400-point Elo scale. AI and incomplete teams have no estimate.
- Enigma locates the Steam library and reads multiplayer scenario metadata directly from the installed ScenariosMP.sga. It checks for changes only when a new match is detected. New compatible maps need no app release. Map titles fall back to formatted scenario IDs. Map-wide resource estimates use nominal point yields, not live territory ownership. Changes to archive formats, point types or game balance may require code changes. Workshop maps outside the archive are not indexed.
- The app does not modify game files. It is unofficial and not endorsed by Relic.

## Licence and artwork

Copyright (c) 2026 CandleZA. Original Enigma code and documentation text are available under the [MIT licence](LICENSE). You can use, modify and distribute them, including commercially, subject to the licence terms.

**We do not own the game icons.** The MIT licence does not cover faction or resource images, including those in screenshots. Their respective rights holders retain ownership. Redistribution permission has not been verified. See [artwork and contact information](NOTICE.md) and [third-party notices](THIRD_PARTY.md).

[Report a security issue privately](SECURITY.md) | [Changelog](CHANGELOG.md)

## Privacy and disclaimer

Enigma is an unofficial community tool. It sends human profile IDs to Relic for statistics. Win chances and resource yields are estimates. No anti-cheat compatibility or account safety guarantee is made. See [privacy](PRIVACY.md), [disclaimer](DISCLAIMER.md) and [third-party credits](THIRD_PARTY.md).

## Development

Use Windows x64 and a full .NET 9 SDK to build from source. Close Enigma and run Build.ps1 to test and publish the standalone executable and ZIP. The first publish downloads the required runtime packs.

~~~powershell
dotnet run --project tests/Checks.csproj -c Release
dotnet run --project tests/Checks.csproj -c Release -- --installed
dotnet publish Enigma.csproj -c Release -o release
~~~

The first check uses synthetic rosters. The second also checks the local Steam installation. Use [MakeIcon.ps1](tools/MakeIcon.ps1) to regenerate the application icon. See [asset notes](THIRD_PARTY.md).
