# Phase 5 — Verification (2026-09-14)

Environment: no `dotnet` SDK on build agent; verification = static wiring checks + Python mirror of body-discount rules + packing parse of `GetPriorityFloors`.

## Result: **PASSED (29/29)**

### Wiring
- `GetP0Floors` merges S∪A∪B
- `FormatFloorDiscounts` / `DescribeAttrFloorDiscount`
- Key-stat pills + threshold chips use **effective** floors
- `FloorDiscounts` on role / shortlist / First 23 exports
- Allocation log always has floor-discount section
- Fit column + overview profile gaps present
- Pills: met = blue, over = green

### Phase 4 packing (parsed from source)
- DMF-Def S = full Defending; A = accel only
- CMF A = pure Passing
- AMF-Sub A = pure Dex; B = speed+finish
- Cut / SS S includes TP with BC; A = speed only
- Cross A includes TP with BC; B = curl only

### Body discount smoke
- GK reach 90→87 (arm coverage)
- CB tackle→87, PC→82 (leg + torso)
- CF-Trgt TP→82, heading→87 (torso + jump height)

### Unit tests present
`BodyMetricFloorTests`: B-band map, CB PC, CF-Trgt TP, effective S completion, etc.

## On your machine
```bat
dotnet test -c Release
```
Then: Build First 23, open CB ranks (Fit + pills), check allocation log `FloorDisc:` line, export CSV for `FloorDiscounts` column.
