# Riot product review — public release blocked

Reviewed 2026-12-20. Product registered; developer portal shows Pending Review. No approval has been granted. This is a project risk assessment, not Riot authorization.

- [League Client API and product registration](https://developer.riotgames.com/docs/lol): local League Client API use is unsupported for third-party applications, and products serving players must be registered regardless of API choice. Developers must disclose the endpoints and use cases.
- [Third-party applications](https://support.riotgames.com/en-us/riot/events/third-party-applications): automation acting on a player's behalf may be prohibited, and unauthorized tools can result in account penalties.
- [Developer API policy](https://developer.riotgames.com/docs/lol): products should not remove game decisions or provide unfair advantages.

Current features requiring specific written guidance: automatic match acceptance, champion hover/selection, lock-in, and banning. No clearance to publish or distribute them has been obtained. A disclaimer is not approval. Private distribution or personal use does not guarantee safety.

## Review request summary

Hello Riot Developer Relations,

We are developing LeagueLobbyAutomation, a Windows C# utility using the local League Client API. It stores prioritized champion preferences and optionally performs ready-check acceptance, champion selection/hover, champion lock-in and champion bans using local LCU requests. It does not read game memory, bypass Vanguard, alter in-game information, or simulate keyboard/mouse input. The tool is a development prototype; its source is publicly visible for review, but no public release is authorized.

Before public release, could you clarify whether each of these four automated actions is allowed under the current League of Legends developer and third-party application policies? We can provide endpoint details, source code and a prototype for review. We will disable or remove any disallowed functionality before public release.

## Endpoint inventory (for registration)

See [Engine.cs](../src/Core/Engine.cs) for the full, current definitions and request methods. The app reads gameflow phase, ready-check state, champion-select session, pickable/bannable champion IDs and champion summary/portraits; it writes ready-check acceptance and champion-select actions (including completion), with alternate local lobby-team-builder routes where available. The exact endpoint list must be included in the product submission and kept updated.

Portraits: the prototype prefetches public versions, champion metadata and champion square images from Riot Data Dragon, using the local client as a fallback. No LCU credentials or API key are sent to that service. No change to automated lobby actions.

**v0.4.4 additional read-only endpoint (to disclose in the existing Developer Portal submission):** `GET /lol-summoner/v1/current-summoner`. Used only to display the currently signed-in player's `gameName#tagLine` above the local dashboard. No identity is persisted, logged or transmitted externally. This does not alter any automated actions. No additional Riot approval is claimed.
