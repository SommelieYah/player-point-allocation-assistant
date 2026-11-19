# Game knowledge vs. role builds — validation

**Date:** 2026-11-06. Compares the shipped role builds (`Data/roles.builtin.json`, `ProgressionEngine`) with game information supplied by the owner:

1. **Skye's eFootball database** (u/6kye), with tests by Zhuhai Amadeusz: skill effects, stat effects, stat thresholds, player model, skill suggestions per position. Called **"the database"** below. Please credit 6kye/Skye and Amadeusz if you republish anything from it.
2. **The craftable blue booster list** (29 boosters, +2 to four attributes each).
3. **A YouTube levelling guide** (transcript): priorities per position. This is an opinion source, not a tested one, so it only counts as supporting evidence.

Nothing here has been applied yet. Each proposal at the end needs a decision.

---

## 1. What the information covers

### Attribute thresholds: partly covered

| Attribute | Tested threshold | Meaning |
|---|---|---|
| Attacking Awareness | **90** | AI-run acceleration bonus from AA maxes out at 90 |
| Low / Lofted Pass | **82** min with Through Passing, **87** ideal | 82 × 1.2 rounds up to 99 on through passes |
| Lofted Pass | **90** with Pinpoint Crossing | 90 × 1.1 = 99 on crosses |
| Finishing | **90** | Enough for normal use; 99 from the Long-range Shooting +10% |
| Speed | **90** | Gains beyond 90 are 2.4× smaller |
| Acceleration | **88** min, **91** ideal | 88 unlocks a longer-stride animation; little gain beyond 91 |
| Heading | **89** | Unlocks the "arching backwards" header animation |
| Def Awareness | **70** (and 90, unquantified) | Below 70 DA, acceleration drops 0.5 per point in defensive play |

**Debunked or out of date:** Ball Control 91/92 (misinformation). Tight Possession 86 and Physical Contact 75 (old game versions). "Benefits at 85/90/95/99" (no special increase at any round number).

**Linear, so no thresholds exist:** Kicking Power, Jump, Stamina.

**Not covered at all** (no tested breakpoints): **Balance, Dribbling, Tight Possession (current game), Physical Contact (current), Ball Control, Tackling, Aggression, Def Engagement, Curl, Set Piece, and all GK stats.** Floors on these attributes are judgement calls, not breakpoints. The database's stat descriptions say what each one *does*, which can guide those calls.

### Boosters: same four attributes as the app, +1 each
All 29 boosters (your note says 28, but lists 29) are in `Services/BoosterService.cs` with the same four attributes.

**2026-11-13: owner confirmed boosters are +1 per attribute in-game (previous notes said +2).** The bonus lives in one constant, `BoosterService.BonusPerAttribute = 1`. Boosters are added after the manager boost and the 99 cap (SOURCES_LEDGER S11), so 99 + a booster reads 100. Card boosters come from the import file's `booster` column(s); see PROGRESSION_RULES_REFERENCE §2.

---

## 2. Role floors vs. tested thresholds

