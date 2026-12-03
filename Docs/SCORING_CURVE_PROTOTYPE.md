# Curve scoring prototype

**Date:** 2026-11-07. **Status: Curve is the default** (owner decision, 2026-11-07).
- **Legacy** is still available from the toolbar's **Score: Legacy | Curve** switch.
- Saved settings from before the switch move to Curve unless the user has picked a model since (`AppSettings.ScoringModelChosen`).
- `RoleSnapshotTests` now pins Curve. **Specs:** `ScoringCurveTests`.

## What Curve changes

| | Legacy | Curve |
|---|---|---|
| Attribute weight | Tier budget split evenly: S 55, A 30, B 12, residual sinks 7. A lone S attribute takes ~53% (Cut/SS/AMF acceleration). | Fixed weight per attribute by its highest tier: S 4.5, A 2.5, B 1, residual 0.6. Normalised to 100. Each attribute counts once. |
| Value of a stat | Raw stat | Game value: Speed, Accel, Dribbling, TP, Finishing, Low/Lofted Pass and Heading follow the 60/90 curve (≈40% per point from 90; `SOURCES_LEDGER.md` S1). Other stats are linear. |
| Under a floor | Band multiplier: S `v × (0.62 + 0.22·v/t)`. **~15-point step** one point under. | Game value minus a tier penalty on the missing value (S 1.0, A 0.6, B 0.3). One point under costs about 1–2. |
| Over a floor | S 8%, A 15%, B 22%, residual 12% | 50% of the game value gained; **75% for S-band curve stats** (since 2026-11-21) |
| **Fit** (drives `#` ranks) | 100 × floor completion (capped) + body + 0.12 × After | **After + ½ body** |

Allocation is unchanged: the same builds are bought in both models on the 177-card fixture. Only the ranking changes.

## Findings (177 fixture cards × 56 roles, manager boost 3)

1. **The After formula alone barely matters.** Legacy and Curve After rankings agree at Spearman 0.98–0.997 per role. After training, good cards reach their floors, so the floor cliff rarely bites at the top.
2. **The real ranking problem was Fit.** Floor completion is capped at 100%, so the best cards tie on it. The **body bonus** (+3 / +4.5 for Dribbler roles) and a sliver of After (×0.12, ≈1 point of spread) then decide. Result: AMF/Cut/SS/CF-Pace top 5 were mostly **several versions of the same short, agile player**, and Dribbler roles were led by the shortest cards.
3. **With Curve Fit (After + ½ body)** the top lists follow attributes: the duplicates drop out and
   cards with better trained attributes move up. Only GK, CB, DMF and CF-Trgt lists stay essentially unchanged.

Rank correlation of Fit between the models is 0.92–0.99 per role. Top-10 overlap is 1–3 for the AMF/Cut/SS roles and 6–10 elsewhere.

## No external card benchmark exists yet

- "Amadeusz' Players Suggest" on Skye's encyclopedia is a **pro-player vote on shooting skills**, not cards.
- Its "Tiers" section ranks Showtime skills and Link Up plays, not cards.
- So the check against outside opinion has to be **your judgement**: compare the two models' top lists in the app.

**Side finding (pro vote, 19 judges):** First-time Shot 4.95, Bullet Header 4.79, Long-range Shooting 4.68, Long-Range Curler 4.63, Phenomenal Finishing 4.63, but **Acrobatic Finishing only 3.06**. **Applied 2026-11-07:** CF-Pace, CF-Trgt, CF-Drib and CF-Bal now require Long Range Curler instead of Acrobatic Finishing. The CF sub roles were unaffected (they take Super-Sub plus the first three).

## Not in the prototype

- A hard-threshold step bonus for tested breakpoints (DA 70 and similar).
- A cap on any single attribute's weight.
- Re-tuning the Dribbler height bonus (`SOURCES_LEDGER.md` S13).
- Changing allocation itself.
