# Changelog

## 0.5.5 — Manual pick conflict alert (Preview)

- Detect a preferred champion already picked or banned, including before the local pick turn. If a nonempty eligibility list excludes the primary preference, report it as unavailable rather than guessing the reason.
- Raise the dashboard and a localized, silent warning; pause automated picking and lock-in for the rest of the draft instead of automatically choosing a backup. Other matches and ban automation are unaffected.
- Add regression cases for confirmed conflicts, unconfirmed hover, empty eligibility, and reset on the next draft.

## 0.5.4 — Wait until the actual ban phase (Preview)

- Fix premature ban requests and exhausted retries during draft planning. Require the client timer to report BAN_PICK as well as an active local ban action.
- Require the same timer phase for alternate session routes and show a localized waiting message.
- Add regression tests for prolonged planning with an empty ban pool, transition to the actual ban phase, inactive actions, unknown phases, and an alternate route still in planning.

## 0.5.3 — Ban action compatibility and diagnostics (Preview)

- Build ban action requests using the current local action metadata, rather than repeatedly sending a partial preview body.
- Try the alternate session action only when the active local cell, action ID and current champion match. Use the completion endpoint after a verified hover.
- Record pool shape/count, action ID, request route, confirmation state and available HTTP status without recording account identity or credentials.
- Add regression fixtures for ignored partial requests, alternate route recovery and mismatched alternate cells. Live client verification remains pending.

## 0.5.2 — Ban pool recovery (Preview)

- Retry empty ban eligibility lists before giving up on the local ban action.
- If eligibility remains unavailable, preview a protected-filtered preference through the existing local client action and require a matching session snapshot before completion.
- Preserve manual changes, honor disabled automation, exclude known bans and protected teammate picks, and bound preview retries. Stop on client rejection.
- Add regression tests for delayed and empty lists and unconfirmed previews.

## 0.5.1 — Account header visibility (Preview)

- Keep the account header visible above Dashboard in all connection states.
- Show the current Riot ID when available, a disconnected or unavailable label otherwise, and respect the Riot ID privacy setting.

## 0.5.0 — Dashboard redesign (Preview)

- Show the active count beside Automation and keep the account and game phase visible only while connected.
- Add an app session clock, color-coded counters and a quieter empty activity log.
- Refresh the dark palette, champion portraits, pick and ban headings, and active switch indicators.
- Explain the lock-in prerequisite in all supported languages. Disable actions when there is nothing to stop, copy or clear.

## 0.4.13 — Riot ID privacy setting (Preview)

- Add a localized Privacy section with an instant, persistent Hide Riot ID switch. Hide the dashboard account name and stop local identity polling while enabled; discard stale identity responses after a visibility change.
- Keep the previous visible-by-default behavior and add privacy preference and label regression checks. No new LCU endpoints or public release.

## 0.4.12 — Warning layout and primary-monitor startup (Preview)

- Paint the risk notice icon, heading and body directly into one card with explicit, non-overlapping bounds. A corrected notice is shown once to users who acknowledged the visually clipped v0.4.11 notice.
- Explicitly center new application windows in the primary monitor working area rather than WinForms choosing the active display. Tray restoration keeps the existing window location.
- Add rendered heading/icon checks, notice geometry and primary-monitor position regression tests. No public release or automation engine changes.

## 0.4.11 — First-launch risk notice (Preview)

- Display a centered, localized warning about Riot endorsement and account penalties before starting the client automation worker. Users can acknowledge the warning or exit.
- Remember acknowledgement locally, also requiring existing users to acknowledge once after updating. Keep the warning visible if writing preferences fails.
- Cover default and migrated acknowledgement state, persistence, failed writes and translated messages in self-tests. Public binary release remains blocked pending Riot review.

## 0.4.10 — Champion picker icon polish (Preview)

- Replace text-glyph clear and dropdown buttons with matching integrated vector icons, consistent hit areas, subtle hover feedback and an animated chevron.
- Use the pick/ban accent for the expanded state and rose for the clear action. Preserve search, keyboard navigation and saved-choice validation.
- Add regression checks for aligned icon bounds and open/closed state. No public release or automation engine changes.

## 0.4.9 — Champion picker search and selection (Preview)

- Show committed picks and bans as non-editable summaries. Clicking a field opens search and the filtered roster; selecting a result closes search immediately.
- Keep the saved champion and portrait intact while typing, restore the prior choice on cancel or unmatched search, and clear only with the explicit × button.
- Extend regression checks for selection, cancellation, invalid input and explicit clearing. No engine action changes or public release.

## 0.4.8 — Standalone update groundwork (Preview)

- Select the Git source updater for checkouts and a GitHub Releases updater for standalone executables. Preserve the existing confirmation and background update checks.
- Validate stable release tags, exact repository asset URL, HTTPS redirect hosts, file size, SHA-256 and embedded version; run self-tests before atomic replacement and retain the previous executable.
- Add localized release-update messages and deterministic tests. No public release or distribution change while Riot review is pending.

## 0.4.7 — Localized champion names and window restore (Preview)

- Read official champion display names by standard champion ID from Data Dragon in the selected interface language and English. Cache names locally, load them in a background worker and fall back to client names when unavailable.
- Search by localized, English or local-client name while using the same numeric ID for portraits and preferences. Migrate unambiguous legacy saved names without deleting unresolved choices; unknown IDs cannot enter automation options.
- Preserve the selected IDs across language changes and retain legacy name fields for compatibility.
- Skip compact-layout style changes while minimized or when the layout category is unchanged, avoid redundant title-bar refresh and taskbar visibility changes, and enable form double buffering.
- Add deterministic checks for locale mapping, localized name parsing, Classic variant exclusion, dual-language search, and ID migration. No new LCU endpoints or engine action changes; no public binary release.