| Finding | Roles affected | Verdict |
|---|---|---|
| **Ball Control floors of 92 / 90 / 88 / 86** come from the debunked BC 91/92 threshold. Ball Control has **no** breakpoint. It improves first touch and feints linearly. | Every attacking role (36). AMF, Cut/SS and the BC-led roles have BC in **S**, so it drives their first buys. | **Not supported as a breakpoint.** Keep Ball Control as a weighted attribute, but don't treat any exact number as a must-hit. |
| **Acceleration 94** (above the 91 ideal) | LWF/RWF-Cut, SS, CF-Pace (+Subs), all in band **S** | **Over-target.** Returns are greatly diminished above 91. Proposal: 91. |
| **Acceleration 90** (between 88 and 91) | CF-Drib, CF-Bal, LMF/RMF-Drib, AMF-Drib | Fine either way; 91 is the tested "ideal". |
| **Speed 93** (above 90) | LWF/RWF-Cut, SS, CF-Pace (+Subs), band **A** | **Over-target.** Gains above 90 are 2.4× smaller. Proposal: 90. |
| **Attacking Awareness 92 / 95** | CF-Pace-Sub 95, CF-Trgt-Sub 95, CF-Drib-Sub 92, CF-Bal-Sub 92 | The acceleration benefit stops at 90. The video argues for 90+ on CFs for positioning, and **Super-sub adds +5% AA** (90 → 95 in-match). Proposal: 90 on subs. |
| **Tight Possession 86** (an eF24/25 threshold) | LB/RB-Off (+Sub), AMF-Speed-Sub | **Out of date.** The number itself carries no meaning now. |
| **Heading 89** | CB, LMF/RMF-Def, DMF-Pivot, CF-Trgt (+Subs) | **Supported**: the animation unlocks at 89. But the *Bullet Header* skill rule drops this floor to 82, which loses the animation (see §3). |
| **Finishing 90** | CF family, SS-Sub, AMF-Speed-Sub | **Supported.** |
| **Lofted Pass 90** for crossers | LWF/RWF-Cross, LB/RB-Off-Sub | **Supported**, but only *with* Pinpoint Crossing. 90 is the number that makes Pinpoint crosses 99. The engine's Pinpoint rule currently *lowers* it to 85 (see §3). |
| **Low Pass 82 / 85, Lofted 85 / 88** | CMF, DMF-Launch, AMF-Pass, Drib wide mids | Consistent with 82 min / 87 ideal for through-pass users. |
| **Balance 95 on CF-Bal** (in S *and* A) | CF-Bal (+Sub) | Balance has no tested breakpoint, so 95 is a design choice. The database says Balance governs recovering from lost balance, keeping form when shooting or passing under pressure, and jumping over tackles. That fits the CF-Bal identity, but nothing makes 95 special over 90. |
| **Jumping 85 for GK** | GK, GK-Sub (band A) | The database: Jump **does not** help normal GK saves, only chip shots and high balls; Reach and Arm Coverage do. The video lists jumping 4th for GKs. Proposal: move to B or drop. |
| **Def Awareness 70 rule** | All attacking roles (they never buy Defending) | Cards below 70 DA lose 0.5 acceleration per point in defensive play. That's a possible *score penalty* for low-DA attackers. It isn't modelled today; it's a flag, not a floor. |
| **Stamina** never a floor | All | Consistent with the database (linear) and the video ("5 subs; stamina not important"). Note the real fatigue effect: below 50% stamina all stats drop, up to 20% at 15% stamina (10% for speed and acceleration). |

---

## 3. Skill floor-cut rules vs. tested skill effects

The database sorts skills into three types. Only **stat-boost** skills actually change the numbers the game uses. **Parameter** skills change outcomes, such as error or ball path. **Animation** skills add moves. A skill can only fairly *lower a stat floor* if it boosts that stat, or if it clearly substitutes for what the stat does.

