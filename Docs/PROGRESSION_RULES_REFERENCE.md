# Progression rules reference

**Verified against the code on 2026-11-06.** This is what `Services/ProgressionEngine.cs` actually does, not what earlier design notes intended. Where earlier summaries disagree with the code, section 10 lists the correction.

The full per-role tables (floors, weights, skill-cut and body-cut matrices, boost conversion) are **generated from the built engine** into [PROGRESSION_RULES_GENERATED.md](PROGRESSION_RULES_GENERATED.md). Regenerate after any engine change:

```
dotnet build eFootballProgressionPlanner.sln -c Release
dotnet fsi Docs/tools/dump_rules.fsx
```

Written as groundwork for a **position editor / creator**: section 11 lists what a role definition needs to carry.

---

## 1. Live allocation pipeline

`Allocate` (`ProgressionEngine.cs` ~2733) runs, in order:

1. **Effective floors** for this player and role (section 4).
2. **Forced targets** (opt-in, `ApplyForcedTargets`): the card's override (`Settings/forced_targets.json`) or else the role's `ForcedTargets`, in list order. Each buys the cheapest category containing the attribute until its **in-match** value (manager boost + boosters) reaches the target, up to HardCap, or until points run out / a category member hits HardCap; the log records the result and any stop reason. Skipped entirely when the card has manual locks for the role. No built-in role has forced targets, so default plans are unchanged.
3. **Manual locks** (`ApplyLockedLevels`): user-pinned category levels are bought first and pinned.
4. **`AllocateTowardProfile`**: strict **S → A → B**. Stays in a band until every floor in it is met or no category can still raise it. Each step buys the category with the best *gap-closed ÷ cost*, favouring categories that touch several open floors, floors within 2–4 points of done, and the single largest gap.
5. **`AllocateResidual`**: spends leftovers only on categories that still close a real S/A/B floor.
6. **`AllocateResidualPolish`**: if floors are still open, only floor-touching categories. Once all floors are met, raises priority attributes evenly above their floors (median-overshoot balancing) plus the role's residual "sink" attributes, up to HardCap.

**Removed 2026-11-09** (no live callers): the Phase A allocator (`Domain/PhaseA`, `AllocatePhase`), the synergy opportunist / Phase B (`Domain/Synergy`, `AllocateSynergyOpportunist`, `ExecutePhaseBSynergies`, `ProgressionResult.PhaseBActivatedSynergies`), NPPD (`ApplyNppd`, `Domain/Scoring`), `AllocatePriorityBand`, `ApplyPhysicalFrameScaling`, `ComputeSkillMultiplier`, `CountActiveSkillContributors`, `PhysicalRoleGamma` and the score-side synergy maths. `ScoreBreakdown` keeps its Synergy*/Frame/Playstyle/Nppd* fields (always 0/empty) so the CSV export format is unchanged. Still present: `GetCombinedFloor` (only legacy role names; `RoleSnapshotTests` records it). `AGENTS.md`'s old pipeline diagram ("Phase A → cascade → Synergy Opportunist → Phase B") described this removed design.

## 2. Categories, costs, caps

| Category | Attributes raised by +1 level |
|---|---|
| Shooting | finishing, set_piece, curl |
| Passing | low_pass, lofted_pass |
| Dribbling | ball_control, dribbling, tight_possession |
| Dexterity | acceleration, balance, att_awareness |
| LBS | speed, kicking_power, stamina |
| Aerial | heading, physical_contact, jumping |
| Defending | tackling, aggression, def_awareness, def_engagement |
| GK1 | gk_awareness, jumping |
| GK2 | gk_parrying, gk_reach |
| GK3 | gk_catching, gk_reflexes |

- **Cost of next level** = `1 + levels_already_bought / 4` → levels 1–4 cost 1 pt, 5–8 cost 2, 9–12 cost 3, …
- A level raises **every** member attribute by 1 (each capped individually), so you always pay for passengers.
- **Attacking roles never buy Defending**; non-GK roles never buy GK1–3; GK residual/polish never buys outfield categories.
- **Stamina is never a floor and never a reason to buy**, but LBS raises it as a passenger. Stamina soft cap is 99 (effectively none).

