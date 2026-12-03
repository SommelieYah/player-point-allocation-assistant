# Team playstyles: how they work, match-ups, and what they ask of each position

**Researched:** 2026-11-07 (eFootball 2027, v6.x). This is input for tuning roles per team playstyle. **Nothing is applied to the engine yet.**

## Sources (graded as in `SOURCES_LEDGER.md`)

| ID | Source | Grade | Notes |
|---|---|---|---|
| HUB-TS | [The Six Team Playstyles: Underlying Parameters Revealed](https://efhub.com/articles/261021_3-the-six-team-playstyles-underlying-parameters-revealed) (Amadeusz, eFHUB, 2026-10-21; first posted on r/Amadeusz) | C (data-mined) | Parameter table. Two parameters are uninterpreted. |
| CZ-TS | [Team Playstyles Decoded](https://efootball.cz/en/novinky/team-playstyles-decoded-the-hidden-parameters-behind-quick-counter-overload-co) (efootball.cz, 2026-10-20) | S, built on the same data | Same table, plus Overload's per-ball-position values and a reasoned match-up section |
| GM-TS | [v6.0.0 Team Playstyle Guide](https://gamemarket.gg/news/efootball/efootball-v6-0-0-team-playstyle-guide-every-option-explained) (checked on v6.1.0, 2026-11-06) | S | Descriptions and suited player types; no tests |
| EFE | [eFootball Explained myths](https://efootballexplained.com/myths/) (build 11.1.1) | C | Manager proficiency: up to +4% on 26 stats at 93+; −9.5% at 40; no change from 64 to 71 |

**There is no "style X beats style Y" table in the game.** The match-ups below are reasoned from the parameters (CZ-TS). Treat them as tendencies, not rules.

## The six styles (data-mined parameters)

| | Possession Game | Quick Counter | Long Ball Counter | Long Ball | Out Wide | Overload |
|---|---|---|---|---|---|---|
| Attack | Possession | Counter | Counter | Possession | Possession | Possession |
| Build-up | Short | Short | **Long** | **Long** | Short | Short |
| Attacking area | Wide | Centre | Centre | Centre | Wide | Wide (but compact) |
| Positioning | Flexible | Flexible | **Holds formation** | Flexible | Flexible | Flexible |
| Defending | Front-line pressure | Front-line pressure | All-out defence | All-out defence | Front-line pressure | Front-line pressure |
| Pressing (0–10) | 8 | **10** | 3 | 3 | 5 | 4 → 10 as the ball goes forward |
| Defensive line | 46 | **52.5 (highest)** | **12.2 (deepest)** | 12.2 | 36.25 | 33 → 52.5 as the ball goes forward |
| After winning the ball | 3 s | 5 s | 5 s | 3 s | 3 s | 3 s |
| Extra instructions | Tiki-Taka, Gegenpress, Hug the Touchline | Gegenpress | — | — | Hug the Touchline, crossing runs | Tiki-Taka, Gegenpress, Hug the Touchline, **horizontal compactness (half as wide)** |

Notes on each style:
- **Possession Game:** patient short passing with triangles in midfield. It's unforgiving without technical central players.
- **Quick Counter:** the hardest press and the highest line. It breaks vertically for 5 s after winning the ball. It leaves the most space behind its defence.
- **Long Ball Counter:** a deep, compact block that keeps its shape, then plays quick long balls into space; the forwards are set to receive. It is predictable but solid.
- **Long Ball:** defends exactly like Long Ball Counter, but attacks by keeping the ball with free movement and direct long passes to a target man, then chasing second balls.
- **Out Wide:** a medium press and line; it stretches play with wingers and full-backs and crosses or cuts inside.
- **Overload:** a narrow, compact Possession Game whose press and line rise as the ball moves up the pitch. It's the most balanced style and the most stamina-hungry.

## Match-ups (reasoned, CZ-TS)

```
Quick Counter (high press) ──beats──▶ short build-up (Possession Game, Out Wide, Overload)
Long Ball Counter ──beats──▶ Quick Counter   (long ball skips the press; deep block removes the space behind)
Possession Game / Out Wide ──beats──▶ Long Ball Counter / Long Ball   (press 3 = free time on the ball; crosses unpick deep blocks)
Possession Game / Out Wide ──beats──▶ Overload   (it's half as wide: the flanks are open)
Overload ──handles──▶ Long Ball Counter   (its line drops to 33 when the ball is deep, so balls over the top hurt less)
```

In short: a high press beats short build-up, a long ball beats a high press, and patient wide possession beats a deep block.

## What each style asks of each position

This mapping comes from the parameters above. Mechanics references are in `SOURCES_LEDGER.md`. Wording like "needs" is a recommendation, not a game rule.

| Position | Quick Counter | Long Ball Counter | Long Ball | Possession Game | Out Wide | Overload |
|---|---|---|---|---|---|---|
| **CB** | Pace to cover the 52.5 line (Speed / Accel), DA | Aerial + duels (Heading, PC, Jump), DA; pace matters less | Same as LBC | Pace (line 46) + Low Pass | DA, mid pace | Pace + Low Pass; tight spaces |
| **Full-back** | Recovery pace, stamina | Defensive full-back, stays home | Defensive | Attacking full-back, passing | **Attacking full-back, crossing (Lofted, Curl)** | Stamina, short passing |
| **DMF** | Ball-winner: DE, Aggression, Tackling, stamina | Screen + **long passer** (Lofted Pass) | Long passer, second balls (PC) | Pivot passer: Low Pass, BC, TP | Balanced | Ball-winner + short passing |
| **CMF / AMF** | Fast vertical passer / runner, stamina | Runner into space | Second-ball runner (PC, Accel) | **Technical: Low Pass, BC, TP, Dribbling** | Feeds the wings | Tight-space receiver: BC, TP, Balance |
| **Wingers** | Cut-inside pace (attacking area is centre) | Pace in behind | Little use | Wide technical | **Wide crossers (Pinpoint, Lofted, Curl) / Cut** | Dribblers on the overload side |
| **CF** | **CF-Pace** (Accel, Speed, Finishing) | **CF-Pace** in behind | **CF-Trgt** (Heading, PC, Jump, height) | Link-up CF (BC, Low Pass) | **Box CF / target** (Heading) | Link-up / dribbling CF |
| **Stamina** | Critical (press 10) | Low | Low | High (press 8) | Medium | **Critical** |

## Fit with the planner today

- The roles are position flavours (CF-Pace, CF-Trgt, DMF-Launch, LWF-Cross…) with **no link to the team playstyle**.
- Many styles already have a natural role: Long Ball → CF-Trgt, Out Wide → LWF/RWF-Cross + LB/RB-Off, Long Ball Counter → DMF-Launch + CF-Pace, Quick Counter → CF-Pace + Cut wingers.
- **Stamina** is never weighted in scoring, but it is a real need for Quick Counter and Overload.
- **Manager proficiency** (EFE) works as a percentage (+4% at 93+, −9.5% at 40), while the engine's manager boost is a flat +N on stats ≥ 83. This is a separate follow-up: `SOURCES_LEDGER.md` S11.

## Applied: Long Ball Counter tuning (owner decisions 2026-11-07)

The owner plays **Long Ball Counter** and reported three problems:
- lobbed headers over the defence;
- attackers receiving unmarked and dribbling past;
- the defence being passed around.

The owner chose to **edit the built-in roles directly**, not to add an overlay. Specs: `LongBallCounterRolesTests`.

| Role | New build |
|---|---|
| **CB, CB-Sub** | S: DA 95, Tackling 90 · **A: Heading 89, PC 85, Accel 90** · B: Speed 90, Aggression 85 · Jump is the first spare-point sink |
| **LB/RB-Def (+Sub)** | S: DA 90 (95 for subs), Tackling 90 · **A: Accel 90, Def Engagement 85** · B: PC 85, **Heading 89**, Speed 90 · **prefers Defensive Full-back cards** |
| **DMF-Launch (+Sub)** | **S: DA 90 + Lofted 88** (sub: DA 95 + Lofted 90) · A: Low Pass 85 · B: Accel 90, PC 85, **Ball Control 82** (clean first touch when Quick Counter presses the launcher) |
| **LWF/RWF-Inside (+Sub)**, new | Inside forward: dribbles in from the flank, keeps the ball, curls and shoots across goal from ~20 yards. S: Dribbling 90, Accel 90 · A: Finishing 90, Curl 85, TP 86 · B: BC 86, Balance 89, Speed 90. Requires Long Range Curler, Double Touch, Long-range Shooting, Phenomenal Finishing. Dribbler body fit; **prefers inverted cards**. Available in the First 23 ATT boxes (unticked by default). |
| **AMF/LWF/RWF/SS/CF-Touch (+Sub)**, new 2026-11-25 | First-touch speed builds: **S: Ball Control 95 + Acceleration 90** (CF-Touch also AA 90, Speed 90). Wingers/SS: A Speed 90, Dribbling 90. AMF: A Dribbling 90, B Speed 88 (**2026-11-26:** Speed → A 90; Speed is a leftover sink on every Touch role). CF-Touch: **A Finishing 90, Curl 85**, B Dribbling 88, PC 80. Weak-foot first touch scored (`ScoreWeakFootTouch`); no body-fit bonus. Available in the First 23 boxes (unticked by default). |

**Midfield and strikers (second pass, same day).** Sub roles keep their own S values.

| Role | Change |
|---|---|
| **CF-Pace (+Sub)** | S unchanged (AA 90, Finishing 90, Accel 90). **A: Speed 90, Ball Control 86** (first touch on long balls, was B 92), **Dribbling 85** (on-ball top speed = Speed + Dribbling) · **B: PC 80** (hold off a CB). **2026-11-25:** Speed moved **A → S** (a runner in behind lives on top speed) and the pace-frame body-fit bonus removed (`BodyFitProfile` None). |
| **CF-Trgt (+Sub)** | **A: AA 90, Finishing 90, Ball Control 86** (control and lay off long balls, was B 92) · **B: Balance 85** (hold up under challenge) |
| **DMF-Pivot (+Sub)**, sitting screen | **+ A: Def Engagement 85** (shadow and cut lanes sooner) · **prefers Anchor Man** |
| **DMF-Def (+Sub)**, ball-winner | **+ A: Def Engagement 85, Aggression 85** (longer lunge reach) · **prefers The Destroyer** |
| **AMF-Speed (+Sub)**, runner into space | **+ B: PC 80** (second balls after long passes) |

**Goalkeeper (same day).** For **GK and GK-Sub**, **GK Reach 90 moved from A to S**, joining Awareness 95 and Reflexes 90. The owner reported long-range curlers going in past a diving keeper.
- GK Reach sets the diving-save range (about 20% further at 99 than at 40; eF2027 code read).
- Reflexes blend with Reach only from 8 to 20 m.
- Jump doesn't help normal saves (Skye database).

**CF-Drib: slalom dribbler (2026-11-08).** The owner wants strikers who dribble through a defence. Applies to CF-Drib and CF-Drib-Sub.

Floors:
- **S:** Dribbling 90, Tight Possession 90, Acceleration 90. Acceleration sets speed pick-up *with* the ball.
- **A:** Finishing 90, Balance 89 (ride challenges), Speed 90 (top speed with the ball = Speed + Dribbling), Ball Control 86.
- **B:** PC 85, Att Awareness 90, Curl 80.

Required skills:
- **CF-Drib:** Double Touch, **Sole Control** (faster basic cut; Dribbling counted 20 higher for it, eF2027 code read), First-time Shot, Long Range Curler.
- **CF-Drib-Sub:** Super-Sub + the first three.

CF-Bal stays the strong "ride the tackle" striker.

**Drib roles: keep the ball and their feet (2026-11-26).** The owner wants wingers with a great first touch who
dribble without being jostled off the ball. New **LWF-Drib, RWF-Drib (+Sub)**; **LMF/RMF-Drib, AMF-Drib and
CF-Drib (+Sub)** reworked to the same pattern (supersedes the CF-Drib floors above):
- **S:** Ball Control 95, Dribbling 90, Tight Possession 90 (one Dribbling level moves all three).
- **A:** Balance 90, Acceleration 90 (both Dexterity); CF-Drib also Finishing 90.
- **B:** Speed 88 + the role's extras (wingers Finishing/Curl 85; wide mids passing; AMF awareness/pass; CF Awareness 90, Curl 80).
- **Physical Contact scored, not trained** (`RatedStats`): A weight, point for point, never bought; dropped as a leftover sink.
  Sample-squad test: a strong-dribbler draft that trained PC spent 40% of its points on Aerial to lift PC 70 → 77 and cost
  ~8 Speed. The old Drib targets (BC 86 "first-touch unlock", Balance 89, PC 89 "contact floor") rested on rejected
  threshold claims (SOURCES_LEDGER S3, S6, PASTE).
- Weak-foot first touch scored; Dribbler body fit kept. LWF/RWF-Drib require Double Touch, Marseille Turn, Long Range Curler,
  First-time Shot (subs: Super-Sub + the first three). Available in the First 23 ATT boxes (unticked by default).

**Passing roles for Long Ball Counter (v1.0.13, 2026-11-29).** The owner keeps Long Ball Counter and wants everyone
except the defence (GK to DMF) and the CF/SS to pass well and get into space to receive. When the ball is won the team
counters for 5 s with quick long balls, so midfielders must already be moving and play the first pass forward; wingers
must be running, get there fast, take the long ball cleanly and combine.
- **AMF-Pass (reworked), CMF-Pass, LMF-Pass, RMF-Pass (new, + Subs):** S Low Pass 90 + Offensive Awareness 90 · A Lofted
  Pass 88, Acceleration 90, Ball Control 85 · B Tight Possession 85 (AMF/CMF) or Speed 85 (wide). Required: Visionary Pass,
  Through Passing, One-touch Pass. CMF (box-to-box) and LMF/RMF-Def/-Drib are unchanged.
- **LWF-Pass, RWF-Pass (new, + Subs), receiver first (option M):** S Offensive Awareness 90 + Acceleration 90 · A Low Pass
  88, Ball Control 85 · B Lofted Pass 85, Speed 88. Required: One-touch Pass, Through Passing. On the owner's squad:
  Offensive Awareness 90 on 49 of 53 LWF cards, Ball Control 85 on 41, Low Pass ~83 on average (option A, passing first,
  reached Low Pass 90 on only 15 and Ball Control 85 on 29).
- Weak-foot passing scored (Low Pass only, half the loss); no Through Passing relief on Low Pass (no role has it since 2026-11-29);
  no body-fit bonus. All start unticked in the First 23 editor.

**Drib roles retuned (v1.0.11, 2026-11-26).** After a source review (SOURCES_LEDGER S6, S17, S18, K23):
- **Balance 90 → 89:** 89 is a real recovery step (75/83/89/95); 90 is not a step in any mechanic.
- **Ball Control: S 95 → A 88.** It sets the first touch and feints, not ordinary dribbling; 85 trained unlocks every special
  first touch. On the owner's squad this freed about 3 late Dribbling levels: +4–6 cards reach Acceleration 90, +2–4 reach
  Balance 89, average Speed +1–3, Dribbling/Tight Possession 90 unchanged.
- **Sole Control** off LWF/RWF-Drib again (Amadeusz measured no effect; it stays on CF-Drib per the 2026-11-08 decision).

**First 23 pace rule (selection only, never allocation).** For CF-Pace, LWF/RWF-Cut and now **LWF/RWF-Inside**: among cards within 3 Fit of the best, the fastest takes the sub seat and the next fastest starts. Since 2026-11-25 this is the default **bench rule** ("Fast subs") in the First 23 editor, editable per profile, and it compares in-match trained Speed + Acceleration rather than the card's base stats.

New role data fields, editable in the role editor:
- `PreferredPlaystyles`: +2 Fit when the card's primary or defensive playing style matches.
- `PreferInvertedFoot`: since 2026-11-21, a card on its natural side (a right-footer on the right) loses half its weak-foot kick penalty from its scored Finishing and Curl, by its Weak Foot Accuracy (`Docs/PROGRESSION_RULES_REFERENCE.md` §8). Inverted cards lose nothing. This replaced a flat +2 Fit bonus for inverted cards.

`PreferredPlaystyles` is added to the body Fit bonus, which Curve scoring halves (so +1).

**Fixture effect:** CB, LB-Def and DMF-Launch top lists barely move, because the best defenders are good at everything. The change is in **where points are spent**: aerial, PC and acceleration now come before top speed. Inside forward leaders are inverted cards (a right-footer on the left, a left-footer on the right).

**Suggested Long Ball Counter XI for the First 23 boxes:**
- **DEF 6** (DMF 2, wing 2): 2 CB, LB-Def, RB-Def, DMF-Pivot, DMF-Launch.
- **MID 1:** AMF-Speed.
- **ATT 3** (wing 2): CF-Pace, plus LWF/RWF-Inside or Cut.

## Options for tuning roles by team playstyle (other styles, later)

1. **A team playstyle setting** on the First 23 profile, or a global one. It applies data-driven weight multipliers (and optional floor tweaks) per role, for example Quick Counter → CB speed/accel ×1.3 and stamina weighted. This is the same mechanism as the existing player-playstyle weights, kept in a JSON table.
2. **Role variants per style**, for example CB-HighLine and CB-DeepBlock. They're more explicit, but the role count multiplies.
3. **Retune each role by hand in the role editor** for the one style you play. Simplest, but it doesn't adapt if you switch styles.
