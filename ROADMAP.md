# Roadmap

## Public-release gate (blocking)

- Register the product with Riot Developer Relations and disclose all LCU endpoints and automatic ready-check, pick, lock-in and ban actions.
- Obtain explicit guidance on each feature; disable or remove any disallowed behavior before public distribution.
- Review source/history for personal data, credentials and third-party assets. Decide the project license.
- Keep the repository private until the above are resolved.

## 0.3.6 — Update experience

- Startup check and manual update check for authenticated Git checkouts.
- Explicit confirmation before update; safe fast-forward, build/test, relaunch.
- Attempt source rollback if build fails; preserve preferences and old executable on build failure.

## Next desktop improvements (planned)

- Opt-in launch at Windows sign-in (no administrator required); automation remains off by default.
- Optional close-to-tray with visible notification icon, Restore and Quit; clear distinction between hiding and quitting.
- Original application and notification-area icon, including Windows multi-resolution ICO. Do not copy Riot assets.
- User-facing settings, improved diagnostics and live UI validation.

## Future distribution (after release gate)

- Versioned, signed or verifiable release artifacts and installer; updater independent of source checkout.
- Test installation, updates and rollback on supported Windows versions.