| Limit | In-match | Trained (boost 3) | Effect |
|---|---|---|---|
| Manager boost threshold | — | 83 | Trained ≥ 83 shows +boost in-match |
| **SoftCap** | 95 | **92** | Profile and residual stop raising an attribute here |
| **HardCap** | 99 | **96** | Polish can go up to here; a category is blocked once any non-stamina member hits it |

With boost 3, in-match targets 84–86 all map to trained 83 (83 + 3 = 86), so an 85 floor costs the same as an 86. Full conversion table: generated §5.

**Card boosters** (single import column `booster`): each adds `BoosterService.BonusPerAttribute` (**+1**, owner-confirmed 2026-11-13; earlier notes said +2) to its four attributes in-match, **after** the manager boost and the 99 cap (SOURCES_LEDGER S11):
`in-match = min(99, trained + boost if trained ≥ 83) + booster bonus` (`ProgressionEngine.InMatchValue`), so 96 trained + 3 + 1 = 100.
- Allocation: a boosted attribute's in-match floor is reduced by the bonus before the manager-boost conversion (`TrainedTargetFor`), so it is trained less; the allocation log notes "booster −1". SoftCap/HardCap still apply to the trained value (pre-booster).
- Scoring: After/AllSk/Fit score the in-match value including boosters; the game-value curve continues its top slope above 99.
- Base attributes in the file are never changed; boosters live in `Player.Boosters`.

## 3. Role floors (S / A / B)

Defined per role in **`Data/roles.builtin.json`** (embedded resource), served by `Domain/Roles/RoleRegistry` and read through `ProgressionEngine.GetPriorityFloors`. Each role there also carries its design `Notes`. Full table for all 56 roles: generated §1.

- **S** = core identity, **A** = key, **B** = secondary. Values are **in-match** targets.
- Floors drive almost everything else: allocation stages, score weights, under/over-target curves, completion %.
- An attribute may appear in two bands (CF-Bal: balance 95 in S **and** A). It then takes the **highest** band for stage/curve purposes but collects **both** bands' weight shares (CF-Bal balance weight 28.3 of ~104).
- A band with one attribute gives that attribute the band's whole share (DMF-Def: acceleration alone in A → weight 30; AMF: ball_control alone in S → 55).

### Example: CF-Drib vs CF-Bal

| | CF-Drib | CF-Bal |
|---|---|---|
| S | dribbling 90, tight_possession 90 | **balance 95**, finishing 90, ball_control 86 |
| A | balance 89, acceleration 90, finishing 90, ball_control 88 | **balance 95**, tight_possession 90, physical_contact 89 |
| B | speed 88, att_awareness 90, curl 80 | dribbling 90, att_awareness 90, acceleration 90 |
| Scored, not trained (`RatedStats`) | physical_contact | — |
| Required skills | Double Touch, Sole Control, First-time Shot, Long Range Curler | First-time Shot, Double Touch, Long-range Shooting, Long Range Curler |
| Body fit | Dribbler (height) | Dribbler (height) |
| First buys | **Dribbling** (one level moves both S floors and ball_control), then Dexterity | **Dexterity** (balance 95; accel + awareness ride along into B) |

## 4. Effective floors (dynamic thresholds)

`GetEffectiveP0Floors` (~line 690), then `GetAllocationFloors`:

1. Start from S ∪ A ∪ B base floors (highest value if an attribute is in several bands).
2. **Super-Sub**: on `*-Sub` roles, if the card has Super-Sub → **every floor except stamina −1** (eF2027: +1 to 25 stats from the second half; `SOURCES_LEDGER.md` K1). `ApplySuperSub` / `SuperSubFlat`. History: every floor −3 until 2026-11-06, then briefly AA/finishing ×1.05 (eF2026 data).
3. For each attribute, compute the best **skill cut** and the best **body cut**. The **larger cut wins**; skills don't stack with each other or with body (tie → the higher minimum).
4. New floor = `max(minimum, floor − cut)`. ⚠️ If the base floor is already below the minimum, this **raises** it (section 9).
5. Convert in-match → trained for the manager boost.

**A cut only applies if the role already has a floor on that attribute.** Skills and body never add floors. That is why several rules below never fire.

Skill names are matched loosely (`HasSkill`): case, spaces and hyphens ignored, and **substring either way** (`"Sole Control"` matches a skill containing that text).

**Playstyle does not change floors** (section 7).

## 5. Skill cut rules

Code: `ComputeSkillCuts`. "Pull to ≤X" means the cut is whatever reaches X (at least the stated minimum cut), so it can be much larger than the headline number. Which roles each one actually hits: generated §3.

