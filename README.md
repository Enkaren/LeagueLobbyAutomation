# LeagueLobbyAutomation

> [!WARNING]
> **Early development — Riot Games review pending.** This experimental prototype is not ready for public use and has not been approved by Riot Games. The product is registered and awaiting review. Automated lobby actions may violate Riot policies and may result in account penalties. Do not use this prototype on live accounts or redistribute it while review is outstanding. No public release has been authorized.

**LoL Ready** is an experimental native C# Windows utility for managing League of Legends lobby preferences. It uses the local League Client (LCU) interface rather than screen coordinates or keyboard/mouse macros.

**Supported interface languages:** English (default), [Türkçe](documentation/README.tr.md), Español, Português (Brasil), 한국어, Tiếng Việt, Polski, 简体中文, Deutsch, Français, 日本語. Language support does not imply compatibility with every regional client. Untranslated technical diagnostics use English.

## Interface preview

![LoL Ready v0.4.12 dashboard with champion preferences, automation switches, session overview and activity log](documentation/images/dashboard-v0.4.12.webp)

*Development preview, v0.4.12. Riot ID redacted; all automation switches are off. Not a public release.*

## Features

- Optional match acceptance, champion selection, lock-in and banning.
- Three pick and ban preferences, saved locally by standard champion ID. Existing name-based preferences migrate when matched unambiguously. If your first pick preference is already taken, banned, or excluded by a nonempty pickable list, a warning opens and automated picking and lock-in pause for that draft rather than automatically switching to a backup.
- Searchable champion picker: click a preference to search, select a result to commit it, or use × to clear. Cancelling or leaving an unmatched query restores the previous choice. Official localized names from Riot Data Dragon, English and local-client name search, smooth scrolling and background prefetch of Riot Data Dragon portraits (previous patch and local-client fallback), a loading count, and a retry action.
- Native Windows folder picker, connection status, local Riot ID display and activity log with full-entry hover text. Compact dashboard layout adapts to smaller desktop work areas.
- Optional Windows startup (off by default), close-to-system-tray (on by default), silent tray notification, single-click restore. Use Exit in the tray menu to stop the app.

## Developer-only build (not a public release)

Requires Windows and .NET Framework 4.8. Git is optional for a source snapshot and required for checkout updates.

1. Clone the repository (or extract a source snapshot).
2. Close any running LoL Ready instance.
3. Run `Start.bat` to build and run local self-tests, then launch.
4. Open the League client, select your preferences and enable only the features you intend to use.

Use **Settings** to switch the interface language immediately (the choice is saved automatically), enable Windows startup, or change close-to-system-tray behavior. Startup launches the executable from its current location; disable it before moving or deleting the app. Automation still starts disabled. On first launch (including the first launch after updating from an older version), a centered warning explains that the project is not endorsed by Riot Games and that account penalties, including bans, are possible. The client automation worker starts only after acknowledgement; the acknowledgement is stored locally.
The app checks for updates on startup and every five minutes, without activating a window. Click the title-bar refresh icon to check manually or review an available update. Installation requires explicit confirmation in the dashboard. If the source is current but the executable version is older, the app offers a repair build. Before running Start.bat or Update.bat, fully exit from the system tray. The build checks for running LoLReady.exe, tests the new executable, retries replacement and preserves the previous executable. Local updater diagnostics are stored in update.log. Image-loading failures are recorded in portraits/portrait-errors.log (champion IDs, source labels and error types only). For a source checkout, an authenticated, clean Git checkout of the original repository on `main` is required. Confirming an update stops automation, fast-forwards the source, builds/tests and relaunches the app. `Update.bat` remains the manual fallback.

### Standalone updater groundwork (v0.4.8)

Outside a Git checkout, `LoLReady.exe` checks GitHub's latest published stable release without Git, a compiler, or a GitHub token. A newer release must have a `vMAJOR.MINOR.PATCH` tag and a `LoLReady.exe` asset with GitHub's SHA-256 digest. The confirmed update downloads over HTTPS, checks the length, SHA-256 and embedded file version, runs offline self-tests, then replaces the executable while retaining `LoLReady.previous.exe`. Local preferences remain untouched. Use a writable folder, retain the executable name, and keep .NET Framework 4.8 installed. Drafts, prereleases and downgrades are not installed. SHA-256 verifies integrity against GitHub metadata; it is not publisher code signing.

There is no public binary release while Riot review is pending, and the complete production update path cannot be tested until a permitted release is available. After approval, maintainers can build the matching tagged commit, verify the tested executable, and attach it under the exact name above to a stable release. Do not publish or redistribute preview binaries before approval.

## Local data and limitations

The dashboard reads the signed-in player's Riot ID from the local client using `GET /lol-summoner/v1/current-summoner`. Only the display name and tagline are retained in memory for the header; they are not saved, logged or transmitted externally. Enable **Settings → Privacy → Hide Riot ID** to mask the name immediately and pause local identity polling. The visibility preference is saved locally; the default remains visible. The new read-only endpoint is listed in the [Riot review inventory](documentation/RIOT-REVIEW.md) and must be disclosed in the existing product submission.

Champion preferences target the standard roster. League Classic variants with duplicate names are excluded from the standard list; legacy cached IDs are repaired when loading. Classic-specific automation is not supported.


Preferences, champion roster, cached official champion names, cached portraits and activity logs are stored in `%LOCALAPPDATA%\LoLReady`. Portraits and language-specific champion names are fetched from Riot's public Data Dragon HTTPS CDN, with the local client or cached data as a fallback. Name files contain only public champion IDs and display names; they are downloaded on a background worker for the selected language and English. Only public version, champion metadata and image requests are sent to the CDN; no LCU credentials or Riot API key are sent. The app reads the local client's lockfile at runtime; credentials are not stored in the source code or intentionally logged. The local LCU HTTPS connection uses request-scoped certificate bypass for the client's self-signed certificate. The app does not interact with game memory or simulate mouse/keyboard input.

Public release is blocked pending [Riot product review](documentation/RIOT-REVIEW.md). This is a preview, not a production-ready or officially approved tool. Local API changes may break functionality. Do not use automation where it is prohibited.

## Riot Games notice

This project is not endorsed by Riot Games and does not reflect the views or opinions of Riot Games or anyone officially involved in producing or managing Riot Games properties. League of Legends and its related assets are Riot Games trademarks or property. Automated actions may violate Riot policies and may lead to account penalties. See [Riot's third-party application policy](https://support.riotgames.com/en-us/riot/events/third-party-applications) and [developer policies](https://developer.riotgames.com/docs/lol). Do not redistribute client assets.

## Development

Source code is organized in `src/`, regression tests in `tests/`, build scripts in `scripts/`, and project documentation in `documentation/`. Root batch files remain compatibility entry points for existing developer installations.

`Build.bat` compiles the native WinForms app and runs the simulated engine tests; `Start.bat` also launches it. See [changelog](documentation/CHANGELOG.md) and [contributing](.github/CONTRIBUTING.md).