| Rule (engine) | Engine effect | Database says | Verdict |
|---|---|---|---|
| **Super-Sub** (all sub roles) | **every** floor −3 | Stat boost: **+5% Attacking Awareness and Finishing only** | **Too broad.** It shouldn't touch DA, tackling, speed, passing and so on. Proposal: only AA and finishing, scaled ×1.05 (90 → 85, because in-game boosted stats round up: 85 × 1.05 = 89.25 → 90). |
| Through Passing / **Weighted Pass** | low_pass pulled to 82 (min 80) | Through Passing: +20% **both** passing stats on through passes, 82 min. **Weighted Pass is a parameter** (own-half lofted balls drop closer), with no stat boost. | Through Passing is **supported** for low_pass and could also apply to lofted. Weighted Pass is **not supported** as a stat cut. |
| **Pinpoint Crossing** | lofted −4, or pulled to 85 on cross roles | +10% both passing stats **on crosses**; the 90 threshold is the target *with* the skill | **Backwards for crossers.** The skill is why 90 matters; it doesn't make 85 enough. Proposal: no cut on cross roles; at most a cut toward 82 where crossing is incidental. |
| **Long-range Shooting / Long Range Curler** | finishing pulled to 85 (min 75) | LRS: +10% finishing **outside the box only**; 90 gets 99. LRC: "over 10%" finishing, kicking power and curl on curl shots. | **Partly.** The boost only applies to some shots. A small cut is defensible; pulling to 85 is generous. |
| **First-time Shot** | finishing −5 (min 84); ball control −3 on CF-Pace/SS | Parameter: less error on first-time shots, no stat change | **Judgement.** No stat basis. The ball-control cut is unsupported. |
| **Phenomenal Finishing** | balance −4, finishing to 85 | Parameter: much less error from awkward body angles | Balance cut is **plausible** (balance = form under pressure); finishing cut is judgement. Also raises AMF-Pass finishing 80 → 83 (known issue). |
| **Acrobatic Finishing** | tight_possession −3, balance −3 | Animation only (bicycle and scorpion kicks) | **Not supported.** |
| **Sole Control** | TP −4, BC −4 | "Dribbling, first touch or tight control improvements were NOT observed"; only for ball roll | **Not supported. Remove.** (Also: CF-Drib, LMF/AMF-Drib *require* Sole Control, and the database marks it with no position priority at all.) |
| **DT + Flip Flap + Sole Control** | dribbling −5 | Animation combo (ball roll) | **Not supported.** |
| **Acceleration Burst** | acceleration −4 (min 88) | "As sharp touch is a feint, it is affected by the dribbling stats, **not Acceleration**" | **Contradicted.** Remove, or move to dribbling. |
| **Momentum Dribbling** | dribbling −4, speed −3 | Parameter: touch frequency beyond the stat limit (nerfed) | Dribbling cut is **plausible**; speed cut isn't supported. |
| **Cut Behind & Turn** | balance −3 | Animation (+ Cruyff fake shot) | **Not supported.** |
| **Blitz Curler** | curl −8, kicking power −4 | Changes trajectory only, "does NOT change stats" | **Not supported** (curl still sets curl amount). |
| **Low Screamer** | kicking power −4 | +5.5% ball speed ≈ +25 KP | **Supported**, but never fires (no role has a KP floor). |
| **Dipping / Knuckle Shot** | kicking power −4 | Parameter: trajectory, more goal chance | Judgement; never fires anyway. |
| **Rising Shot** | finishing pulled to 84 | "Actually **reduces** chance of scoring" | **Contradicted.** A harmful skill shouldn't earn relief. Remove. |
| **Interception** | tackling −3 | No stat change: reads passing lanes | **Not supported** for tackling. |
| **Long-reach Tackle** | tackling −3 | Animation + longer standing-tackle range | **Plausible** (range partly substitutes for tackle success). |
| **Man Marking** | def_engagement −3 | No stat change; AI marking reaction | **Not supported.** |
| **Fortress** | DA −4, tackling −4 (min 88) | +5% DA and tackling, **only while leading in the 2nd half** | Partly; conditional. |
| **Aerial Fort** | heading −3, DA −3 | Parameter: max jump height on clearances | Heading cut plausible; **DA cut not supported**. |
| **Bullet Header** | heading pulled to 82 | Parameter: much less header error under pressure | Plausible, **but** going below 89 loses the header animation. Proposal: cap at 89, not 82. |
| **Aerial Superiority** | jumping −3 | Parameter: wins aerial duels at similar jump height | Plausible (the video agrees), but never fires (no jumping floor on CB/CF-Trgt). |
| **Game-changing Pass** | low and lofted −6 | +10% passing, **only when drawing or losing in the 2nd half** | Partly; conditional. −6 is generous. |
| **Visionary Pass** | balance −3 | Helps only the **receiver** | **Not supported.** |
| **Phenomenal Pass** | balance −3 | Like Phenomenal Finishing, for passes | Plausible (same logic as Phenomenal Finishing). |
| **Gamesmanship** | physical_contact −4 | Easier to win fouls, "especially useful for players with **low balance**" | Plausibly a **balance** cut, not a physical_contact one. |
| **Fighting Spirit** | stamina −2 (dead), physical_contact −2 | Parameter: less shot and pass error near opponents; **no stamina effect seen** | **Not supported** (either part). |
| **Attacking Surge / Willpower** | stamina toward 78 (dead) | **Willpower: +1 finishing and kicking power per shot, up to +8** | **Wrong attribute.** If anything, a finishing cut. |
| Through/Outside Curler, Edged, Low Lofted | small passing/curl cuts | Outside Curler: more accurate trivela shots and passes; Low Lofted: faster, more accurate lofted passes | Judgement; mostly harmless. |