**Gating (since step 2):** a role-gated rule applies only if the role lists its ID in `SkillRules` (`Data/roles.builtin.json`; IDs and descriptions in `Domain/Roles/SkillRuleCatalog.cs`). Rules marked "any" in the gate column are ungated. The "Role gate (as coded)" column below records which built-in roles carried each rule when the gates were name checks; the per-role lists were generated from that code, and the snapshot test confirms identical behaviour. Per-role lists: generated §6.

**Changed 2026-11-06** (tested skill effects; `Docs/GAME_KNOWLEDGE_VALIDATION.md` §7). Rows marked ~~struck~~ were **removed**: the skill gives no floor relief. A second pass the same day (eF2027 code reads, `Docs/SOURCES_LEDGER.md`) removed Gamesmanship, First-time Shot, Weighted Pass, Low Lofted Pass, Phenomenal Pass, Aerial Superiority and the Phenomenal Finishing balance cut. Retired IDs in saved role files still load (`SkillRuleCatalog.Retired`). Their catalogue IDs are gone.

| Skill | Attribute: cut, minimum | Role gate (as coded) | Fires? |
|---|---|---|---|
| Super-Sub | every floor −1 except stamina (see §4) | `*-Sub` roles | yes |
| Pinpoint Crossing | lofted_pass −4 (min 80) on roles **without** `PinpointCrossingCross`; crossing roles get no cut (Lofted 90 kept) | any | yes (non-crossers) |
| ~~Through Passing~~ (~~Weighted Pass~~ removed earlier) | low_pass pull to ≤82 (≥ −3), min 80 | any | **removed** 2026-11-29 (K12: +5 aim on through balls only) |
| ~~Outside Curler~~ | curl −3, min 78 | any | **removed** 2026-11-29 (K19: motion, no Curl stat) |
| ~~Fighting Spirit~~ | stamina −2; physical_contact −2 (min 80) | starters (non-Sub) | **removed** |
| ~~Aerial Superiority~~ | jumping −3, min 75 | CB, CB-Sub, CF-Trgt, CF-Trgt-Sub | **removed** |
| ~~Sole Control~~ | tight_possession −4 (min 80), ball_control −4 (min 82) | AMF*/CMF*, name contains "Cut", SS* | **removed** |
| ~~Double Touch + Flip Flap + Sole Control~~ | dribbling −5, min 85 | Sole-control roles or AMF/CMF/SS | **removed** |
| ~~Cut Behind & Turn~~ | balance −3, min 82 | any | **removed** |
| One-Touch Pass | tight_possession −2, min 82 | CMF*, DMF-Launch* | **never** |
| Blocker | aggression −3, min 85 | CB(-Sub), DMF(-Sub), DMF-Def(-Sub), DMF-Pivot(-Sub) | **never** |
| ~~Interception~~ | tackling −3, min 85 | CB, LB/RB-Def, LMF/RMF-Def, DMF, DMF-Def, DMF-Launch (+Subs). **Not DMF-Pivot** | **removed** |
| ~~First-time Shot (a)~~ | ball_control −3, min 86 | CF-Pace*, SS* | **removed** |
| ~~First-time Shot (b)~~ | finishing −5, min 84 | CF*, SS*, AMF-Speed* | **removed** |
| Long-range Shooting | finishing −3, min 75 (was: pull to ≤85, and Long Range Curler also triggered it, until 2026-11-29; K14, K28) | AMF/CMF/SS | yes |
| ~~Gamesmanship~~ | physical_contact −4, min 80 | CF*, SS*, LWF*, RWF*, **LMF*, RMF*** (incl. the *Def* wide mids), AMF/CMF, "Cut" | **removed** |
| Edged Crossing | lofted_pass pull to ≤85 (min 80); curl −3 (min 78) | any role **with a lofted_pass floor** (the curl cut is nested inside that check) | yes (curl only on Cross wingers) |
| Low Screamer | kicking_power −4, min 78 | CF-Pace, SS, AMF/CMF, "Cut" | **never** |
| ~~Phenomenal Pass / Visionary Pass~~ | balance −3, min 80 | AMF/CMF, DMF-Launch | **removed** |
| Track Back | def_engagement −5, min 50 | forward roles (CF/SS/LWF/RWF/LMF/RMF) | **never** |
| Willpower (~~Attacking Surge~~ removed) | finishing −3, min 80 (ramps +1/shot up to +8) | any | yes |
| Phenomenal Finishing | finishing pull to ≤85 (min 83); ~~balance −4~~ removed | CF*, SS*, AMF/CMF | yes, ⚠️ raises AMF-Pass finishing 80→83 |
| ~~Acrobatic Finishing~~ | tight_possession −3 (min 75), balance −3 (min 80) | CF*, SS* | **removed** |
| ~~Bullet Header~~ | heading pull to ≤82 (≥ −4), min 80 | CB(-Sub), CF-Trgt(-Sub) | **removed** |
| ~~Aerial Fort~~ | heading −3 (min 80), def_awareness −3 (min 85) | CB, DMF, DMF-Def, DMF-Pivot (+Subs) | **removed** 2026-11-29 (K8: the skill boosts PC and Jump) |
| Long-reach Tackle | tackling −3, min 78 | same as Interception | yes |
| Dipping Shot / Knuckle Shot | kicking_power −4, min 80 | CF*, SS*, AMF/CMF | **never** |
| ~~Rising Shot~~ | finishing pull to ≤84 (≥ −3), min 80 | AMF/CMF | **removed** |
| ~~Low Lofted Pass~~ | lofted_pass pull to ≤82 (≥ −3), min 80 | any | **removed** |
| Acrobatic Clearance | balance −3, min 75 | CB(-Sub) | **never** |
| ~~Blitz Curler~~ | curl −8 (min 80); kicking_power −4 (min 82) | "Cut", SS*, AMF/CMF, CF-Pace* | **removed** |
| Momentum Dribbling | dribbling −4 (min 82), speed −3 (min 85) | "Cut", SS*, name contains "Drib", CF-Pace*, AMF-Speed* | yes (CF-Drib yes, **CF-Bal no**) |
| Game-changing Pass | low_pass −6, lofted_pass −6 (min 82) | name contains "Pass"/"Launch"/"Cross", CMF(-Sub), AMF(-Sub) | yes |
| Fortress | def_awareness −4, tackling −4 (min 88) | CB, DMF, DMF-Def, DMF-Pivot, LMF/RMF-Def (+Subs) | yes |
| ~~Acceleration Burst~~ | acceleration −4, min 88 | "Cut", AMF-Speed*, CF-Pace*, SS*, name contains "Off" | **removed** |
| ~~Man Marking~~ | def_engagement −3, min 78 | CB, DMF*, DMF-Pivot, LB/RB-Def (+Subs) | **removed** |

