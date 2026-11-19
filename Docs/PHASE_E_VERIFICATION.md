# Phase E — Floor discount verification

## Automated tests (`PhaseEFloorDiscountVerificationTests`)

| ID | Scenario | Assert |
|----|----------|--------|
| E1 | CB long legs + Interception | tackling 90→87 (no stack to 84); no DA skill cut |
| E1b | CB jump + Aerial Superiority | body cut wins; reason mentions body/jump height |
| E2 | LWF-Cut Sole + triad | TP−4, BC−4, dribbling−5 min 85 |
| E3 | CMF Through Pass + One-Touch | low_pass ≤82; TP−2 |
| E4 | CF-Pace-Sub Super-Sub | Super-Sub in reasons; all eff ≤ base |
| E5 | FormatFloorDiscounts / tip | non-empty CSV string; tackling tooltip |
| E6 | First 23 truncation pattern | first 2 lines + “more” when needed |
| E7 | Blocker | aggression −3 min 85 |

## Manual checks after local rebuild

1. Run allocation logs for a CB with Interception + high leg coverage → `Floor discount reasons` shows max wording.
2. Select a Cut player with Sole Control → key-stat pills show `P0 N*` and tooltip `base→eff (Sole Control…)`.
3. Export role ranks / First 23 → `FloorDiscounts` column populated.
4. Confirm ranks still sort by After/Fit as before (floors only affect allocation targets, not sort key unless you changed that).

## Command

```bash
dotnet test eFootballProgressionPlanner.Tests -c Release --filter "FullyQualifiedName~PhaseEFloorDiscount"
```
