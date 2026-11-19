# Game-knowledge sources ledger

**Started:** 2026-11-06. **Purpose:** record the evidence behind every number the engine uses (floors, skill relief, body fit, scoring curves), so changes rest on graded sources and not on whoever wrote most confidently.

## Rules

- **The current game is eFootball 2027.** Season update v6.0.0 went out in August 2026. eFootball Explained checked its figures against build 11.1.1 in October 2026. Evidence from an older version is marked as such; it loses to equal-grade evidence from the current version.
- **Grades** (strongest first):
  - **O:** official Konami (patch notes, in-game text).
  - **C:** code-read: decompiled or data-mined values for the current version.
  - **T:** in-game test with the method shown (side-by-side footage, measurements).
  - **S:** secondary write-up that gives no source.
  - **A:** assertion only (no source, no method).
- **Adoption rule:**
  - A claim may change engine data only if it is graded **O**, or graded **C/T** with a second agreeing **C/T** source.
  - Anything else is logged as *reviewed, not adopted*.
  - Where sources disagree and version doesn't settle it, the claim is **open** until an in-game check.
- **Caveat on C sources:** eFHUB's skill article analysed an unofficial ("cracked") package with no in-match testing. eFootball Explained doesn't publish its method, but its numbers match eFHUB's closely. Both may come from the same decompile work, so treat them as **1.5 sources, not 2**: strong, but confirm high-impact items in-game.

## Applied (2026-11-06)

The clear items are in the engine and role data:
- **K1:** Super-sub → every floor −1.
- **S2:** every acceleration floor above 90 → 90 (26 floors).
- **Relief removed:** K4 Gamesmanship, K15 First-time Shot, K16 Weighted Pass, K18 Low Lofted Pass, K10 Phenomenal Pass, K21 Aerial Superiority, and the K9 Phenomenal Finishing balance cut.
- **Saved role files:** retired rule IDs still load (`SkillRuleCatalog.Retired`).
- **Snapshot:** 28% of builds changed, but the top 10 per role stayed 8–10 the same in almost every role.

Still to decide: K5–K8, K12–K14, K17, K19, S5, S8, S11, S13.

## Sources