**Required skills** (`GetRequiredSkills`) only affect the score (+0.4 owned / −0.6 missing, clamped ±2) and AllSk. They lower floors only if the skill is also in this table *and* the role passes its gate.

## 6. Body metric cut rules

Code: `ComputeBodyMetricCuts`. Runs only if the card has at least one of arm coverage, leg coverage, jumping height, torso collision or leg length (**arm_length alone is not enough**). Matrix: generated §4.

**Gating (since step 2):** each role has a `BodyCutProfile` (`Goalkeeper`, `CentreBack`, `DefensiveLine`, `TargetForward` or `None`) that selects the rule group below. The same profile picks the body notes in the First 23 justification. The Fit bonus uses a separate `BodyFitProfile` (`Goalkeeper`, `CentreBackFrame`, `DefensiveLine`, `TargetForward`, `PaceAttacker`, `Dribbler`, `None`). `Dribbler` (CF-Drib, CF-Bal, AMF-Drib, L/RMF-Drib +Subs) is height-based: ≤173 cm +3, 174–176 cm +1.5, plus +1.5 at 174 cm+ with Momentum Dribbling. It applies without any body-metric data. Note that LMF/RMF-Def use `DefensiveLine` cuts but the `CentreBackFrame` fit.

**Data (2026-11-14):** the profiles are no longer code. The rules below and the Fit tiers live in `Data/body_profiles.builtin.json` (`BodyProfileRegistry`, `Domain/Roles/BodyProfiles.cs`), which reproduces this section exactly. Users can override them or add profiles in `PlannerData/body_profiles.user.json` (Role editor → Body profiles), and roles name their profiles as strings. `PaceAttacker` stays a coded special (`PaceAttackerFrame`). When editing the built-in file, rerun `RoleSnapshotTests` and regenerate the generated tables.