**Overall:** of the 30-odd skill rules, about **6 are supported**, **10 are plausible or judgement calls**, and **about 12 are unsupported or contradicted** by the tests. The biggest by impact are **Super-Sub** (every sub role, every floor), **Sole Control** (16 roles), **Acceleration Burst** (14 roles), **Pinpoint Crossing** (16 roles) and **Rising Shot**.

---

## 4. Body rules vs. the player model

| Engine rule | Database | Verdict |
|---|---|---|
| Torso Collision → lower physical_contact (CB, DefensiveLine) | Torso Collision = body volume in contact; shielding and shoulder-to-shoulder | **Supported.** |
| Leg Coverage → lower tackling | Leg Coverage = interceptions, **standing tackles**, blocks | **Supported.** |
| Arm Coverage / arm length → lower gk_reach | "**Reach + Arm Coverage** are the only variables in normal saves" | **Supported.** |
| Jumping Height → lower jumping (CB) / heading (CF-Trgt) | Jump Height = height + 54 + 0.666 × (Jump − 40), so the Jump stat feeds it directly | CF-Trgt heading cut **plausible**; CB jumping rule never fires (no floor). |
| Pace-attacker Fit bonus uses short legs / low centre of gravity | **Height** is the main input for smoothness: **166–173 cm** is the sweet spot, and smoothness drops noticeably at **174 cm** unless the card has Momentum Dribbling | **Partly.** A height-based smoothness bonus would match the tests better. Dribbler roles (CF-Drib, CF-Bal, AMF-Drib, LMF/RMF-Drib) currently get **no** body-fit bonus at all. |
| Weight | ~1:1 with Torso Collision | Not used. Torso Collision already captures it. |

---

## 5. Required skills vs. the database's position suggestions

The database marks skills **Must / Yes / Can** per position. The app's required skills (±2 score, AllSk) differ in places:

| Position | Database "Must" | App's required skills (examples) | Gaps |
|---|---|---|---|
| CF | Double Touch, Long-range Shooting, Acrobatic Finishing, First-time Shot, Outside Curler | CF-Pace: FTS, One-touch Pass, DT. CF-Drib: DT, **Sole Control**, FTS | LRS and Outside Curler missing everywhere; Sole Control is **unmarked** in the database |
| SS | DT, LRS, Acrobatic Finishing, FTS, OTP, Outside Curler | DT, OTP, Through Passing | LRS, FTS, Outside Curler |
| L/RWF | DT, Marseille Turn, LR Curler, LRS, FTS, OTP, Through Passing, Pinpoint, Outside Curler | Cut: DT, LR Curler, Cut Behind & Turn | Cut Behind & Turn is unmarked; FTS and LRS are Must |
| AMF | DT, Marseille Turn, LR Curler, LRS, FTS, OTP, Through Passing, Outside Curler | AMF-Drib: DT, **Sole Control, Flip Flap** | Sole Control and Flip Flap are unmarked |
| CMF | OTP, Through Passing, Outside Curler | OTP, Through Passing, Interception | Matches (Interception is "Yes") |
| L/RMF | OTP, Through Passing, Pinpoint, Outside Curler | Drib: DT, Sole Control, Flip Flap | Drib wide mids miss the passing Musts |
| DMF | OTP, Through Passing, Weighted Pass, Outside Curler, Man Marking, Interception | DMF-Def: Interception, Blocker, Man Marking | Matches the defensive half |
| L/RB | OTP, Through Passing, Pinpoint, Outside Curler, Man Marking, Interception, Sliding Tackle | Def: Interception, Track Back, Blocker | Track Back is "Can", Blocker "Can"; Sliding Tackle is Must |
| CB | Outside Curler, Man Marking, Interception, Blocker, Aerial Superiority, Acrobatic Clearance | Interception, Blocker, Aerial Superiority | Matches the core |
| GK | GK Long Throw | none (distribution skills deliberately excluded) | Left as your choice |

**Outside Curler** is a Must for every outfield position in the database, but the app only requires it for Cross wingers.

---

