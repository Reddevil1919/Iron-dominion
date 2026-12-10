# UI/UX
HUD: top bar credits/income, energy, timer, alerts; bottom left interactive minimap; center selection cards/health/rank; right contextual grid with hotkeys, costs, requirements, queues and progress. Minimap displays explored terrain, own units, visible enemy contacts and sectors only; click pan, contextual right-click order. No hidden information. Camera drag and existing controls preserved; configurable keyboard bindings, UI scaling and colorblind-friendly identifiers.
Commands: select, additive, group recall, attack move, stop, hold, queue, rally, patrol, repair, construct, cancel. Mixed selections show compatible subset with explicit feedback for rejected actors. Tooltips explain locked items and counter role. Alerts link to camera focus and are rate-limited. Menus: main, skirmish setup, options, pause, results; settings persist independently of match.
## Acceptance
960x540 minimum smoke, 1080p and 1440p real display checks; no clipping or inaccessible controls. Minimap click transforms tested at map edges and camera zoom. No mouse orders through UI. Keyboard-only common orders, remapping conflict feedback, audio settings persistence. Tutorial completion under 15 min is a playtest target, not claim.

The advanced-match formation dropdown and destination feedback are
documented in the [movement guide](19-MOVEMENT-AUTHORING.md#controls-and-windows-playtest).