| Body field | Threshold | Role gate | Cut | Fires? |
|---|---|---|---|---|
| arm_coverage_radius **or** arm_length | ≥ 170 / ≥ 9 | GK, GK-Sub | gk_reach −3, min 87 | yes (arm_length only with other body data) |
| jumping_height | ≥ 265 | CB, CB-Sub | jumping −5, min 80 | **never** (CB has no jumping floor) |
| leg_coverage_radius | ≥ 182 | CB, CB-Sub | tackling −3, min 85 | yes |
| torso_collision | ≥ 52.5 | CB, CB-Sub | physical_contact −3, min 80 | yes |
| torso_collision | ≥ 52.5 | LB/RB-Def, LMF/RMF-Def, DMF, DMF-Def, DMF-Pivot, DMF-Launch (+Subs) | physical_contact −4, min 80 | yes |
| leg_coverage_radius | ≥ 182 | same group | tackling −2, min 85 | yes (not DMF-Launch: no tackling floor) |
| torso_collision | ≥ 52.5 | CF-Trgt(-Sub) | tight_possession −4, min 80 | **never** (no TP floor) |
| jumping_height | ≥ 265 | CF-Trgt(-Sub) | heading −2, min 84 | yes |

No body cuts exist for pace CFs, wingers, AMF, CMF, SS, CF-Drib or CF-Bal. Short legs / low centre of gravity (`leg_length`, `CenterOfGravityIndex`) only feed the **Fit** pace-frame bonus (`PaceAttackerFrameBonus`, capped at 3), never floors. CF-Pace (+Sub) use `BodyFitProfile` **None** since 2026-11-25: the bonus rests on the leg-length claim S14 refutes, and it was deciding CF-Pace near-ties. Shoulder, neck, chest, thigh, waist, arm size and calf fields are loaded but unused.

Body also feeds **Fit** (First 23 ranking) via `BodyFitBonusDetailed`: GK arm/height, CB-type jump/leg/torso/height, FB/DMF torso/leg, CF-Trgt torso/jump/height, pace attackers' frame bonus.

## 7. Playstyle

`ApplyPlaystyleWeightOverrides` (~line 2335). **Score only.** It never changes floors or what gets bought.

| Playstyle (loose match) | Weight multipliers |
|---|---|
| Hole Player | att_awareness ×1.20, acceleration ×1.15, finishing ×1.15 |
| Creative Playmaker | low_pass ×1.20, lofted_pass ×1.15, tight_possession ×1.15 |
| Goal Poacher / Fox in the Box | finishing ×1.20, att_awareness ×1.20 |
| Anchor Man | def_awareness ×1.20, tackling ×1.20, def_engagement ×1.10 |
| Build Up / Orchestrator / Deep-lying | low_pass ×1.15, lofted_pass ×1.15, ball_control ×1.10 |
| Prolific Winger / Roaming Flank / Winger | acceleration ×1.15, speed ×1.10, ball_control ×1.10, finishing ×1.10 |
| Defensive Full-back / Fullback | def_awareness ×1.15, tackling ×1.10, speed ×1.10 |
| Target Man | heading ×1.15, physical_contact ×1.15, att_awareness ×1.10 |

- Only multiplies attributes the role already weights; never adds one.
- `if / else` chain: one rule per playstyle string. Primary and secondary playstyles each apply once, so the same style in both stacks (×1.2 × 1.2).
- Weights are re-normalised, so a boost slightly shrinks every other attribute's share.

## 8. Scoring (After)

