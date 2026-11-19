# Phase C & D — Floor discount policy

## Phase C (stacking) — DONE in Phase A/B

| Rule | Status |
|------|--------|
| C1 `max(bodyCut, skillCut)` per attr | `GetEffectiveP0Floors` |
| C2 Super-Sub before max | Applied first on Sub/Imp |
| C3 Clamp to winning MinFloor | `Math.Max(win.MinFloor, before - win.Cut)` |
| C4 Interception → tackling only | Phase B `ComputeSkillCuts` |
| C5 Sole + triad per-attr (no sum) | Independent FloorCut entries |

## Phase D — logs / UI

- Allocation log: `--- Floor discount reasons ---` via `DescribeFloorDiscountReasons` (source + ignored smaller cut).
- CSV: `FloorDiscounts` column = `FormatFloorDiscounts`.
- Pills: `FloorTooltip` / `DescribeAttrFloorDiscount` show `attr: base→eff (reason)`.
- First 23: first 2 discount reason lines only.