## 6. Proposed changes (need decisions)

Ordered by impact. All are data changes (`roles.builtin.json`) or skill-rule changes (`ComputeSkillCuts` + `SkillRuleCatalog`). The snapshot test will show exactly which rankings move for each one.

1. **Super-Sub → +5% AA and finishing only.** Replace the "all floors −3" rule with: att_awareness and finishing floors ÷ 1.05 (rounded up). This changes every sub role.
2. **Remove unsupported animation-skill cuts:** Sole Control, the DT/Flip Flap/Sole Control triad, Acrobatic Finishing, Cut Behind & Turn, Acceleration Burst (or move it to dribbling), Visionary Pass, Interception (tackling), Man Marking, Fighting Spirit, Blitz Curler (curl).
3. **Remove Rising Shot relief** (the skill lowers scoring chance).
4. **Fix Pinpoint Crossing for crossers:** keep lofted at 90 for Cross roles; the skill is what makes 90 worth it.
5. **Bullet Header:** don't cut heading below 89.
6. **Willpower:** move from stamina to a small finishing cut; drop Attacking Surge.
7. **Speed 93 → 90 and Acceleration 94 → 91** on Cut wingers, SS and CF-Pace (+Subs).
8. **Ball Control:** stop treating 92/86 as breakpoints. Options: (a) keep the numbers as soft targets but move BC out of band S where it leads (AMF, Cut, SS); (b) lower them to a common working value.
9. **Sub-role Attacking Awareness 92/95 → 90** (Super-sub adds the rest in-match).
10. **GK jumping 85:** move to band B or remove.
11. **Required skills:** add the database's "Must" core per position (FTS, LRS, OTP, Through Passing, Outside Curler…), and drop Sole Control / Flip Flap / Cut Behind & Turn as requirements.
12. **Body fit for dribblers:** a height-based smoothness bonus (166–173 cm best, a drop at 174+ unless the card has Momentum Dribbling) for CF-Drib, CF-Bal, AMF-Drib and the Drib wide mids.

Smaller follow-ups: a DA<70 acceleration penalty flag for attackers; weak-foot accuracy (−10% to −30% finishing and passing) for inverted wide roles; partial (conditional) relief for Fortress and Game-changing Pass.

---

## 7. Decisions (agreed and applied 2026-11-06)

All 12 are implemented. Specs: `GameKnowledgeRulesTests`. Effect on rankings: §8.

**Superseded by eF2027 evidence** (`Docs/SOURCES_LEDGER.md`, same day):
- Decision 1: Super-Sub is now every floor −1.
- Decision 7: Acceleration is now 90, not 91.
- The skill-relief rules listed in that ledger's "Applied" section.

**Source rule.** Where sources conflict, the **tested database (Amadeusz/Skye) wins**. A second, uncited threshold list (Ball Control 80/90/95, Tight Possession 76/86/91, PC 75/85, Balance 90/97, Momentum Dribbling "+6 stats", Acceleration 90) contradicts tested results, so those numbers are not used as breakpoints. Parts of it that don't conflict are kept as *judgement* inputs: Curl 90 for the finesse "whip"; Low Pass 76 baseline and 83–84 for curved through balls. It also confirms DA 70, Finishing 90, LRS +10% and Game-changing Pass +10%.