## 0.4.6 — Interface refinement (Preview)

- Add German, French and Japanese, bringing the total to eleven interface languages. Arrange native-language choices in a three-column grid and update the supported-language list.
- Add an empty activity-log state, taller rows, subtle row separators and full-entry hover text.
- Apply a short fade-in to modeless settings and connection dialogs; closing remains immediate.
- Distinguish pick and ban selections using their accent colors, freeze scrolling during a mouse selection, and avoid unnecessary scroll animations at list bounds.
- Fit initial dashboard size to the desktop work area and use compact card heights/widths on smaller logical screens; this is not a complete per-monitor DPI rewrite.
- Avoid repeated portrait repaints when the ready count and roster size have not changed, skip them when minimized, and use a solid brush for unaccented cards.
- Extend locale and working-area regression checks. No automation engine or LCU endpoint changes; public release remains blocked pending review.

## 0.4.5 — Desktop and Localization (Preview)

- Restore native taskbar minimize/restore styles without adding a standard window frame.
- Toggle settings, connection settings and the manual update panel from their own buttons; dismiss pending manual update requests without reopening the panel. Highlight active panel buttons.
- Simplify the Stop all action and flatten card surfaces for consistent control backgrounds.
- Add Spanish, Brazilian Portuguese, Korean, Vietnamese, Polish and Simplified Chinese interface translations, a native-name language grid, persistent instant switching and English fallback for technical diagnostics. Regional client compatibility is unchanged.
- Add locale and window-style regression checks. No new LCU endpoints or public release artifacts.

## 0.4.4 — Interface Polish (Preview)

- Display the active local Riot ID above the dashboard title using a read-only LCU identity request on a separate worker; clear it on disconnection and refresh it periodically. The ID remains in memory and is not logged, stored, or transmitted externally.
- Refine card gradients, status chips, active switch states, portrait frames, action icons, activity timeline and danger-button emphasis.
- Hide the portrait count when all images are ready; distinguish the selected language and make settings headers and save actions consistent.
- Add regression tests for the read-only identity request, Unicode names, missing tags and malformed fields.

## 0.4.3 — Preview

- Fix roster identity collisions between standard champions and same-name League Classic variants; the standard roster now retains base IDs, and legacy cached Classic IDs are repaired automatically.
- Add regression tests using the reported Malzahar (60090/90) and Aatrox (60266/266) IDs, both row orders and stale cached data.
- Redesign silent tray notifications with branded layout, a real rounded window, a progress line, a dismiss control, a clickable restore action, and short slide/fade transitions.

## 0.4.2 — Preview

- Use one embedded brand icon for the title bar, taskbar and tray, and notify Explorer after startup to refresh executable icons.
- Replace the update gear with a circular refresh arrow; retain the update indicator.
- Retry missing Data Dragon assets against recent patch builds, close failed HTTP responses, and allow longer image request timeouts.
- Repair corrupt portrait cache entries, show a roster image count and provide a manual retry action; record safe local diagnostics.
- Add deterministic regression tests for the embedded icon, corrupt cache repair, local fallback and missing Malzahar asset fallback.

## 0.4.1 — Preview

- Center modeless settings windows within the owner's monitor work area.
- Initialize switches without replaying their animation and shorten transition duration.
- Fix the portrait cache race that dropped images loaded before the window handle existed.
- Redesign the title-bar gear and centered update confirmation with installed and available versions.
- Organize source, assets, tests, scripts and documentation while retaining compatible root build/update entry points.
- Add regression tests for portrait loading before window creation and multi-monitor dialog positioning.

## 0.4.0 — Preview

- Manual update progress and confirmation shown inside the dashboard, without a separate dialog.
- Detect a stale installed executable even when Git source is already current, and allow a same-commit repair build.
- Refuse to build or pull while LoL Ready is running; distinguish compiler, self-test and executable replacement failures.
- Retry atomic executable replacement, keep the previous executable, guard installation against concurrent launches, and record local update diagnostics.

## 0.3.9 — Preview

- Custom smoothly scrolling champion list with independent draggable scrollbar and keyboard search.
- Full roster portrait prefetch with four workers, priority for visible items, cached assets and retry backoff.
- Close to tray defaults on, including one-time migration of older preferences; single-click restore and silent non-activating tray toast.
- Five-minute background update checks with a title-bar gear indicator; no automatic foreground changes or installation.
- Modeless settings and update confirmation to avoid Windows modal warning sounds; refined buttons.

## 0.3.8 — Preview

- Champion portraits retry on failure and use Riot Data Dragon as a public static-asset fallback; no local credentials are sent.
- Time-based eased switch animations and refined dashboard and settings layouts.
- Immediate English/Turkish switching, including activity history and tray menu.
- Silent custom update/error dialogs and no Windows tray balloon notifications.

## 0.3.7 — Preview

- General settings for language, optional Windows startup and optional close-to-tray.
- Tray controls to restore the window, stop automation or exit; duplicate launches restore the existing window.
- Original application and taskbar icon; updates bypass the tray close behavior.
- Riot product status updated to pending review; public binary artifact uploads disabled during review.

## 0.3.6 — Preview

- In-app update checks and confirmed Git-based updates with build/tests and relaunch.
- English/Turkish update messages; no embedded GitHub credentials.
- Roadmap and Riot public-release review gate.

## 0.3.5 — Preview

- English default UI and persisted Turkish language preference (restart required).
- Separate title bar and dashboard layout rows to address clipping.
- Client-provided portrait paths plus PNG/JPEG support.
- Build, start and Git update scripts; automated Windows build configuration.
- English and Turkish project documentation.

## 0.3.4

- Native custom UI, champion search, local portrait cache, Explorer folder picker.
- Initial GitHub import.
