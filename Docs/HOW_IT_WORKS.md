# How the planner thinks

This guide explains **what the planner does with a card, and why**. It's written for players, not
programmers: no code, just the rules, the numbers and the reasoning behind them. The
[README](../README.md) shows you how to use the app; this page explains the decisions it makes.

Every number here is the one the planner uses today. Where a number is a judgement call rather than a
tested game fact, this page says so. If you think one is wrong, the [last section](#think-a-number-is-wrong)
says how to check and how to tell us.

**Contents**

1. [The problem it solves](#1-the-problem-it-solves)
2. [Points buy categories, not stats](#2-points-buy-categories-not-stats)
3. [What you see in a match vs what you train](#3-what-you-see-in-a-match-vs-what-you-train)
4. [Roles: targets in three bands](#4-roles-targets-in-three-bands)
5. [Making the targets fit this card](#5-making-the-targets-fit-this-card)
6. [The order points are spent in](#6-the-order-points-are-spent-in)
7. [How a build is scored](#7-how-a-build-is-scored)
8. [Shortlists and the First 23](#8-shortlists-and-the-first-23)
9. [Boosters: which one helps most](#9-boosters-which-one-helps-most)
10. [Where the numbers come from](#10-where-the-numbers-come-from)
11. [Known limits and open questions](#11-known-limits-and-open-questions)
12. [Think a number is wrong?](#think-a-number-is-wrong)

---

## 1. The problem it solves

A card has a fixed number of progression points, and every point you spend is gone. The same card can
play several roles, and each role wants different stats. Working out by hand where 60-odd points should
go, for every card, in every role, and then comparing the results, takes hours.

The planner does that work for you:

1. For **every card**, in **every role it can play** (positions marked N or T in your file), it plans
   how to spend the card's points.
2. It **scores** each finished build, so you can compare cards and roles fairly.
3. It **ranks** them, builds shortlists, and suggests a First 23.

It never changes your file and never connects to anything. Everything it knows about a card comes from
the row you typed in.

> **What it doesn't do:** it doesn't predict how a card *feels* in your hands, and it can't see hidden
> values the game doesn't show. It's a consistent, explainable starting point, not a final verdict.

---

## 2. Points buy categories, not stats

In eFootball you can't train one attribute on its own. You buy **levels in a training category**, and
each level adds +1 to **every** attribute in that category:

| Category | Each level raises |
|---|---|
| Shooting | Finishing, Set Piece Taking, Curl |
| Passing | Low Pass, Lofted Pass |
| Dribbling | Ball Control, Dribbling, Tight Possession |
| Dexterity | Acceleration, Balance, Offensive Awareness |
| Lower Body Strength (LBS) | Speed, Kicking Power, Stamina |
| Aerial | Heading, Physical Contact, Jumping |
| Defending | Tackling, Aggression, Defensive Awareness, Defensive Engagement |
| GK1 | GK Awareness, Jumping |
| GK2 | GK Parrying, GK Reach |
| GK3 | GK Catching, GK Reflexes |

**Levels get dearer.** The cost of the next level is 1 point for levels 1–4, 2 points for levels 5–8,
3 points for levels 9–12, and so on:

| Levels in one category | 4 | 8 | 12 | 13 | 16 |
|---|---|---|---|---|---|
| Total points | 4 | 12 | 24 | 28 | 40 |

**Why this shapes everything:**

- **Passengers.** Buying Speed (LBS) also raises Kicking Power and Stamina. Those "passengers" are
  free, so a category whose members a role *all* wants is great value, and one where you only want one
  member is expensive.
- **Spreading usually wins.** The fifth level in a category costs twice the first. Four cheap levels
  somewhere else often buy more than one dear level here. The planner weighs this on every purchase.

**Rules about which categories a role may buy:**

- **Attacking roles never buy Defending.** Four defensive stats are no use to a striker, and Defending
  has no passengers an attacker wants.
- **Outfield roles never buy GK1–GK3**, and goalkeepers don't spend leftovers on outfield categories.
- **Stamina is never a target.** It's only the size of the tank, not how well a player does anything
  (see [section 10](#10-where-the-numbers-come-from)). It goes up as a passenger of LBS, and that's all.

---

## 3. What you see in a match vs what you train

The card screen shows the **trained** value. In a match, two things can add to it. The planner sets
every target as an **in-match** value and works backwards, so it never pays for points the game gives
you anyway.

### Manager boost

Your manager adds **+N to every stat that is 83 or higher** (you set N with the **Mgr** buttons;
3 is typical). So with a +3 manager:

| You want in a match | You need to train it to |
|---|---|
| 92 | 89 |
| 86 | 83 |
| 85 | 83 (82 wouldn't get the boost) |
| 80 | 80 (below 83, no boost) |

That last-but-one row is why an 85 target and an 86 target cost the same with a +3 manager.

### Card boosters

A booster adds **+1 to each of its attributes in a match**, added **after** the 99 cap, so a boosted
stat can show 100. If your file says a card has a booster, the planner trains those attributes one
point less. The stats in your file stay as they are; the booster is added on top.

### Caps: 95 and 99

- **95 (soft cap):** the planner stops raising a stat for its normal plan once it would show 95 in a
  match (92 trained with a +3 manager).
- **99 (hard cap):** spare points at the very end can push a stat up to 99 in a match, never further.

**Why stop at 95?** Most of the stats that matter most (Speed, Acceleration, Dribbling, Tight
Possession, Finishing, Low/Lofted Pass, Heading) give much less per point above 90. Points spent past
95 are usually better spent elsewhere, so they only go there once everything else is done.

---

## 4. Roles: targets in three bands

A **role** is a way of playing a position: **CF-Pace** (a runner in behind), **CF-Trgt** (a target
man), **LWF-Cut** (a winger who cuts inside), **DMF-Launch** (a deep long passer) and so on. There are
84 built-in roles (42 starters and a "-Sub" version of each). Hover a role in the list on the left
for a one-line description of it. You can edit any role, or make your own, in the **Role editor**.

Each role lists the attributes it cares about, with an **in-match target**, in three bands:

| Band | Meaning | What happens |
|---|---|---|
| **S** | The core of the role. Without these, the card isn't really doing the job. | Trained first. Missing one costs the most score. |
| **A** | Key stats that make the role work well. | Trained once S is done. |
| **B** | Useful extras. | Trained once A is done. |

Each role also has a few **leftover favourites** (attributes worth topping up when S, A and B are met)
and a list of **required skills** (see [section 7](#7-how-a-build-is-scored)).

### Example: two strikers, two plans

| | CF-Drib (dribbling striker) | CF-Bal (strong, balanced striker) |
|---|---|---|
| S | Dribbling 90, Tight Possession 90 | **Balance 95**, Finishing 90, Ball Control 86 |
| A | Balance 89, Acceleration 90, Finishing 90, Ball Control 88 | **Balance 95**, Tight Possession 90, Physical Contact 89 |
| B | Speed 88, Offensive Awareness 90, Curl 80 | Dribbling 90, Offensive Awareness 90, Acceleration 90 |
| Scored, not trained | Physical Contact | — |
| Usually buys first | **Dribbling**: one level moves both S targets (and Ball Control) | **Dexterity**: Balance, with Acceleration and Awareness riding along |

The same card can rank very differently in the two, because the plans spend its points differently.

### Why the targets are where they are

Many targets sit at **90**, because that's where the game's value curve flattens (section 7): the
points up to 90 are the best value you'll get. **Acceleration is capped at 90 in every role**: the
current game's acceleration model has its last breakpoint at 90, so training past it buys little.
Other targets (Balance 95 on CF-Bal, Ball Control 86) are **design choices** about how the role should
play, not game breakpoints, and the role's notes in the Role editor say so.

The built-in **defenders** (and the inside forwards) are tuned for a **Long Ball Counter** team: a
deep, compact block that wins headers and duels, then plays long balls forward. That's why centre-backs
put aerial ability, Physical Contact and Acceleration before top Speed. If you play a high-pressing
style, you may want quicker defenders. Change the targets in the Role editor and the whole planner
follows.

---

## 5. Making the targets fit this card

Before spending anything, the planner adjusts the role's targets for **this** card. Three things can
lower a target. The idea is that some skills, and some physiques, do part of an attribute's job.

### Super-Sub

On a **-Sub** role, a card with **Super-Sub** gets **every target lowered by 1** (Stamina excepted). In
the current game, Super-Sub gives +1 to 25 stats for the rest of the match when the player comes on at
half-time or later, so the planner trains one point less for the same match strength.

### Skills that lower a target

A skill lowers a target when it gives a **stat boost** in the situations the role is for. Skills that
only unlock an animation or a special move get **no** relief (list below).

Most rules in this table are **kept, but under review**: the current game's code shows these skills
give their boost only in some situations (late in a match, in one zone, on one kind of pass), so a
permanent cut may be generous. They stay until better evidence says by how much to change them. The
**Status** column says which is which.

| Skill | Lowers | By | Never below | Why | Status |
|---|---|---|---|---|---|
| Super-Sub | every target (Sub roles) | 1 | — | +1 to 25 stats from half-time | Code reads; to confirm in a match |
| Willpower | Finishing | 3 | 80 | +1 Finishing per shot taken, up to +8 | Confirmed |
| Pinpoint Crossing | Lofted Pass (non-crossing roles) | 4 | 80 | +5 aim on crosses; crossing roles keep their 90 because they cross all game | Under review |
| Edged Crossing | Lofted Pass; Curl on crossing wingers | to 85; 3 | 80; 78 | Smaller errors on some crosses | Under review (mostly an animation) |
| Long-range Shooting | Finishing (AMF/CMF/SS) | 3 | 75 | +5 Finishing on shots from outside the box, where these roles shoot from | Cut from "to 85" on 2026-11-29: the old +10% is gone |
| Phenomenal Finishing | Finishing (CF/SS/AMF/CMF) | to 85 | 83 | +7 Finishing on shots from awkward positions | Under review (situational) |
| Momentum Dribbling | Dribbling / Speed (dribbling and pace roles) | 4 / 3 | 82 / 85 | +6 dribbling and pace stats when carrying the ball deep into the opponent's half | Under review (one zone) |
| Game-changing Pass | Low and Lofted Pass (passing roles) | 6 | 82 | +6 passing when level or behind in the second half | Under review (late in a match) |
| Fortress | Def. Awareness, Tackling (defenders) | 4 | 88 | +6 defending when leading in the second half | Under review (late in a match) |
| Long-reach Tackle | Tackling (defenders) | 3 | 78 | Reaches tackles a shorter player can't | Kept |

**Skills that give no relief**, with the reason: Double Touch, Sole Control, Flip Flap, Cut Behind &
Turn, Acrobatic Finishing, Blitz Curler, Acceleration Burst, Bullet Header, Visionary Pass and Outside
Curler are **animations or one-off moves**. First-time Shot, Weighted Pass, Low Lofted Pass, Gamesmanship,
Aerial Superiority and Long Range Curler change **how** a kick or duel works, **not a stat**.
Interception, Man Marking, Blocker and Through Passing only help in **narrow moments** (Through Passing:
through balls). Aerial Fort boosts Physical Contact and Jump on high balls in his own box, which no role
targets, so it lowers nothing. They still count in the score as required skills where a role
wants them (section 7); they just don't make training cheaper.

### Physique that lowers a target

Some roles let a body measurement (from the card's body-type data, if you fill it in) lower a target:

| Who | Measurement | Lowers | Why |
|---|---|---|---|
| Goalkeepers | long arm reach (arm coverage 170+) | GK Reach by 3 (min 87) | Long arms cover more of the goal |
| Centre-backs | long leg reach (leg coverage 182+) | Tackling by 3 (min 85) | Reaches tackles from further away |
| Centre-backs | big torso (torso collision 52.5+) | Physical Contact by 3 (min 80) | A bigger frame wins shoulder duels |
| Full-backs, DMFs, defensive wide mids | big torso / long leg reach | Physical Contact by 4 / Tackling by 2 | Same reasons, smaller effect |
| Target strikers | high jump (jumping height 265+) | Heading by 2 (min 84) | Reaches the ball earlier |

### How the cuts combine

- **The biggest single cut wins.** Skills don't stack with each other or with physique. Two skills
  that both lower Finishing count once, at the larger cut.
- **A cut only applies where the role already has a target.** Skills and physique never add targets.
- **Every cut has a floor** ("never below"), so a target can't be cut so far that the role stops
  working.

The Overview and the allocation log list every cut and the reason for it.

---

## 6. The order points are spent in

```mermaid
flowchart LR
    A["Adjusted targets<br/>(section 5)"] --> B["Forced targets<br/>(only if you set them)"]
    B --> C["Your pinned levels<br/>(only if you set them)"]
    C --> D["S targets"]
    D --> E["A targets"]
    E --> F["B targets"]
    F --> G["Leftovers<br/>up to 95"]
    G --> H["Polish<br/>up to 99"]
```

1. **Forced targets** (only if you set some, for the role or for one card): "get Speed to 92 first".
   The planner buys the cheapest category that raises that stat until it shows the number in a match,
   then moves to the next forced target, then carries on as normal.
2. **Pinned levels** (only if you set them with − / + and **Calculate**): bought first and kept. If a
   card has pinned levels, forced targets are skipped for it, because your hand-picked plan wins.
3. **S, then A, then B.** The planner stays in a band until every target in it is met, or no category
   can raise it any further. **Why strict order?** A build that half-meets its core targets plays worse
   than one that fully meets them, even if the half-build has better extras.
4. **Within a band, the best value buy first.** Each purchase goes to the category that closes the most
   target-gap **per point**, preferring categories that touch several open targets at once, targets
   that are almost done, and the single biggest gap.
5. **Leftovers** go only to categories that still help one of the role's targets, up to 95.
6. **Polish:** once everything is met, the rest is spread evenly across the role's priority stats and
   its favourite extras, up to 99, rather than piling into one stat.

**See it for yourself:** Export → *Allocation logs* writes every step, for every card and role: which
category was bought, at what cost, which targets it moved, and why.

---

## 7. How a build is scored

Each finished build gets four numbers:

| Score | Meaning |
|---|---|
| **After** | How good the card is in this role once its points are spent. |
| **AllSk** | The same, if the card owned every skill the role wants. The gap shows what a skill would add. |
| **Fit** | After plus half the card's **body-fit** bonus. This drives the rank (`#`) and the First 23. |
| **FitSk** | Fit, using AllSk instead of After. |

### After, step by step

**1. Each attribute gets a weight from its band.**

| Band | Weight |
|---|---|
| S | 4.5 |
| A | 2.5 |
| B | 1 |
| Leftover favourites | 0.6 |
| Stamina | never weighted |

An attribute in two bands counts once, at its higher band. The weights are scaled to add up to 100.

**2. Each stat is valued the way the game values it.** For Speed, Acceleration, Dribbling, Tight
Possession, Finishing, Low Pass, Lofted Pass and Heading, the game's own code uses one shared curve:

| Stat range | Value of one more point |
|---|---|
| below 60 | small (about 40%) |
| 60 to 90 | full |
| above 90 | about 40% |

So going from 88 to 90 is worth about two and a half times as much as going from 93 to 95. Other stats
(Balance, Physical Contact, Kicking Power, Jumping, defensive stats and so on) are counted point for
point.

**3. Missing a target costs a little, smoothly.** If a stat falls short of its target, the shortfall is
subtracted again, scaled by band: **S × 1**, **A × 0.6**, **B × 0.3**. So one point short of an S target
costs about twice what that point is worth: a clear nudge, not a cliff.

**4. Going past a target still counts, at reduced value.** The role is about meeting its targets
first; extras help, but less. Most stats keep **half** of what they gain past the target. The role's
**core (S) stats on the game's curve** (step 2) keep **three quarters**: the curve already counts each
point above 90 at about 40%, so halving them again would hide a real edge in the stats the role is built
on. For example, Dribbling and Acceleration 96/97 against an inside forward's 90 targets now count for
noticeably more than 90/90.

**5. Skills and completeness.** Two small terms are added:

- **Required skills:** +0.4 for each one the card owns, −0.6 for each it's missing (at most ±2). This
  is why skills like Double Touch matter in the score even though they don't lower any target.
- **Completeness:** up to +5, for how close the card gets to all its (adjusted) targets, weighted S
  50%, A 30%, B 20%.

**6. The card's playing style.** If the card's style suits the role, the stats that style depends on
weigh a little more. For example, Goal Poacher or Fox in the Box ×1.2 on Finishing and Offensive
Awareness, Anchor Man ×1.2 on Defensive Awareness and Tackling. This only changes the score, never what
gets trained.

**7. Inside forwards and the weak foot.** The inside-forward roles (LWF-Inside, RWF-Inside and their
subs) cut in from the wing to shoot and curl. A card on its **natural side** (a right-footer on the
right) cuts in onto its **weaker foot**, and the game takes points off weak-foot kicks:

| Weak Foot Accuracy | Low | Medium | High | Very High |
|---|---|---|---|---|
| Points lost on a weak-foot shot | 15 | 11 | 7 | 3 |
| Points lost on a weak-foot curl | 24 | 17 | 10 | 3 |
| **Taken off the scored Finishing / Curl** | 7.5 / 12 | 5.5 / 8.5 | 3.5 / 5 | 1.5 / 1.5 |

The planner assumes about half of those shots and curls are on the weak foot (a judgement), so it takes
half the loss off. An **inverted** card (a left-footer on the right) cuts in onto its strong foot and
loses nothing. If a card's weak-foot accuracy is blank, the planner assumes High, the most common value.
Like playing style, this only changes the score, never what gets trained.

**8. First-touch roles and the weak foot.** The **Touch** roles (AMF-Touch, LWF-Touch, RWF-Touch,
SS-Touch, CF-Touch and their subs) are speed builds that can also control the ball, so a runner doesn't
waste a step taming his first touch. They put **Ball Control 95** in S next to Acceleration:

- Ball Control sets the first touch. Higher Ball Control keeps the ball closer: at 90 a heavy touch still
  runs on about 1.9 km/h, at 99 none. From about 95 he can act one game update (0.037 s) sooner after a
  long trap. There is no breakpoint, so 95 is a design choice.
- On a **weak-foot** touch, the game counts Ball Control **20 / 13 / 6 / 0** lower for Weak Foot Accuracy
  Low / Medium / High / Very High. Training can't fix that, so these roles take half of it off the scored
  Ball Control (the ball arrives on either foot about as often; a judgement): a Medium weak foot costs 6.5.
- CF-Touch keeps **Finishing 90** (the real breakpoint, step 2) and **Curl 85** (no breakpoint; for curled
  finishes around the keeper) in A, below the core.
- Top speed: the wingers and SS-Touch have **Speed 90** in A, CF-Touch in S, and AMF-Touch in A too (it was
  a B target of 88 until 2026-11-26, so his speed waited until last). Speed is also one of their leftover
  favourites, so spare points can push it past 90.
- The Touch roles have no body-fit bonus. Like every role, they can be ticked in the First 23 editor
  (unticked by default).

**9. Dribblers who keep the ball and their feet.** The **Drib** roles (LWF-Drib and RWF-Drib, new
2026-11-26, plus LMF-Drib, RMF-Drib, AMF-Drib, CF-Drib and their subs) are for a player who takes the ball
cleanly and dribbles past defenders without being knocked off it. They give up some top speed for that:

- **S: Dribbling 90 and Tight Possession 90.** Dribbling sets top speed with the ball and Tight Possession
  the time between touches; both gain little past 90.
- **A: Ball Control 88, Balance 89 and Acceleration 90** (CF-Drib also Finishing 90).
  - **Ball Control** sets the first touch and feints, not ordinary dribbling. 88 in a match is 85 trained
    with a +3 manager, which unlocks every special first-touch animation. It shares the Dribbling category,
    so it mostly comes along with the S targets.
  - **Balance** decides how soon a player regains control after a stumble, in steps at 75, 83, **89** and
    95, and whether he rides a shoulder challenge. 90 is not a step, so 89 is the target.
  - Balance shares the Dexterity category with Acceleration, so the two come cheaply together.
- **B: Speed 88** plus the role's extras (finishing and curl for wingers, passing for wide midfielders).
- **Physical Contact is scored, not trained.** It decides shoulder-to-shoulder duels by comparing the two
  players' values. Training it means buying Aerial levels, which also raise Heading and Jumping, and a
  winger who starts near 70 still loses to a strong centre-back after 20 points. So these roles never buy
  it, but they count the card's own Physical Contact in the score at the A weight, point for point. Of two
  similar dribblers, the stronger ranks higher.
- The weak-foot first touch is scored as in step 8, and the Dribbler body bonus applies (see Fit below).

Strength usually comes with a card, and in most squads the strongest cards are target men with poor
dribbling and low Balance, so they won't top these lists. What the Drib roles do is pick the strongest
of the good dribblers. You can change which stats count this way in the Role editor (Advanced →
"Scored, not trained").

**10. Passers who also get into space.** The **Pass** roles are built for a Long Ball Counter team: when the
ball is won, they're already moving, and they play the first pass forward.

- **Midfield passers** (AMF-Pass, CMF-Pass, LMF-Pass, RMF-Pass and their subs):
  - **Core:** Low Pass 90 and Offensive Awareness 90.
  - **Next:** Lofted Pass 88 (the quick long ball), Acceleration 90 and Ball Control 85 (a clean first touch).
  - **Then:** Tight Possession 85 for central players, Speed 85 for wide midfielders.
- **Passing wingers** (LWF-Pass, RWF-Pass and their subs) **receive first**:
  - **Core:** Offensive Awareness 90 and Acceleration 90.
  - **Next:** Low Pass 88 and Ball Control 85.
  - **Then:** Lofted Pass 85 and Speed 88.
  - Wingers usually start around 74 Low Pass, so getting them to 90 would cost about 40 points.
- **Offensive Awareness** only affects teammates the computer controls: how soon they start a run. The wait
  is 0.15 s at 90 and none from 97, and below 90 those runs (and one-twos) are penalised. It's in the same
  Dexterity category as Acceleration and Balance, so the two come cheaply together.
- **Passing:** passing error drops fastest between 60 and 90 and barely after, so 90 is the target. A card
  value of 85 unlocks special pass motions.
- **The weak foot:** a weak-foot pass counts Low Pass **15 / 11 / 7 / 3** lower (Weak Foot Accuracy Low /
  Medium / High / Very High). The planner takes half of that off the scored Low Pass (Low 7.5, Medium 5.5,
  High 3.5, Very High 1.5), so two-footed passers rank higher. On the owner's squad it reorders close calls
  in the top five without pushing a clearly better passer out.
- **Through Passing** still counts as a required skill, but it doesn't lower the Low Pass target (in these
  or any other roles since 2026-11-29): its +5 is for through balls only, and a passer's Low Pass counts on
  every pass. Required skills are
  **Visionary Pass** (the next teammate gets +6 on his pass or shot and +6 on the trap), Through Passing and
  One-touch Pass for midfielders; One-touch Pass and Through Passing for wingers.

### Fit: the body and the role

**Fit = After + half the body-fit bonus.** The body-fit bonus rewards a physique that suits the role:

- **Goalkeepers:** height and arm reach.
- **Centre-backs and defensive roles:** jump, leg reach, torso and height.
- **Target strikers:** torso, jump and height.
- **Pace attackers** (Cut and Cross wingers, SS, AMF, CMF): short legs and a low centre of gravity.
  This is a judgement call with weak evidence (the sources say leg length doesn't decide
  acceleration). **CF-Pace has no body-fit bonus**: it was settling near-ties between strikers, so
  CF-Pace now ranks on pace and finishing alone, with top Speed as a core (S) target.
- **Dribblers** (CF-Drib, CF-Bal, AMF-Drib, wide dribblers): shorter players turn and feint slightly
  quicker. +3 at 166–173 cm, +1.5 at 174–176 cm, plus 1.5 for a taller player with Momentum Dribbling.

One role preference adds to the same bonus:

- **Preferred playing style** (+2, so +1 after halving): for example, the defensive full-back role
  prefers a Defensive Full-back card.
- **Inverted foot**, for wide roles that cut inside: no Fit bonus. The weak-foot penalty in step 7
  above does this job, sized by the card's own weak-foot accuracy.

### Why this scoring model (Curve)

An earlier model (still available as **Score: Legacy**) capped "targets met" at 100%, so most good
cards tied and tiny body bonuses decided the order. The result was top-five lists full of several
versions of the same short, agile player. The **Curve** model values stats the way the game does, so
the lists follow what cards can actually do. Both models train **exactly the same builds**; only the
ranking differs.

---

## 8. Shortlists and the First 23

- **Shortlist:** the best few cards per role, by Fit. You choose how many per role (build depth).
- **One card per player:** if you own two versions of the same player ("Name" and "Name 2nd"), the
  squad only uses one, keeping whichever seat it's worth most in.
- **First 23:** the planner fills your chosen squad shape (how many defenders, midfielders and
  attackers, and who must start). It picks the starters for the best total Fit first, then the bench
  from who's left, so a strong card isn't parked on the bench while a weaker one starts.
- **Bench rules** (First 23 editor, saved with each squad profile): a rule names some roles and some
  stats. For each role, the cards within the rule's Fit window of the best one are sorted by the total
  of those stats, as they'll be in a match after training. The highest totals go to the **bench** or to
  the **First XI** first, and the next ones fill the other seats. Cards further down the window keep
  the seat the squad builder gave them. Rules apply top to bottom; a role in two rules follows the
  first. Every profile starts with one rule, **Fast subs**: Speed + Acceleration for CF-Pace and the
  Cut / Inside wingers within 3 Fit, highest to the bench. The idea is that the quickest player does
  the most damage coming on against tired defenders. You might add, say, Stamina for your midfielders
  with the highest to the First XI.
- **Defensive threat check** (Export menu): compares your First 23 defenders with the best attackers
  in your collection in three duels (in the air, shoulder to shoulder, and pace), and lists where
  you'd be beaten.

---

## 9. Boosters: which one helps most

The **Boosters** tab doesn't just add +1 to a few stats and re-score. For each booster it **plans the
card again from scratch** with that booster on, because a booster that covers a target frees points
to go somewhere else. That's the real gain, and a simple add-on estimate misses it. It shows:

- the new Fit and how much it changed,
- **points freed**: how many fewer points the card needs to meet its targets,
- pairs of boosters: the top pairs are fully re-planned, the rest are quick estimates (marked as such).

The card's current booster is listed as a replacement candidate, because the game swaps boosters
rather than stacking them.

---

## 10. Where the numbers come from

The planner's game knowledge comes from published analysis of **eFootball 2027**: in-game tests,
reads of the game's code, and official patch notes. Every claim is **graded** before it can change a
number:

| Grade | Meaning |
|---|---|
| **O** | Official: patch notes or in-game text. |
| **C** | Code-read: values read from the current game's files. |
| **T** | Tested in the game, with the method shown (footage, measurements). |
| **S** | A secondary write-up with no source. |
| **A** | An assertion with no source and no method. |

**The rule:** a claim can change the planner only if it's **official**, or a **code-read or test
confirmed by a second, agreeing code-read or test**. Anything else is logged as "reviewed, not
adopted". Newer evidence beats older evidence of the same grade, because the game changes every
season.

Examples of what that rule produced:

- **The 60/90 value curve** (section 7): two independent code reads, plus an earlier test.
- **Acceleration targets capped at 90:** two code reads of the current acceleration model.
- **Most skills give no training relief:** code reads showing they're animations or situational.
- **Stamina never a target:** code reads showing it's only the size of the tank.
- **Rejected:** widely shared "hidden thresholds" lists that contradict each other and the code reads.

The full list of sources, with links, grades and every decision, is in
[SOURCES_LEDGER.md](SOURCES_LEDGER.md). How the team styles were mapped to roles is in
[TEAM_PLAYSTYLES.md](TEAM_PLAYSTYLES.md).

---

## 11. Known limits and open questions

These are known, written down, and waiting for better evidence:

- **Manager boost is a flat +N.** One code read suggests the game's manager proficiency is a
  percentage (up to about +4%) rather than a flat number. Only one source says so, so the planner keeps
  the flat boost for now.
- **Situational skills are simplified.** Skills like Fortress or Game-changing Pass only work in some
  match situations, but the planner treats their relief as always on.
- **Super-Sub's +1** comes from code reads; it hasn't been confirmed in a match yet.
- **The dribbler height bonus** may be generous: the code read suggests the advantage of being short is
  small (a few percent).
- **Defensive Awareness breakpoint:** sources disagree (65 or 70). The planner doesn't use either yet.
- **Physical Contact 90** (avoiding the heavy stumble even against a 99) has one source and isn't used
  for targets yet.
- **Team style:** the built-in defenders are tuned for Long Ball Counter. Other styles aren't built in
  (but you can change any role).
- **Stamina isn't scored,** even though high-pressing styles burn it fastest.
- **Tall dribblers.** One tester finds players of 174 cm and up still gain a little above 95 in the
  three dribbling stats. The Drib roles don't target by height.
- **Strength on the ball is simplified.** The Drib roles count Physical Contact as the card brings it,
  with no target, because the planner can't see the defender it will face. The 90 "avoid the heavy
  stumble" figure has one source and isn't used.
- **Weak foot is simplified.** The inside-forward penalty assumes half of a natural-side card's shots
  and curls are on the weak foot; that share is a judgement. Weak Foot Usage (how often the game lets
  the weak foot be used at all), the weak-foot first touch on Ball Control, and an inverted card's own
  weak-foot kicks down the line aren't scored.

---

## Think a number is wrong?

1. **Check what the planner did.** Export → *Allocation logs* shows every purchase and every cut, with
   the reason. The Role editor's **live preview** shows how a role change would affect a card before you
   save it.
2. **Change it for yourself.** Every role target, skill rule and body profile can be edited in the
   **Role editor**, and the whole planner follows your version.
3. **Tell us.** Open an issue on GitHub with what you think is wrong and your evidence (a test, a video,
   a source). Evidence is graded the same way as above, so a clear in-game test is the most useful thing
   you can send.

Technical details (exact formulas, file formats, how to run the tests) are in
[DEVELOPERS.md](DEVELOPERS.md) and [PROGRESSION_RULES_REFERENCE.md](PROGRESSION_RULES_REFERENCE.md).