| # | Decision |
|---|---|
| 1 | **Super-Sub** lowers only the **Attacking Awareness and Finishing** floors, by the exact +5%: the new floor is the lowest base that reaches the target once boosted stats round up (90 → 85, 95 → 90; `ProgressionEngine.BaseForBoostedTarget`). No other floor changes. |
| 2 | **Remove** relief from Sole Control (TP/BC), the DT + Flip Flap + Sole Control triad, Acrobatic Finishing, Cut Behind & Turn, Visionary Pass, Interception (tackling), Man Marking, Fighting Spirit (both parts) and Blitz Curler (curl and KP). |
| 2b | **Acceleration Burst**: relief removed. |
| 3 | **Rising Shot**: relief removed. |
| 4 | **Pinpoint Crossing**: no cut on cross roles (Lofted stays 90). Other roles with a lofted floor keep −4 (min 80). |
| 5 | **Bullet Header**: no heading cut (keep 89 for the animation). |
| 6 | **Willpower**: finishing −3. **Attacking Surge**: no relief. |
| 7 | **Speed 93 → 90, Acceleration 94 → 91** on LWF/RWF-Cut, SS and CF-Pace (+Subs). |
| 8 | **Ball Control**: keep today's values, but move BC from **S to A** where it leads allocation (AMF, AMF-Sub, LWF/RWF-Cut (+Sub), SS (+Sub)). Drib roles keep BC 86 in S alongside Dribbling/TP. |
| 9 | **CF sub Attacking Awareness → 90** (CF-Pace-Sub, CF-Trgt-Sub 95 → 90; CF-Drib-Sub, CF-Bal-Sub 92 → 90). |
| 10 | **GK jumping floor removed** (GK, GK-Sub); Jumping stays a residual sink. |
| 11 | **Required skills** follow the database's position "Must" core, max 4 per role. List below (approved). |
| 12 | **New body-fit profile "Dribbler"** for CF-Drib, CF-Bal, AMF-Drib, LMF/RMF-Drib (+Subs): +3 at 166–173 cm, +1.5 at 174–176 cm, 0 above; +1.5 extra at 174 cm+ when the card has Momentum Dribbling. First 23 Fit only. |

### 11. Required skills (approved, applied)

> **Update 2026-11-07:** on CF-Pace, CF-Trgt, CF-Drib and CF-Bal, **Acrobatic Finishing** has been replaced by **Long Range Curler**. Reason: the pro-player vote scores Acrobatic Finishing 3.06/5 and Long-Range Curler 4.63/5 (`SCORING_CURVE_PROTOTYPE.md`). The table below is the original proposal.

Drawn from the database's "Must" (M) and "Yes" (Y) marks for each role's position. Role flavour decides the pick when there are more than 4 Musts.

**Super-Sub on defender sub roles.** It only boosts AA and Finishing (decision 1), and the database marks it as a "Choice" for attackers only. So it's **dropped** as a requirement for GK/defender/midfield sub roles and kept for attacking subs.