> **Since 2026-11-07 the default model is Curve.** See `Docs/SCORING_CURVE_PROTOTYPE.md`.
> - Weights: per attribute by tier.
> - Stat values: the game's 60/90 curve, with a smooth under-floor penalty.
> - Over the floor: 50% of the game value gained (`CurveOverKeep`); **75% for S-band attributes on the curve** (`CurveOverKeepCoreCurve`, since 2026-11-21), because the curve already discounts points above 90.
> - **Fit = After + ½ body.**
> - **Weak foot (roles with `PreferInvertedFoot`, since 2026-11-21):** a card on its natural side has `WeakFootPenalty` taken off its in-match Finishing and Curl before scoring: `WeakFootKickShare` (0.5) × the weak-foot loss at its Weak Foot Accuracy (`WeakFootKickLoss`: finishing 15/11/7/3, curl 24/17/10/3 at Low…Very High; SOURCES_LEDGER S15). Blank accuracy → `WeakFootUnknownLevel` (High); blank strong foot → no penalty. Inverted cards: no penalty. Replaces the flat inverted-foot Fit bonus (+2, then +1 earlier on 2026-11-21, now removed). Applies to both scoring models; allocation is unchanged. The why-compare `Fit_BodyReasons` column states the penalty.
> - **Scored, not trained (`RatedStats`, since 2026-11-26; the Drib roles rate physical_contact):** weight `CurveTierWeight["A"]`, value = `GameValue` point for point (`RatedBand`: no target, no under-penalty, no over-halving). Never a floor or sink, so allocation ignores it. Legacy: shares the 7% residual mass.
> - **Weak-foot first touch (roles with `ScoreWeakFootTouch`, the Touch and Drib roles, since 2026-11-25):** `WeakFootTouchPenalty` = `WeakFootTouchShare` (0.5) × `WeakFootTouchLoss` (20/13/6/0 at Low…Very High; SOURCES_LEDGER S16) off the in-match Ball Control before scoring. Blank accuracy → High. Scoring only.
>
> The rest of this section describes the **Legacy** model, still selectable in the toolbar.

`ScoreDetailed` (~line 2609): **After = Σ(effective attribute value × weight share) + required-skill term (±2) + completion term (0–5)**.

- **Weights**: S share 55, A 30, B 12 (equal split inside a band), residual-only sink attributes 7. Stamina never weighted. Generated §2.
- **Values are in-match** (manager boost applied) and compared to **base table targets** (not body/skill-reduced ones).
- **Under target**: `v × (base + ratio × v/target)` with S (0.62, 0.22), A (0.72, 0.20), B (0.80, 0.16), residual (0.85, 0.15). Missing S floors hurts most.
- **Over target**: `target + (v − target) × rate`, rate S 0.08, A 0.15, B 0.22, residual 0.12. Past the floor gives very little.
- **Completion term**: 5 × weighted closeness to **effective** floors (S 0.50, A 0.30, B 0.20; DMF-Launch 0.45/0.30/0.25).
- **AllSk** = After with the skill term replaced by "all required skills owned".
- **Synergies contribute 0.** `ComputeSynergyBreakdown` exists but `ScoreDetailed` sets every synergy column to 0.
- **Fit** (First 23) = 100 × weighted S/A/B completion + body-fit bonus + 0.12 × After (or AllSk).

## 9. Known issues found while verifying

Decisions for the owner. Partly overtaken by the 2026-11-06 game-knowledge pass (`GAME_KNOWLEDGE_VALIDATION.md` §7). That pass removed Sole Control, Interception, Fighting Spirit, Attacking Surge and Blitz Curler relief, and replaced Willpower's stamina cut with a finishing cut, so those names in #1 and #4 no longer apply.

| # | Issue | Effect |
|---|---|---|
| 1 | Rules whose attribute is never a floor for their gated roles: Aerial Superiority, One-Touch Pass, Blocker, Low Screamer, Dipping/Knuckle Shot, Track Back, Attacking Surge/Willpower, Acrobatic Clearance, Fighting Spirit (stamina part), Blitz Curler (KP part); body: CB jumping height, CF-Trgt torso→TP | Owning the skill or body trait never lowers a target |
| 2 | Minimum clamp can **raise** a floor: `max(min, floor − cut)` when base < min. Seen: Phenomenal Finishing on AMF-Pass finishing **80 → 83** | Owning a good skill makes the build *more* expensive |
| 3 | Body cut gate ignores `arm_length` alone | GK with only arm_length data gets no reach relief |
| 4 | Name-pattern gates leak: Gamesmanship hits LMF/RMF-**Def**; Sole Control misses CF-Drib (a required skill there); Interception/Long-reach miss DMF-Pivot | Behaviour depends on role-name spelling |
| 5 | Legacy names (`"CF"`, `"CF-Pchr"`, `"DMFv2"`, `"LWF-Imp"`, …): **removed 2026-11-09** with the dead code that held them; only `GetCombinedFloor` still lists `DMFv2`/`CF`. Tests now use current role names | Resolved |
| 6 | Synergies: both the synergy catalog (`Domain/Synergy`) and the score-side synergy maths were inactive and were **removed 2026-11-09**. Synergy breakdown columns stay in the export, always 0 | Any doc claiming synergy effects is wrong |
| 7 | The old suite had drifted (legacy names, removed relief rules, synergy pipeline, breakdown identity). **Cleaned up 2026-11-09:** stale tests rewritten to current behaviour, tests of removed code deleted; the full suite passes. `RoleSnapshotTests` remains the refactor baseline | Resolved |
| 8 | Tests share the static `ProgressionEngine.ManagerBoost`. `SoftCap95Tests` used to leave it at 0, so several tests passed or failed depending on run order. **Fixed in step 2:** it now runs in the isolated `EngineGlobals` collection and restores the value. Tests that silently relied on boost 0 now fail consistently | Old suite results are now repeatable |
| 9 | Diagnostics quirks preserved as data: CB gets the "lacks Slide Tackle" notice but CB-Sub doesn't; LB/RB-Off (attacking full-backs) get "missing Interception/Blocker" core-skill warnings; DMF-Launch's diagnostic core skills (Interception + Through Passing) differ from its panel recommendations (Interception + Blocker, chosen by position) | Inconsistent advice; editable now via `CoreSkills` / `WarnWithoutSlideTackle` |

