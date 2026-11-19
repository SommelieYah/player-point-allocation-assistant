# Strict S → A → B floor closure (Phases 1–6)

## Behaviour
- **Stage advance** uses effective floor gaps only (`BandGapRemaining` + `HasBuyableBandGap`).
- Family % targets (`GetFamilyTargets`) remain for display / weighted profile score — **not** stage gates.
- **GetCreditBands** returns only the active stage band (S or A or B) so yield never mixes bands.
- **StageSCategoryBias** is neutral (1.0); within-stage finish bias still prefers largest remaining gap.

## Escape
If a band still has unmet floors but none are buyable (HardCap / role filters), the stage advances so allocation cannot spin forever.

## Phase 4 — Residual & polish
1. Residual floor-close only (S > A > B priority).
2. Open floors + unaffordable next buy → strand; polish restricted to open-floor categories.
3. All floors met → balanced overshoot polish to HardCap 99.

## Phase 5 — Logs & summary
- Stage lines: `(strict) | S x/y closed, A … | open S= A= B=`
- Summary: **✓ only when every effective floor in the band is met** (not when % ≥ family target).
- Family targets labeled display/score only.
- Ship QA expects strict floor stages.

## Phase 6 — Tests
- `StrictBandStageTests`, `Phase4ResidualPolishTests`, `Phase6StrictAllocateTests`

## Next
- Phase 7: user log review on a fresh export
