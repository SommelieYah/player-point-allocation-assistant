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

## Review 2026-11-29: owner-captured posts

About 30 r/Amadeusz and r/eFootball tests, the WeChat Balance original, the full eFootBase stats article and seven eF2027 posts were graded (sources R-AMA, R-EF, AMA-DD, AMA-CB; EFB and WYZ-BAL updated). Almost every test is eF2026 or older, so none changes engine data on its own; the eF2027 code entries stand. Updates: S1, S2, S3, S8, S9, S10, S15, S17, S18, S19; new S22, S23, K27–K29, P1 and the expert CB comparison.

**Applied 2026-11-29 (v1.0.15, owner approved all four):**
1. **K8 Aerial Fort:** Heading −3 / DA −3 relief removed; rule ID `AerialFort` retired.
2. **K14 Long-range Shooting:** finishing pull to ≤85 → flat −3 (min 75). Long Range Curler no longer triggers it (K28: speed, not Finishing).
3. **K19 Outside Curler:** Curl −3 removed.
4. **K12 Through Passing:** no Low Pass relief in any role; the passing-role opt-out `ThroughPassingPasser` retired.

## Sources

| ID | Source | Version / date | Grade | Notes |
|---|---|---|---|---|
| SKY | [Skye's eFootball Encyclopedia](https://www.ideasfromnelson.org/efootball/) (u/6kye), tests by Zhuhai Amadeusz | eF2026, last updated 2026-05-08 | T | Our previous "tested database". **One version behind.** |
| AMA-ACC | [Acceleration Thresholds, Decoded!](https://efhub.com/articles/261017_4-acceleration-thresholds-decoded) (Amadeusz, eFHUB) | eF2027, 2026-10-17 | C | Decompiled acceleration model |
| AMA-DRB | [Dribbling Has Been Heavily Nerfed](https://efhub.com/articles/260904_1-dribbling-has-been-heavily-nerfed) (Amadeusz, eFHUB) | eF2027 vs eF2026, 2026-09-04 | T + O | Side-by-side engine footage; quotes the official patch note |
| HUB-SK | [Skill Mechanics Cracked](https://efhub.com/articles/261017_3-17-october-2026-efootball-s-skill-mechanics-cracked-the-complete-guide) (wyzzzzzzz, presented by Amadeusz, eFHUB) | unnamed build, 2026-10-17 | C | Static analysis plus instruction emulation; no match tests; unofficial package |
| EFE | eFootball Explained: [stats](https://efootballexplained.com/stats/), [skills](https://efootballexplained.com/skills/), [myths](https://efootballexplained.com/myths/) | build 11.1.1, 2026-10 | C (method unstated) | Detailed per-mechanic numbers; agrees with HUB-SK |
| KON | [Konami version info](https://www.konami.com/efootball/en/page/v6/versioninfo_v6-10) (v6.0.0, v6.1.0; older: e.g. [v3.20](https://www.konami.com/efootball/en/page/2024/versioninfo_v3-20)) | per patch | O | Mostly qualitative |
| EFB | eFootBase [stats](https://efootbase.com/feed/analysis/efootball-stats-explained-ball-control-dribbling-tight-vphaof2ylqv7gywmp2ledalf) and [wiki](https://efootbase.com/wiki/skills) | 2026-10 | S | Full text read 2026-11-29. No source given; reads as a paraphrase of EFE (same numbers), so it adds no independent weight |
| WYZ-BAL | [An Investigation into the Balance Stat](https://mp.weixin.qq.com/s/fn5y-qhkgISzEKZjTfe3lw) (wyzzzzzzz; English on r/Amadeusz, owner-supplied 2026-11-26) | eF2027, 2026-10-19 | C | Same author as HUB-SK; likely the same decompile as EFE (counts with EFE as 1.5 sources). The original was read 2026-11-29: it states some of S17's numbers, not all (see S17) |
| WYZ-PC | [An Analysis of the Physical Contact Mechanic](https://mp.weixin.qq.com/s/Z6gCqM9NE71ylF76DZ6vkg) (wyzzzzzzz; English on r/Amadeusz, owner-supplied 2026-11-26) | eF2027, ~2026-10 | C | As WYZ-BAL |
| AMA-MF | [Magnetic Feet test](https://mp.weixin.qq.com/s/mQMCoz-DL0rRdd068Az39Q) (Amadeusz; English on r/Amadeusz, owner-supplied 2026-11-26) | eF2026, ~2026-01 | T | Frame-timed in-game tests (5-stepover method, turn tests) |
| AMA-QA | [Amadeusz Q&A](https://mp.weixin.qq.com/s/GNH_z5DLE1YAfQKZXg6hoA) (r/Amadeusz, owner-supplied 2026-11-26) | eF2026, ~2026-04 | T / opinion | Body-model attributes, Sole Control, thresholds (acceleration 88/91 since superseded by S2) |
| R-AMA | r/Amadeusz: English translations of Zhuhai Amadeusz's WeChat tests (u/Mehrubon, u/santareus, u/V3n0mix, u/6kye); about 30 posts read 2026-11-29 | 2025-08 to 2026-11; **all tests eF2026 or older** except the eF2027 items below | T / S / A per post | Frame timing, edited-stat comparisons, penalty-circle size as a stat probe. Several probes use the old acceleration-88 animation step, which S2 says is gone in eF2027 |
| R-EF | r/eFootball summaries of the same channel's tests (u/Voidrive, u/santareus) | eF2025 (v4.x) | T (old) | Large-sample shot and cross tests; superseded where eF2027 code differs |
| AMA-DD | ['Deep Defender' playstyle analysis](https://www.reddit.com/r/Amadeusz/comments/1y63nrj/deep_defender_playstyle_analysis_mechanic/) (u/V3n0mix) | eF2027, 2026-11-26 | C (method unstated; exact AI parameters) | Single source; see P1 |
| AMA-CB | [Top 10 centre-backs: builds for a 90-rated manager](https://www.reddit.com/r/Amadeusz/comments/1y4evv9/top_10_centerbacks_updated_builds_for_90_rated/) (u/V3n0mix) | eF2027, 2026-11-24 | A | 14 opinion builds with end values; comparison only, see "Expert CB builds" |
| PASTE | Owner-supplied pastes ("hidden thresholds", 3 parts) | undated | A | Internally inconsistent; see bottom |

## Stats and thresholds

| # | Claim | Evidence | Verdict | Engine impact |
|---|---|---|---|---|
| S1 | Speed, Acceleration, Dribbling, Tight Possession, Finishing, Low/Lofted Pass and Heading share one curve: little below 60, full value 60–89, **about 40% per point from 90** | EFE (C); AMA-ACC "thresholds 90 and 60" (C); SKY "speed gains above 90 are 2.4× smaller" (T, eF26). R-AMA speed-curve test (T, eF26, 2025-08): run speed flat at 27 km/h below Speed 60, 80–90 slope 2.4× the 90–100 slope | **Adopt** | Basis for a principled scoring curve. Floors on these stats sit naturally at 90 |
| S2 | Acceleration breakpoint is **90**; the 88 threshold is gone in eF2027 | AMA-ACC (C, eF27); EFE (C). R-AMA "stride frequency 88" (T, eF26, 2026-02) is the old 88 | **Adopt**; supersedes SKY 88/91 | Pace roles: acceleration 91 → **90**. 2026-11-29 (v1.0.16): the 19 defensive and midfield roles still at the old **88** raised to **90**; every acceleration target is now 90 (`GameKnowledgeRulesTests`) |
| S3 | Ball Control has no breakpoint (clean control rises to ~60 km/h; sombrero clean at 89+) | EFE (C); SKY "BC 91/92 misinformation" (T). R-AMA (T, eF26, edited player data): BC 99 vs 40 makes no difference to low-speed turns; Tight Possession does | **Adopt** (already agreed) | BC floors are design choices, not breakpoints |
| S4 | Tight Possession has no threshold (touch timing; slow-dribble gap below 20 km/h) | EFE (C); SKY "TP 86 out of date" (T) | **Adopt** (already agreed) | Same |
| S5 | Physical Contact is a head-to-head comparison; **90 avoids the heavy reaction even against a 99** | EFE (C) | Single C source; **open** | Possible PC target of 90 for duel roles (CB, CF-Trgt, CF-Bal). 2026-11-26: the head-to-head part is why the Drib roles score PC as the card brings it (`RatedStats`, no target) instead of training it; the 90 figure is still not used. WYZ-PC (C): **linear, no thresholds**; own-value effects (shielding animation ×1.0 at 80 → ×1.095 at 99, larger shielding turns per step, tighter trip check) and gap effects (push correction capped at 30, stumble timing while shielding, no kick-speed penalty at +20). Supports point-for-point scoring |
| S6 | Balance only affects stagger duration and riding challenges; it doesn't affect shooting, passing or turning | EFE (C); SKY: no thresholds | **Adopt** | CF-Bal's balance 95 in S *and* A is a design choice; worth revisiting. 2026-11-26: Drib roles briefly Balance 90, then **89** in v1.0.11 after S17 |
| S7 | Offensive Awareness only drives team-AI runs | EFE (C); SKY: AA 90 max for the AI-run bonus (T) | **Adopt** | AA 90 floors are fine |
| S8 | Defensive Awareness: **two separate mechanisms.** (a) Block timing: from **65** one block test passes 0.11 s after the kick instead of 0.15 s (EFE, C). (b) Marking acceleration: the current presser and players on certain marking tasks accelerate on the **average of Acceleration and DA** (EFE, C), with no step. SKY's **70** came from an eF2026 test (R-AMA, 2026-02) whose own channel revised it to **90** in 2026-05 (still eF2026) | (a) EFE (C). (b) EFE (C, eF27) vs R-AMA (T, eF26) | (a) **Adopt** as fact. (b) The 70 is retracted; eF2027 C shows a linear blend. **Open** only if a role ever sets a DA target for this | Low-DA attacker flag: a linear blend, not a step. No change |
| S9 | Heading on the 60/90 curve (EFE) vs an 89 animation unlock (SKY). EFE also has a card-value **86** step: on sharp-angle headed shots the game tries a different animation first (same top speed) | Compatible. R-AMA (T, eF26, 2026-04): at 89+ a fast arched-back header can trigger, never below; the Heading and Bullet Header skills don't change it | Keep 89–90 | None |
| S10 | Kicking Power is linear (~0.3 km/h per point), Jump is linear (~0.74 cm of header height per point), Stamina is only tank size. Below **70%** stamina left, Speed and Acceleration shrink to ×0.90 and nine other stats to ×0.80 at 10% left (card value only; booster points untouched) | EFE (C); SKY (T). R-AMA's "debuff below 50%" and "6.5% tank nerf" (T, eF26 v5.4.0) are older | **Adopt** | None (already no floors) |
| S11 | Manager proficiency: up to **+4%** on 26 stats (80 → 83 at 93+); boosters are added after the 99 cap, unscaled | EFE (C) | Single C; **open** | Check whether `ManagerBoost` (flat) should become a percentage |
| S12 | eF2027 dribbling nerf: 95 Dribbling + 100 Speed now ≈ 90/90 in eF2026; touches 48/60 → 53/60 s | AMA-DRB (T + O) | **Adopt** | Dribbler roles: dribbling/speed still matter; no floor change implied |
| S13 | Players 165 cm or shorter get slightly quicker touches and feints (≤ ~5% vs 195 cm) | EFE (C) | Single C; **open** | Dribbler Fit bonus (+3 at ≤173) may overstate this |
| S14 | Acceleration sets speed pick-up **with** the ball; top on-ball speed = Speed + Dribbling | EFE (C); EFB (S) | **Adopt** | Refutes the paste's "leg length decides on-ball acceleration". 2026-11-25: CF-Pace (+Sub) dropped the leg-length/CoG pace-frame Fit bonus on this basis; other pace-attacker roles still use it (open) |
| S15 | Weak Foot Accuracy = points lost on weak-foot kicks; curling against the natural direction costs 5; Blitz Curler's weak-foot bonus only at top level | EFE (C); KON v3.20 (O, Blitz). Not adopted: a percentage table (10/15/20/30% of Finishing; R-AMA, S, eF26), which conflicts with EFE's flat points | Partly **adopt** | **Adopted 2026-11-21** for roles that prefer inverted cards: EFE per-level losses (most shots 15/11/7/3, curl 24/17/10/3) at a judged 50% weak-foot share, off scored Finishing/Curl (`ProgressionEngine.WeakFootPenalty`). Single C source; the share is a judgement |
| S17 | **Balance steps 75/83/89/95** (then 100/110/120) in how soon a player regains direction control after a stumble (0.037 s each); stumble playback speed smooth to 99; shielding transitions at 41/67/94; standing-tackle evasion stops improving at 82; slide-from-behind jump needs Balance + Dribbling > 150; jostle posture at 112.5° (Balance 80) → 56.25° (99), 90° at 88 | EFE (C). WYZ-BAL (C) states 83/89/95/100, shielding 67/94, 82, Balance + Dribbling > 150 and 112.5° → 56.25°; the **75** step, 110/120, 0.037 s per step, the 41 transition and 90° at 88 are **EFE only** | **Adopt** (1.5 sources for the WYZ-BAL items; 89 is in both) | 2026-11-26 (v1.0.11): Drib roles Balance **89**. 94/95 is the next tier |
| S19 | **Offensive Awareness** only drives computer-controlled teammates (no effect on passing, shooting, dribbling or the controlled player): run wait 27 ticks at 40, 8 at 80, **4 at 90**, 0 from 97 (1 tick = 0.037 s); a second run type has no wait from 93; quicker switch to attack and restart head start | EFE (C, 11.1.1); AMA-QA: below 90 AI runs incl. one-twos are penalised (T, eF26). R-AMA OA paper (T, eF26, 2025-08): OA works only on uncontrolled off-ball start-ups, weighs about 1:1 with Acceleration, last step at 90 | **Adopt** 90 | 2026-11-29: Pass roles OA 90 (S for all); higher still counts in the score |
| S20 | **Low / Lofted Pass:** error falls fastest 60–90 (hard 70 km/h ground pass: 1.08° at 80, 0.68° at 90, 0.59° at 99; 80 km/h long ball 2.31° / 1.50° / 1.31°); card 85 unlocks special pass motions (60°–157° passes; long ball for Lofted); assisted-pass speed ×0.98 at 90 | EFE (C); consistent with S1 curve | **Adopt** | 2026-11-29: Pass roles Low Pass 90 (midfield S) / 88 (wingers A); Lofted 88 / 85 |
| S21 | **Weak-foot passes** count the passing stat 15 / 11 / 7 / 3 lower (WFA Low…Very High); Weak Foot Usage only sets how often the weak foot is allowed for crosses and lofted kicks (0/33/67/100%) | EFE (C); same table as S15 | **Adopt for judgement scoring** | 2026-11-29: `ScoreWeakFootPass` takes half the loss off scored Low Pass (Lofted left out: Usage already limits it). On the owner's squad it reorders close calls in each Pass role's top 5 (≤1.5 points) |
| S18 | Ball Control drives the first touch and feints, **not ordinary dribbling** (top speed, touch timing and dribble planning don't read it); special first-touch animations need the card's own BC 79/84/85 (boosters not counted); 5-stepover time steps (same from 83 to 88, slower at 80–82, on the tested card's model) | EFE (C); AMA-MF (T, eF26). EFB (S) adds a card-value **86** unlock (135° outside-foot first touch) and after-touch lock times (0.24 / 0.19 / 0.13 / 0.09 s at BC 70 / 80 / 90 / 99): **open** until matched in a C source. EFB's clean-control limits (20 / 24 / 29 / 35 km/h at BC 70–99) don't reconcile with S16 and are **not adopted** | **Adopt** | 2026-11-26 (v1.0.11): Drib roles Ball Control S 95 → **A 88** (85 trained with +3 manager). Touch roles keep 95 (first touch is their identity). Open: AMA-QA says tall models (174 cm+) still gain a little above 95 in all three dribbling stats |
| S16 | Ball Control sets the first touch: clean-control limit for a teammate's ground pass 70 → 80 km/h (BC 40 → 99); heavy-touch push ~8 / 4 / 1.9 / 0 km/h at BC 60 / 80 / 90 / 99; recovery after a long trap 2 / 1 / 0 game updates at BC 78 / 95 / 111; a weak-foot touch counts BC 20 / 13 / 6 / 0 lower (WFA 1–4); Tight Possession does not affect receiving | EFE (C, build 11.1.1, BC and WFA pages agree) | Single C; **adopt for judgement targets** | 2026-11-25: Touch roles put BC 95 in S (recovery step; no breakpoint) and score the weak-foot first touch at a judged 50% share |

| S22 | **Form** changes match stats: cards rated ~92+ get Physical and Technical +2, Awareness +3 at the top arrow; +1 / +2 at the second; stamina tank +10% / +5% | R-AMA (T, eF26, penalty-circle probe); the stamina part matches EFE (C) | Stamina part **adopt** as fact; the rest **open** (eF26) | Not modelled (the planner has no form input) |
| S23 | Faster forwards (Speed and Acceleration 70 vs 105) draw more aggressive through balls from computer-controlled teammates | R-AMA (weak T, eF27, 2026-11-26): one edited-stat comparison, no counts | **Noted** | None; pace is already weighted for runners |

## Skills

Effects as read from the eF2027 code. **Key change from eF2026:** almost every skill now gives **flat, situational** points (+5/+6 in one situation), or only an animation, rather than a permanent percentage.

| # | Skill | eF2027 effect (HUB-SK / EFE) | Engine today | Verdict |
|---|---|---|---|---|
| K1 | **Super-sub** | **+1 to 25 stats** (all except Stamina etc.) for the rest of the match, if he comes on at half-time or later | AA and Finishing ×1.05 (from SKY eF26 "+5% AA/Fin") | **Adopt eF27 (C×1.5)**: all floors −1. **Confirm in-game** (sub's stats in the pause menu) |
| K2 | Willpower | +1 Finishing and +1 KP per shot, up to +8 | Finishing −3, min 80 | Matches; keep. R-AMA (T, eF26) agrees: starts after the first shot, capped at 99 plus boosters |
| K3 | Attacking Surge | +3 Speed and +3 Acceleration **off the ball** in the opponent half | No relief | Off-ball only; keep no relief (judgement). EFE: worth ~0.44 km/h top speed for a 60–87 runner, nothing at 99. R-AMA (A, eF27) repeats +3 / +3 |
| K4 | **Gamesmanship** | Trip distance 11 cm instead of 7; **no stat change** | Physical Contact −4 | **Remove relief** (resolves the open item) |
| K5 | Fortress | +6 DA, Tackling, Aggression, Def Engagement while leading, 2nd half | DA/Tackling −4, min 88 | Conditional; **decide** (scale by time active). R-AMA (T, eF26, 2026-05): DA 60 played like 63 (read as +5%); the eF2027 code's flat +6 wins. The test used the old acceleration-88 probe |
| K6 | Game-changing Pass | +6 Low and Lofted Pass while level or behind, 2nd half | −6 low/lofted, min 82 | Conditional; **decide** |
| K7 | Momentum Dribbling | +6 Dribbling, TP, Speed, Accel with the ball 18 m+ into the opponent half | Dribbling −4, Speed −3 | Zone-limited; **decide** (keep, or add TP/Accel). An eF2026 note (R-AMA) saw only quicker touches; superseded by the code |
| K8 | **Aerial Fort** | +4 Physical Contact and +4 Jump on high balls in his own box | None (Heading/DA relief removed 2026-11-29) | **Wrong attributes**: change to PC (and Jump) or remove. R-EF (T, eF25): an easier pre-jump animation, no higher peak; cuts real threats against one forward (36% vs 46%), none against a taller one. Every source agrees Heading/DA is wrong. **Proposed** (owner to decide) |
| K9 | **Phenomenal Finishing** | Finishing +7 on awkward-position shots only | Balance −4; finishing pull to ≤85 | **Balance part wrong**; finishing is situational. Remove or reduce |
| K10 | **Phenomenal Pass** | +6 passing on awkward-body passes only | Balance −3 | **Wrong attribute**: remove |
| K11 | Fighting Spirit | No stats; 20% less accuracy loss under pressure; CPU works harder when tired | None (removed) | Consistent |
| K12 | **Through Passing** | Through balls aim as if passing were **+5** | None in any role (2026-11-29; was a pull to ≤82 from eF26 "×1.2 → 99") | The ×1.2 rationale is gone; relief should be **≤5** and situational. **Decide.** The old "+20%" came from eF2025 tests (R-EF, 2025-04: Lofted 80 + skill played like ~96), superseded. EFE (11.1.1): +5 on through balls only, worth most at 60–85, plus target checks. 2026-11-29: **no relief in Pass roles** (`ThroughPassingPasser`); other roles unchanged for now |
| K24 | **Visionary Pass** | After his pass, the next teammate's kick gets +6 on its stat and a trap gets +6 Ball Control (EFE, C) | No relief | 2026-11-29: required skill on the midfield Pass roles |
| K25 | **One-touch Pass** | First-time passes treat arrival speed as 10% lower; computer rates one-touch passes as if Low Pass were 20 higher (EFE, C) | OneTouchPass rule: TP −2, min 82 | 2026-11-29: required on all Pass roles |
| K26 | **Attack Trigger** | Every other teammate gets +3 Offensive Awareness (EFE index; HUB article) | None | Noted; not modelled (team-wide effect) |
| K13 | **Pinpoint Crossing** | +5 Lofted Pass (aim) and +5 Curl (bend) | Non-crossers −4; crossers keep 90 (from eF26 "×1.1 → 99") | 90 + 5 = 95, not 99; the floor's rationale changes. **Decide**. The old "+10%" (R-AMA skills summary, eF25/26) is superseded |
| K14 | Long-range Shooting | Finishing +5 on instep shots from outside the box | Finishing −3, min 75 (2026-11-29; was a pull to ≤85) | Situational; **decide**. The ≤85 pull rests on the old **+10%** (R-EF, eF25: 3,000+ shots, 85 + skill aimed like ~94); eF2027 is +5. **Proposed:** relief ≤5, or none (owner to decide) |
| K15 | **First-time Shot** | Fast incoming ball counts 10% less in penalties; **no Finishing bonus** | Finishing −5, BC −3 | **Remove relief** (resolves the open item) |
| K16 | **Weighted Pass** | Heavy-backspin kick on 45 m+ forward passes; **no accuracy bonus** | Shares Through Passing's low-pass cut | **Remove relief** (resolves the open item) |
| K17 | **Edged Crossing** | Unlocks a cross motion; smaller errors on 12–32 m slow-ball crosses | Lofted pull to ≤85, curl −3 | Motion, not stats: **remove** or keep a small cut |
| K18 | **Low Lofted Pass** | Flatter trajectory on 30 m+ lofted passes; no stat | Lofted pull to ≤82 | **Remove relief** |
| K19 | **Outside Curler** | Outside-foot animations; more sidespin kept | None (Curl −3 removed 2026-11-29) | Mostly motion: **remove** or keep. R-AMA skills summary (T, eF25/26): kick 3 frames faster, no Curl stat. **Proposed:** remove (owner to decide) |
| K20 | Blocker / Man Marking / Interception | DA +5 for blocks / DA +5 in CPU marking / Def Engagement +5 in some decisions | None (removed or never fires) | Consistent |
| K21 | Aerial Superiority | +5 on his side of the PC comparison in aerial duels; **no higher jump** | Jumping −3 (never fires) | Rule targets the wrong attribute: remove. R-AMA (T, eF26, set-piece crosses): header win rate 33% → 62%, lay-off wins 34% → 47%, little change in scoring; agrees |
| K23 | **Sole Control** | Conflict: eF2027 code read (TEAM_PLAYSTYLES, 2026-11-08) "faster basic cut, Dribbling counted 20 higher" vs AMA-QA (T, eF26) "cannot measure any difference"; only clear use is the Level 3 Double Touch (PC/console) | Required on CF-Drib only | **Open.** 2026-11-26: added to LWF/RWF-Drib, then removed again in v1.0.11 on AMA-QA |
| K22 | Acrobatic Finishing, Double Touch, Sole Control, Acceleration Burst, Bullet Header, Blitz Curler, Low Screamer, Snap Strike | Animation / motion only, or situational aim/speed. Low Screamer: a Stunning Shot under 50% power is struck as if the bar were 20 points fuller (EFE, C); R-AMA (T, eF26): 101.6 vs 96.2 km/h at 40%, no trigger at 55%+ | No relief | Consistent with last round's removals. Old tests (Bullet Header, Acceleration Burst; R-AMA / R-EF) agree |
| K27 | **Shadow Hunt** | +3 Speed and +3 Acceleration for a CB, full-back or DMF chasing back on a ball played behind him (EFE, C); R-AMA (A, eF27) repeats it | No relief | Situational; no relief (judgement, as K3) |
| K28 | **Long-range Curler** | Controlled shots gain speed with Kicking Power (≈0.8 km/h at 70, 3 at 99), at any distance (EFE, C). The old "+10% Finishing and Kicking Power" (R-EF, eF25) is superseded | No relief | Situational; no relief |
| K29 | **GK Directing Defence** | Keeper skill: CBs and full-backs get +2 DA and +2 Aggression within ~34.5 m of their goal line (EFE, C). An eF2026 test (R-AMA) found no DA change: version difference | None | Team effect; not modelled (as K26) |

## Playing styles

| # | Style | Mechanics | Evidence | Verdict |
|---|---|---|---|---|
| P1 | **Deep Defender** | No defensive style changes base positioning. Against a forward who drops deep it follows only **6 m** (normally 10 m); it predicts runs **0.37 s** ahead (normally 0.28 s), so it sits deeper; the built-in "CB more than 1.5 m behind his line-mates slows a gear" rule kicks in only at **2.5 m**. Trade-offs: the line breaks more easily and edge-of-box pressure is weak, which the source says matters most on long counters | AMA-DD (C?, eF27, single) | **Noted.** CB roles have no preferred playing style; given the long-counter caveat, no preference for the owner's Long Ball Counter side for now |

## Expert CB builds vs CB role (comparison only)

AMA-CB (A, eF2027): 14 centre-back builds for a 90-rated manager, shown as in-match values. Points go almost entirely to Dexterity / Lower Body / Aerial / Defending (medians 9 / 8 / 6 / 10). Highlighted cells mark values under 90 as weak spots.

| Stat | Experts (range, median) | CB role floor | Note |
|---|---|---|---|
| DA | 93–99, 95.5 | S 95 | Aligned |
| Tackling | 93–99, 97.5 | S 90 | Experts end higher, mostly as a side effect of 9–12 Defending levels |
| Aggression | 91–104, 95.5 | B 85 | Same side effect |
| Def Engagement | 92–98, 94.5 | none (residual) | Same side effect |
| Physical Contact | 89–100, 91 | A 85 | Experts' lowest is 89; S5's 90 is still open |
| Acceleration | 88–96, 90 | A 88 | Floor = experts' minimum; 9 of 14 reach the S2 breakpoint (90) |
| Speed | 88–95, 91.5 | B 90 | Close |
| Jump | 86–95, 90.5 | none (first spare sink) | |
| Heading | not shown | A 89 | |

Opinion builds can't change engine data under the adoption rule. They are a sanity check: the planner's floors sit at or below the experts' end values everywhere, with the biggest gaps in the Defending group.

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