| ID | Source | Version / date | Grade | Notes |
|---|---|---|---|---|
| SKY | [Skye's eFootball Encyclopedia](https://www.ideasfromnelson.org/efootball/) (u/6kye), tests by Zhuhai Amadeusz | eF2026, last updated 2026-05-08 | T | Our previous "tested database". **One version behind.** |
| AMA-ACC | [Acceleration Thresholds, Decoded!](https://efhub.com/articles/261017_4-acceleration-thresholds-decoded) (Amadeusz, eFHUB) | eF2027, 2026-10-17 | C | Decompiled acceleration model |
| AMA-DRB | [Dribbling Has Been Heavily Nerfed](https://efhub.com/articles/260904_1-dribbling-has-been-heavily-nerfed) (Amadeusz, eFHUB) | eF2027 vs eF2026, 2026-09-04 | T + O | Side-by-side engine footage; quotes the official patch note |
| HUB-SK | [Skill Mechanics Cracked](https://efhub.com/articles/261017_3-17-october-2026-efootball-s-skill-mechanics-cracked-the-complete-guide) (wyzzzzzzz, presented by Amadeusz, eFHUB) | unnamed build, 2026-10-17 | C | Static analysis plus instruction emulation; no match tests; unofficial package |
| EFE | eFootball Explained: [stats](https://efootballexplained.com/stats/), [skills](https://efootballexplained.com/skills/), [myths](https://efootballexplained.com/myths/) | build 11.1.1, 2026-10 | C (method unstated) | Detailed per-mechanic numbers; agrees with HUB-SK |
| KON | [Konami version info](https://www.konami.com/efootball/en/page/2024/versioninfo_v3-20) (e.g. v3.20) | per patch | O | Mostly qualitative |
| EFB | eFootBase [stats](https://efootbase.com/feed/analysis/efootball-stats-explained-ball-control-dribbling-tight-vphaof2ylqv7gywmp2ledalf) and [wiki](https://efootbase.com/wiki/skills) | 2026-10 | S | Blocked to automated fetch (403); only search snippets read |
| PASTE | Owner-supplied pastes ("hidden thresholds", 3 parts) | undated | A | Internally inconsistent; see bottom |

## Stats and thresholds

| # | Claim | Evidence | Verdict | Engine impact |
|---|---|---|---|---|
| S1 | Speed, Acceleration, Dribbling, Tight Possession, Finishing, Low/Lofted Pass and Heading share one curve: little below 60, full value 60–89, **about 40% per point from 90** | EFE (C); AMA-ACC "thresholds 90 and 60" (C); SKY "speed gains above 90 are 2.4× smaller" (T, eF26) | **Adopt** | Basis for a principled scoring curve. Floors on these stats sit naturally at 90 |
| S2 | Acceleration breakpoint is **90**; the 88 threshold is gone in eF2027 | AMA-ACC (C, eF27); EFE (C) | **Adopt**; supersedes SKY 88/91 | Pace roles: acceleration 91 → **90** |
| S3 | Ball Control has no breakpoint (clean control rises to ~60 km/h; sombrero clean at 89+) | EFE (C); SKY "BC 91/92 misinformation" (T) | **Adopt** (already agreed) | BC floors are design choices, not breakpoints |
| S4 | Tight Possession has no threshold (touch timing; slow-dribble gap below 20 km/h) | EFE (C); SKY "TP 86 out of date" (T) | **Adopt** (already agreed) | Same |
| S5 | Physical Contact is a head-to-head comparison; **90 avoids the heavy reaction even against a 99** | EFE (C) | Single C source; **open** | Possible PC target of 90 for duel roles (CB, CF-Trgt, CF-Bal) |
| S6 | Balance only affects stagger duration and riding challenges; it doesn't affect shooting, passing or turning | EFE (C); SKY: no thresholds | **Adopt** | CF-Bal's balance 95 in S *and* A is a design choice; worth revisiting |
| S7 | Offensive Awareness only drives team-AI runs | EFE (C); SKY: AA 90 max for the AI-run bonus (T) | **Adopt** | AA 90 floors are fine |
| S8 | Defensive Awareness timing step at **65** (EFE) vs **70** (SKY, eF26) | Conflict | **Open**: in-game check | Only matters for a planned "low-DA attacker" flag |
| S9 | Heading on the 60/90 curve (EFE) vs an 89 animation unlock (SKY) | Compatible | Keep 89–90 | None |
| S10 | Kicking Power is linear (~0.3 km/h per point), Jump is linear (~0.74 cm of header height per point), Stamina is only tank size | EFE (C); SKY (T) | **Adopt** | None (already no floors) |
| S11 | Manager proficiency: up to **+4%** on 26 stats (80 → 83 at 93+); boosters are added after the 99 cap, unscaled | EFE (C) | Single C; **open** | Check whether `ManagerBoost` (flat) should become a percentage |
| S12 | eF2027 dribbling nerf: 95 Dribbling + 100 Speed now ≈ 90/90 in eF2026; touches 48/60 → 53/60 s | AMA-DRB (T + O) | **Adopt** | Dribbler roles: dribbling/speed still matter; no floor change implied |
| S13 | Players 165 cm or shorter get slightly quicker touches and feints (≤ ~5% vs 195 cm) | EFE (C) | Single C; **open** | Dribbler Fit bonus (+3 at ≤173) may overstate this |
| S14 | Acceleration sets speed pick-up **with** the ball; top on-ball speed = Speed + Dribbling | EFE (C); EFB (S) | **Adopt** | Refutes the paste's "leg length decides on-ball acceleration" |
| S15 | Weak Foot Accuracy = points lost on weak-foot kicks; curling against the natural direction costs 5; Blitz Curler's weak-foot bonus only at top level | EFE (C); KON v3.20 (O, Blitz) | Partly **adopt** | Weak-foot penalty for inverted roles: still a follow-up |

## Skills

Effects as read from the eF2027 code. **Key change from eF2026:** almost every skill now gives **flat, situational** points (+5/+6 in one situation), or only an animation, rather than a permanent percentage.

| # | Skill | eF2027 effect (HUB-SK / EFE) | Engine today | Verdict |
|---|---|---|---|---|
| K1 | **Super-sub** | **+1 to 25 stats** (all except Stamina etc.) for the rest of the match, if he comes on at half-time or later | AA and Finishing ×1.05 (from SKY eF26 "+5% AA/Fin") | **Adopt eF27 (C×1.5)**: all floors −1. **Confirm in-game** (sub's stats in the pause menu) |
| K2 | Willpower | +1 Finishing and +1 KP per shot, up to +8 | Finishing −3, min 80 | Matches; keep |
| K3 | Attacking Surge | +3 Speed and +3 Acceleration **off the ball** in the opponent half | No relief | Off-ball only; keep no relief (judgement) |
| K4 | **Gamesmanship** | Trip distance 11 cm instead of 7; **no stat change** | Physical Contact −4 | **Remove relief** (resolves the open item) |
| K5 | Fortress | +6 DA, Tackling, Aggression, Def Engagement while leading, 2nd half | DA/Tackling −4, min 88 | Conditional; **decide** (scale by time active) |
| K6 | Game-changing Pass | +6 Low and Lofted Pass while level or behind, 2nd half | −6 low/lofted, min 82 | Conditional; **decide** |
| K7 | Momentum Dribbling | +6 Dribbling, TP, Speed, Accel with the ball 18 m+ into the opponent half | Dribbling −4, Speed −3 | Zone-limited; **decide** (keep, or add TP/Accel) |
| K8 | **Aerial Fort** | +4 Physical Contact and +4 Jump on high balls in his own box | Heading −3, DA −3 | **Wrong attributes**: change to PC (and Jump) or remove |
| K9 | **Phenomenal Finishing** | Finishing +7 on awkward-position shots only | Balance −4; finishing pull to ≤85 | **Balance part wrong**; finishing is situational. Remove or reduce |
| K10 | **Phenomenal Pass** | +6 passing on awkward-body passes only | Balance −3 | **Wrong attribute**: remove |
| K11 | Fighting Spirit | No stats; 20% less accuracy loss under pressure; CPU works harder when tired | None (removed) | Consistent |
| K12 | **Through Passing** | Through balls aim as if passing were **+5** | Low pass pull to ≤82 (from eF26 "×1.2 → 99") | The ×1.2 rationale is gone; relief should be **≤5** and situational. **Decide** |
| K13 | **Pinpoint Crossing** | +5 Lofted Pass (aim) and +5 Curl (bend) | Non-crossers −4; crossers keep 90 (from eF26 "×1.1 → 99") | 90 + 5 = 95, not 99; the floor's rationale changes. **Decide** |
| K14 | Long-range Shooting | Finishing +5 on instep shots from outside the box | Finishing pull to ≤85 | Situational; **decide** |
| K15 | **First-time Shot** | Fast incoming ball counts 10% less in penalties; **no Finishing bonus** | Finishing −5, BC −3 | **Remove relief** (resolves the open item) |
| K16 | **Weighted Pass** | Heavy-backspin kick on 45 m+ forward passes; **no accuracy bonus** | Shares Through Passing's low-pass cut | **Remove relief** (resolves the open item) |
| K17 | **Edged Crossing** | Unlocks a cross motion; smaller errors on 12–32 m slow-ball crosses | Lofted pull to ≤85, curl −3 | Motion, not stats: **remove** or keep a small cut |
| K18 | **Low Lofted Pass** | Flatter trajectory on 30 m+ lofted passes; no stat | Lofted pull to ≤82 | **Remove relief** |
| K19 | **Outside Curler** | Outside-foot animations; more sidespin kept | Curl −3, min 78 | Mostly motion: **remove** or keep |
| K20 | Blocker / Man Marking / Interception | DA +5 for blocks / DA +5 in CPU marking / Def Engagement +5 in some decisions | None (removed or never fires) | Consistent |
| K21 | Aerial Superiority | +5 on his side of the PC comparison in aerial duels; **no higher jump** | Jumping −3 (never fires) | Rule targets the wrong attribute: remove |
| K22 | Acrobatic Finishing, Double Touch, Sole Control, Acceleration Burst, Bullet Header, Blitz Curler | Animation / motion only, or situational aim | No relief | Consistent with last round's removals |

## Reviewed, not adopted (PASTE)

The three owner-supplied "hidden thresholds" pastes contradict each other:
- DA lunging block at 92–93, 93–95 or 93+.
- PC shoulder-charge at 85, 88–90 or 90+.
- BC gate at 90 or 92.

They also contradict the C sources on BC 92, TP 86/91, PC 75, balance 90/97 and OA 90/95/99. The leg-length claim is refuted (S14). Their aerial reach formula (height + 54 + (Jump − 40) × 0.6) isn't in any C/T source; EFE gives ~0.74 cm per Jump point instead. **None adopted.**

## Open: in-game checks worth doing

1. **Super-sub (K1):** bring a Super-sub on at half-time and compare his stats in the pause menu with a non-skill sub. This settles +1 to all vs +5% AA/Finishing.
2. **DA 65 vs 70 (S8):** only if the low-DA attacker flag goes ahead.
3. **Pinpoint Crossing (K13):** in a match, check whether a crosser's displayed Lofted Pass changes. If it doesn't, the bonus is aim-only.