| Role | Today | Proposed | Why |
|---|---|---|---|
| GK / GK-Sub | — / Super-Sub | — / — | Distribution skills excluded by design; Super-Sub has no GK effect |
| CB | Interception, Blocker, Aerial Superiority | Interception, Blocker, Aerial Superiority, **Man Marking** | All CB Musts |
| CB-Sub | Super-Sub, Interception, Blocker, Fighting Spirit | Interception, Blocker, Aerial Superiority, Man Marking | Same as CB |
| LB/RB-Def (+Sub) | Interception, Track Back, Blocker (+Super-Sub) | Interception, Man Marking, **Sliding Tackle**, One-touch Pass | L/RB Musts; Track Back and Blocker are only "Can" |
| LMF/RMF-Def (+Sub) | Interception, Blocker, Aerial Superiority (+Super-Sub) | Interception, Blocker, Man Marking, Aerial Superiority | CB-style line role |
| LMF/RMF-Drib (+Sub) | DT, Sole Control, Flip Flap (+Super-Sub) | DT, One-touch Pass, Through Passing, Outside Curler | L/RMF Musts + DT (Y); Sole Control / Flip Flap unmarked |
| DMF / DMF-Def (+Sub) | Interception, Blocker, Man Marking (+Super-Sub) | Interception, Man Marking, Blocker, One-touch Pass | DMF Musts + Blocker (Y) for a screen |
| DMF-Pivot (+Sub) | Interception, Blocker, Man Marking / Aerial Superiority (+Super-Sub) | Interception, Man Marking, Blocker, Aerial Superiority | Pivot drops to CB |
| DMF-Launch (+Sub) | Interception, Through Passing, One-touch Pass (+Super-Sub) | Through Passing, One-touch Pass, **Weighted Pass**, Interception | DMF passing Musts |
| LB/RB-Off (+Sub) | Pinpoint Crossing, One-touch Pass (+Super-Sub) | One-touch Pass, Through Passing, Pinpoint Crossing, Outside Curler | L/RB attacking Musts |
| CMF (+Sub) | One-touch Pass, Through Passing, Interception (+Super-Sub) | One-touch Pass, Through Passing, Outside Curler, Interception | CMF Musts + Interception (Y) |
| AMF | One-touch Pass, Through Passing, DT | DT, One-touch Pass, Through Passing, **Long-range Shooting** | AMF Musts |
| AMF-Pass | One-touch Pass, Through Passing | One-touch Pass, Through Passing, Outside Curler, DT | Passing-led Musts |
| AMF-Drib | DT, Sole Control, Flip Flap | DT, **Marseille Turn**, First-time Shot, One-touch Pass | AMF Musts, dribble-led |
| AMF-Speed | First-time Shot, Through Passing | First-time Shot, Long-range Shooting, Through Passing, DT | Runner / finisher Musts |
| LWF/RWF-Cut | DT, Long Range Curler, Cut Behind & Turn | DT, Long Range Curler, First-time Shot, Long-range Shooting | WF Musts for a cut-inside shooter |
| LWF/RWF-Cross | Pinpoint Crossing, Outside Curler, One-touch Pass | Pinpoint Crossing, Outside Curler, One-touch Pass, DT | WF Musts for a crosser |
| SS | DT, One-touch Pass, Through Passing | DT, First-time Shot, One-touch Pass, Long-range Shooting | SS Musts |
| CF-Pace | First-time Shot, One-touch Pass, DT | First-time Shot, DT, Long-range Shooting, Acrobatic Finishing | CF Musts |
| CF-Trgt | Aerial Superiority, Heading, First-time Shot | First-time Shot, Heading, Aerial Superiority, Acrobatic Finishing | Aerial pivot (Bullet Header is Showtime, so not required) |
| CF-Drib | DT, Sole Control, First-time Shot | First-time Shot, DT, Long-range Shooting, Acrobatic Finishing | CF Musts; Sole Control unmarked |
| CF-Bal | DT, First-time Shot, Gamesmanship | First-time Shot, DT, Long-range Shooting, Acrobatic Finishing | Gamesmanship mainly helps **low**-balance players, the opposite of CF-Bal |
| Attacking subs (AMF*, WF*, SS, CF*) | Super-Sub + 2–3 | **Super-Sub** + the first 3 of the starter's list | Super-Sub is a "Choice" for attackers and now boosts AA/Finishing |

Not in the 12 but noted: **Gamesmanship relief** currently lowers physical_contact, while the database ties its value to *low balance*. Decide later whether it should become a balance cut or be removed.

Still undecided (kept as they were): Weighted Pass sharing the Through Passing low-pass cut, First-time Shot's Ball Control cut, Momentum Dribbling's speed cut, Aerial Fort's DA cut. Also open: a DA<70 flag for attackers, weak-foot accuracy, conditional relief for Fortress / Game-changing Pass.

## 8. Effect on rankings (snapshot diff)

From `RoleSnapshotTests` golden before vs after: 177 fixture cards × 56 roles, manager boost 3.

- **25% of builds changed** (2,498 of 9,912). Defender, DMF and GK roles barely moved (0–7 builds per role). Super-Sub no longer touches their floors, and they lost no relief that their cards were using.
- **Biggest shifts:** LWF/RWF-Cut and SS (+Subs). About 165 of 177 builds changed and After rose by about +3.4 on average. Speed 90 / Acceleration 91 / BC in A are reached sooner, which frees points for shooting.
- **New top 5 by Fit:**
  - Cut, SS and CF-Pace: other versions of the top dribbler move in.
  - Dribbler roles (CF-Drib, CF-Bal, AMF-Drib, L/RMF-Drib): short cards move in through the height bonus. Their top 10 overlaps the old one by only 1–3.
- **Large single-card swings (±12–13):** almost all are defenders played off-role at AMF/Cut. Their Dribbling vs Dexterity split flipped once BC left band S. This has no practical effect.
- **Tests:** 10 older tests now fail by design. They assert the removed rules: Sole Control, the triad, Interception, Super-Sub −3, Willpower→stamina, GK jumping, and the Pinpoint cut on crossers. Two others are side effects of the lower pace caps: CF-Pace stage at 88 acceleration, and AMF physical share. They need updating or deleting to match §7.