## 10. Corrections to earlier summaries

| Claim | Code reality |
|---|---|
| Playstyle lowers targets | Score weights only |
| Pipeline is Phase A → cascade → Synergy Opportunist → Phase B | Profile (S→A→B) → residual → polish. Phase A and Opportunist aren't called |
| Synergy locks (Burst 85/85, etc.) trigger spends and score | Not called; score synergy is zeroed |
| Combined floors (DMFv2 PC+bal ≥165, CF ≥170) | Only for role names that no longer exist; no effect |
| Polish stops at SoftCap | Profile and residual stop at SoftCap (trained 92); polish continues to HardCap (trained 96) |
| CB tall jumper → jumping floor 85→80 | CB has no jumping floor; never fires |
| Low CoG lowers tight_possession for pace CFs | Dead description code only; low CoG is a Fit bonus |
| Skill multipliers boost After | `ComputeSkillMultiplier` was never called (removed 2026-11-09) |
| Summary of skill cuts | Also missing: Gamesmanship, First-time Shot BC rule, Long-Range, Low Screamer, Edged Crossing. Phenomenal/Visionary Pass also covers AMF/CMF |

## 11. Role definitions (registry) and editor groundwork

**Step 1 done (2026-11-06):** role data moved from hard-coded switches into `Data/roles.builtin.json` → `Domain/Roles/RoleRegistry` → `RoleDefinition`. The engine's public methods (`GetPriorityFloors`, `GetRequiredSkills`, `AffinityKey`, `GetRoleFamily`, `IsAttackingMethodology`, `IsSubMethodology`, `RequiresDualCbDmfAffinity`, `GetResidualPreferAttrs`, `GetFamilyTargets`, `GetProfileCompletionWeights`, `GetConcurrentAbWeights`, `AllMethodologies`, `ShortlistMethodologies`) keep their signatures and read from the registry. Unregistered (legacy) names get neutral defaults. The registry validates on load: unique names, known attributes, floors 1–99, no stamina floors.

Behaviour is locked by `RoleSnapshotTests`: all 177 fixture cards × 56 roles (plus boost-0 and manual-lock samples) must match `Fixtures/role_snapshot.golden.txt` exactly. For a deliberate behaviour change, set `UPDATE_ROLE_SNAPSHOT=1`, run the test, and review the golden diff.

| Field | Where it lives now |
|---|---|
| Name, order, `InShortlist` | registry |
| `Position` (affinity column) | registry |
| `Family` (Defence / Mid / Attack / Gk; Attack ⇒ no Defending) | registry |
| `IsSub` (Super-Sub applies) | registry |
| `RequiresSecondPosition` (was `RequiresDualCbDmfAffinity`; role field `AlsoPlaysAt`) | registry |
| `Floors` S / A / B | registry |
| `RequiredSkills` | registry |
| `ResidualSinks` | registry |
| `StageTargets`, `CompletionWeights`, `AbWeights` | registry (resolved per role) |
| `Notes` (design rationale) | registry |
| `SkillRules` (which role-gated skill cuts apply) | registry (step 2) |
| `BodyCutProfile`, `BodyFitProfile` | registry (step 2) |
| `CoreSkills`, `WarnWithoutSlideTackle` (diagnostics) | registry (step 2) |
| GK-only category rules | `Family == Gk` (step 2) |
| Inverted-winger warning | role `Position` (RWF/RMF vs LWF/LMF) (step 2) |
| Panel core-skill recommendations | role `Position` (unchanged logic) |
| Role names used directly by `MainViewModel` (First 23 pools, booster maps, CF-sub fills) | **still** name checks in the VM |

**Step 2 done (2026-11-06):** the live engine has no role-name checks left. A role defined only in data (any name) gets its skill relief, body cuts, body fit, GK handling and diagnostics from its fields. The uncalled code that still held name checks (`ApplyPhysicalFrameScaling`, `ComputeSkillMultiplier`, `CountActiveSkillContributors`, `PhysicalRoleGamma`, Phase B synergy candidates, `AllocatePhase`) was removed on 2026-11-09. The duplicate `DescribeBodyMetricFloorDiscounts` was removed.

**Step 3 done (2026-11-06): role editor and user roles.**

- **Opening it:** settings (gear) menu → **Role editor…** opens a separate window. On the left is the role list (line badge; *modified* / *custom* badges). In the middle is the editor. On the right are the checks and a live preview.
- **Storage:** `%APPDATA%\eFootballProgressionPlanner\roles.user.json`, in the same format as the built-ins and next to `settings.json`. A role with a built-in name **overrides** it in place ("Reset to built-in" removes the override). Other names are **custom** roles, listed after the built-ins. Saving an override identical to the built-in removes it. A broken file is moved aside (`roles.user.json.bad-<time>`) and the app starts on the built-ins, with a line in the log.
- **Validation (blocks saving):** name is 1–24 characters and unique; position is one of GK…CF; attributes are known; floors are 1–99; no stamina floor; rule IDs are known; "Sub of" must be a starter role. Names `All`, `Shortlist` and `First 23` are reserved.
- **Checks (warnings, `RoleLint`):** an attribute in several bands; a floor above 95; floors the role can never buy (Defending on attacking roles, GK attributes); skill rules or body cuts with no floor to act on; minimums that would **raise** a floor; a sub with no starter; all completion weights at 0.
- **Live preview:** pick any loaded card and points. It allocates the **saved** role against the **draft** (via `RoleRegistry.RegisterPreview`, a private key that never appears in lists), showing After / AllSk / Fit, S/A/B completion, points, levels per category, and each floor with this card's relief and before → after values.
- **After saving:** the main window drops cached allocations and ranks, updates the dropdown, chips and left nav (grouped by the role's position), gives new roles a build depth, and rebuilds all shortlists and First 23. If a build is already running, it runs again when that finishes. Deleting the role you're viewing switches to All. Shortlists are rebuilt, so a renamed or deleted role's shortlist entries disappear. First 23 profile slots naming a missing role are skipped when read but stay in `first23_profiles.json`, so they come back if a role with that name is re-created.
- **Since 2026-11-25:** every role, custom ones included, is listed in the First 23 editor and sorted into its DEF/MID/ATT family by position. Still name-based: the wing/CF bench padding. The pace rule is now the default First 23 **bench rule** (editable, per profile; `MainViewModel.ApplyBenchRules`). Groundwork for adding them: `RoleDefinition.SubOf` (set on all 28 built-in subs), `Line` (GK/DEF/MID/ATT) and `Side` (L/C/R) from `Position`, plus `RoleRegistry.SubVariantOf(starter)` / `StarterOf(sub)` to replace the `role + "-Sub"` / `StartsWith("CF")` name logic in `MainViewModel`.

Tests: `RoleRegistryTests` (data and validation); `RoleEditorUiTests` and `MainWindowRolesUiTests` drive the real windows headlessly (Avalonia.Headless) against temp roles, settings and efp folders, and save screenshots to `Exports/debug/role_editor_*.png`. Test-only path overrides: `UserRolesStore.PathOverride`, `AppSettings.PathOverride`, `CsvPlayerLoader.RootOverride`.

Skill and body cut rules share one shape: **trigger** (skill set, or body field ≥ threshold) → **attribute** → **cut** (flat, or pull to ≤X) → **minimum** → **trait gate**. An editor should warn when a role has no floor for an attribute a selected trait's rules target, and when a minimum would raise a floor.
