"""Builds the INVENTED squad: eFootballProgressionPlanner.Tests/Fixtures/players_invented.csv (tests)
and Templates/Sample players.csv (the app's "Try it with sample players" button), identical files.

177 fictional cards used by the test suite (the role snapshot, UI tests, boosters, filters ...).
Every name, club, nation, id and number is made up (ids start 92...); nothing comes from real player
data. The squad mirrors what a real collection looks like so every rule gets exercised: all 13
positions, natural (N) and trainable (T) marks, the game's playing styles and skills (incl. Super-sub,
Momentum Dribbling, Phenomenal Finishing ...), weak foot / form / injury values, boosters, a few
second versions of a card ("... 2nd"), cards with and without body measurements, and some cards
whose points are already spent (progression_points 0).

Standard library only and deterministic (fixed seed):
    python3 -I Tools/make_test_squad.py
Re-running it rewrites the same file. If you change it, regenerate the role snapshot
(UPDATE_ROLE_SNAPSHOT=1, see Docs/DEVELOPERS.md) and review the diff.
"""
import csv
import importlib.util
import os
import random

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
spec = importlib.util.spec_from_file_location("tmpl", os.path.join(ROOT, "Templates", "make_player_template.py"))
tmpl = importlib.util.module_from_spec(spec)
spec.loader.exec_module(tmpl)  # only defines constants/functions; main() runs under __main__ guard
COLUMNS, ATTRS = tmpl.COLUMNS, tmpl.ATTRS

rng = random.Random(20261119)

FIRST = ["Tomás", "Kai", "Mateo", "Elias", "Noah", "Luca", "Rafael", "Yannick", "Idris", "Bram", "Sander",
         "Oskar", "Jonas", "Milo", "Teo", "Aaron", "Ilan", "Dario", "Felix", "Leon", "Nils", "Ruben",
         "Hugo", "Emil", "Samu", "Tiago", "Malik", "Joel", "Arlo", "Kofi", "Basil", "Corin", "Davi",
         "Enzo", "Florin", "Gael", "Henrik", "Ivo", "Jarno", "Kian", "Lorenz", "Marek", "Nando", "Orin"]
LAST = ["Ferreira", "Lindqvist", "Okafor", "Varga", "Moreau", "Brandt", "Castellano", "Halvorsen",
        "Delacroix", "Novak", "Achterberg", "Quintero", "Mbeki", "Sørli", "Rautio", "Albrecht", "Ivanek",
        "Duarte", "Lemaire", "Kowalczyk", "Barros", "Nakamura", "Esposti", "Vandersteen", "Ortega",
        "Hollis", "Rydberg", "Santoro", "Adeyemi", "Kerrigan", "Belov", "Coutinha", "Dragan", "Elstrom",
        "Fonseca", "Grimaldi", "Hartwell", "Iturbe", "Jessup", "Kallio", "Lunardi", "Marchetti"]
NATIONS = ["Sampleland", "Northmark", "Costa Verde", "Eastvale", "Isla Brava", "Westerholm", "Port Aurel",
           "Kestria"]
CLUBS = [("Sample FC", "Sample League"), ("Northbridge United", "Sample League"),
         ("Rivermouth Athletic", "Sample League"), ("Porto Sereno", "Coastal League"),
         ("Valdora CF", "Coastal League"), ("Kingsford Rovers", "Northern League"),
         ("Altamira SC", "Northern League"), ("Brightwater Town", "Island League")]
BOOSTERS = ["Regista", "Aerial Block", "Shooting", "Stealing", "Ball-carrying", "Defending", "Crossing",
            "Passing", "Duelling", "Agility", "Striker's Instinct", "Technique", "Saving", "Regista, Duelling"]
DEF_STYLES = ["Front Line Pressure", "Pass Disruptor", "The Destroyer", "Attack Outlet", "All-action Defender",
              "Tough Marker", "Press Back", "Deep Defender", "Covering Role", "High Line Master"]
EXTRA_SKILLS = ["Fighting Spirit", "Captaincy", "Gamesmanship", "Willpower", "Long Throw", "Penalty Specialist",
                "Heel Trick", "Rabona", "Sombrero", "No Look Pass", "Chop Turn", "Flip Flap", "Scotch Move"]

# archetype: natural (N) / maybe-trainable (T) positions, card positions, playing styles, key stats, skills
ARCH = {
    "GK":  dict(N=["GK"], T=[], pos=["GK"], style=["Defensive GK", "Attacking GK"],
                key=dict(gk_awareness=86, gk_catching=82, gk_parrying=81, gk_reflexes=86, gk_reach=84,
                         jumping=74, kicking_power=76), base=48, h=(186, 202),
                skills=["GK Long Throw", "GK Penalty Saver", "GK High Punt", "GK Low Punt", "GK Directing Defence",
                        "GK Spirit Roar", "Low Lofted Pass"]),
    "CB":  dict(N=["CB"], T=["DMF", "RB", "LB"], pos=["CB"], style=["Build Up", "The Destroyer", "Extra Frontman"],
                key=dict(def_awareness=86, def_engagement=83, tackling=85, aggression=84, heading=82,
                         jumping=83, physical_contact=87, speed=78, acceleration=75), base=58, h=(182, 198),
                skills=["Interception", "Blocker", "Man Marking", "Aerial Superiority", "Sliding Tackle", "Heading",
                        "Acrobatic Clearance", "Aerial Fort", "Fortress", "Long-reach Tackle"]),
    "FB":  dict(N=["LB", "RB"], T=["LMF", "RMF", "CB"], pos=["LB", "RB"],
                style=["Defensive Full-back", "Attacking Full-back", "Full-back Finisher"],
                key=dict(def_awareness=82, tackling=82, def_engagement=81, speed=87, acceleration=87,
                         stamina=88, lofted_pass=80, low_pass=79, ball_control=79), base=60, h=(170, 188),
                skills=["Interception", "Pinpoint Crossing", "Man Marking", "Sliding Tackle", "Track Back",
                        "Edged Crossing", "Acceleration Burst", "Weighted Pass"]),
    "DMF": dict(N=["DMF"], T=["CMF", "CB"], pos=["DMF"], style=["Anchor Man", "The Destroyer", "Orchestrator"],
                key=dict(def_awareness=86, tackling=85, def_engagement=84, aggression=84, low_pass=84,
                         lofted_pass=82, physical_contact=85, stamina=87), base=60, h=(176, 192),
                skills=["Interception", "Blocker", "Through Passing", "Man Marking", "Long-reach Tackle",
                        "Sliding Tackle", "Weighted Pass", "Game-changing Pass", "Fortress"]),
    "CMF": dict(N=["CMF"], T=["DMF", "AMF", "LMF", "RMF"], pos=["CMF"], style=["Box-to-Box", "Orchestrator", "Hole Player"],
                key=dict(low_pass=86, lofted_pass=84, ball_control=85, tight_possession=83, dribbling=81,
                         stamina=88, def_engagement=78, tackling=77, att_awareness=80), base=62, h=(170, 190),
                skills=["Through Passing", "One-touch Pass", "Interception", "Weighted Pass", "Long-range Shooting",
                        "Visionary Pass", "Phenomenal Pass", "Sole Control", "Game-changing Pass", "Dipping Shot"]),
    "WM":  dict(N=["LMF", "RMF"], T=["LWF", "RWF", "CMF"], pos=["LMF", "RMF"],
                style=["Cross Specialist", "Roaming Flank", "Box-to-Box", "Prolific Winger"],
                key=dict(speed=86, acceleration=87, dribbling=84, ball_control=83, low_pass=81, lofted_pass=82,
                         stamina=87, curl=80), base=60, h=(168, 186),
                skills=["Pinpoint Crossing", "Double Touch", "Track Back", "Edged Crossing", "Outside Curler",
                        "Scissors Feint", "One-touch Pass"]),
    "AMF": dict(N=["AMF"], T=["CMF", "SS", "LWF", "RWF"], pos=["AMF"], style=["Creative Playmaker", "Hole Player", "Classic No. 10"],
                key=dict(ball_control=88, dribbling=87, tight_possession=88, low_pass=86, finishing=81,
                         att_awareness=85, curl=82, acceleration=83, balance=85), base=58, h=(168, 188),
                skills=["Double Touch", "Through Passing", "Marseille Turn", "Long-range Curler", "One-touch Pass",
                        "Sole Control", "Momentum Dribbling", "Visionary Pass", "Blitz Curler", "Outside Curler",
                        "Cut Behind & Turn", "Phenomenal Pass"]),
    "W":   dict(N=["LWF", "RWF"], T=["LMF", "RMF", "SS"], pos=["LWF", "RWF"],
                style=["Prolific Winger", "Roaming Flank", "Cross Specialist"],
                key=dict(speed=90, acceleration=91, dribbling=88, ball_control=86, tight_possession=86,
                         finishing=83, balance=88, curl=82, att_awareness=82), base=57, h=(166, 186),
                skills=["Double Touch", "Scissors Feint", "Cut Behind & Turn", "Long-range Curler", "First-time Shot",
                        "Momentum Dribbling", "Acceleration Burst", "Blitz Curler", "Outside Curler", "Flip Flap",
                        "Phenomenal Finishing"]),
    "SS":  dict(N=["SS"], T=["CF", "AMF", "LWF", "RWF"], pos=["SS"], style=["Deep-lying Forward", "Dummy Runner", "Hole Player"],
                key=dict(finishing=86, att_awareness=86, ball_control=87, dribbling=86, tight_possession=86,
                         acceleration=87, balance=86, low_pass=82), base=58, h=(166, 186),
                skills=["Double Touch", "First-time Shot", "One-touch Pass", "Sole Control", "Through Passing",
                        "Long-range Curler", "Chip Shot Control", "Rising Shot", "Momentum Dribbling"]),
    "CF":  dict(N=["CF"], T=["SS", "LWF", "RWF"], pos=["CF"],
                style=["Goal Poacher", "Target Man", "Deep-lying Forward", "Fox in the Box"],
                key=dict(finishing=89, att_awareness=89, kicking_power=86, ball_control=84, speed=85,
                         acceleration=84, physical_contact=82, heading=79), base=57, h=(170, 196),
                skills=["First-time Shot", "Acrobatic Finishing", "Heading", "Long-range Shooting", "Chip Shot Control",
                        "Phenomenal Finishing", "Bullet Header", "Rising Shot", "Low Screamer", "Knuckle Shot",
                        "Dipping Shot", "Super-sub", "Attacking Surge", "Double Touch", "Marseille Turn"]),
}
# Same mix of card positions as a typical collection
PLAN = (["GK"] * 10 + ["CB"] * 27 + ["FB"] * 16 + ["DMF"] * 9 + ["CMF"] * 21 + ["WM"] * 8 +
        ["AMF"] * 23 + ["W"] * 15 + ["SS"] * 8 + ["CF"] * 37)   # + 3 second versions = 177


def clamp(v, lo=40, hi=99):
    return max(lo, min(hi, int(round(v))))


def weighted(pairs):
    total = sum(w for _, w in pairs)
    r = rng.uniform(0, total)
    for v, w in pairs:
        r -= w
        if r <= 0:
            return v
    return pairs[-1][0]


def player_id(i):
    # 14 digits; the first card gets 15 (a long id stored as a number in spreadsheets)
    return str(192000000000017) if i == 1 else str(92000000000000 + i * 1013)


def make(i, arch_key, used_names):
    a = ARCH[arch_key]
    while True:
        name = f"{rng.choice(FIRST)} {rng.choice(LAST)}"
        if name not in used_names:
            break
    used_names.add(name)
    row = {c: "" for c in COLUMNS}
    row["name"] = name
    quality = rng.uniform(-9, 6)
    for attr in ATTRS:
        base = a["base"] + rng.uniform(-8, 12)
        if attr.startswith("gk_") and arch_key != "GK":
            base = 40 + rng.uniform(0, 8)
        row[attr] = clamp(a["key"][attr] + quality + rng.uniform(-4, 4) if attr in a["key"] else base)
    for p in a["N"]:
        row[p] = "N"
    for p in a["T"]:
        if rng.random() < 0.55:
            row[p] = "T"
    pos = rng.choice(a["pos"])
    for p in a["N"]:          # two-sided archetypes: natural on the card's own side only, other side trainable
        if len(a["N"]) == 2 and p != pos:
            row[p] = "T" if rng.random() < 0.7 else ""
    nation = rng.choice(NATIONS)
    club, league = rng.choice(CLUBS)
    keyvals = [row[k] for k in a["key"]]
    height = rng.randint(*a["h"])
    weight = clamp(height - 105 + rng.uniform(-8, 10), 58, 99)
    row.update(
        wf_usage=weighted([("Rarely", 73), ("Occasionally", 61), ("Almost Never", 26), ("Regularly", 17)]),
        wf_accuracy=weighted([("High", 93), ("Medium", 55), ("Very High", 27), ("Low", 2)]),
        form=weighted([("Unwavering", 106), ("Standard", 66), ("Inconsistent", 5)]),
        injury_resistance=weighted([("Medium", 97), ("Low", 45), ("High", 35)]),
        position=pos, playstyle=rng.choice(a["style"]),
        playstyle_d=rng.choice(DEF_STYLES) if rng.random() < 0.16 else "",
        overall=clamp(sum(keyvals) / len(keyvals) + 2, 71, 100),
        nationality=nation, league=league, team=club,
        height=height, weight=weight,
        strong_foot=weighted([("Right", 136), ("Left", 41)]), age=rng.randint(18, 37),
        progression_points=weighted([(0, 72), (60, 23), (62, 15), (56, 10), (64, 8), (52, 6), (58, 6),
                                     (48, 6), (54, 4), (66, 3), (72, 3), (70, 3)]),
        player_id=player_id(i),
    )
    if rng.random() < 0.25:
        row["booster"] = rng.choice(BOOSTERS)
    skills = rng.sample(a["skills"], k=min(len(a["skills"]), rng.randint(3, 6)))
    if rng.random() < 0.35:
        skills.append(rng.choice(EXTRA_SKILLS))
    if arch_key in ("W", "SS", "AMF") and rng.random() < 0.12 and "Super-sub" not in skills:
        skills.append("Super-sub")
    for n, sk in enumerate(skills[:10], 1):
        row[f"skill_{n}"] = sk
    if rng.random() < 0.92:   # most cards have body measurements; a few don't
        row.update(arm_length=rng.randint(1, 12), shoulder_width=rng.randint(2, 12), neck_length=rng.randint(2, 11),
                   chest_measurement=rng.randint(2, 12), neck_size=rng.randint(3, 13), shoulder_height=rng.randint(2, 11),
                   leg_length=rng.randint(3, 14), thigh_size=rng.randint(2, 12), waist_size=rng.randint(2, 12),
                   arm_size=rng.randint(2, 12), calf_size=rng.randint(2, 12),
                   leg_coverage_radius=round(height * 0.97 + rng.uniform(-3, 3), 1),
                   arm_coverage_radius=round(height * 0.907 + rng.uniform(-3, 3), 1),
                   jumping_height=round(height * 1.41 + rng.uniform(-8, 8), 1),
                   torso_collision=round(47 + (weight - 60) * 0.21 + rng.uniform(-1, 1), 1),
                   leg_length_based_height=height + rng.randint(-2, 3))
    return row


def main():
    used = set()
    rows = [make(i, k, used) for i, k in enumerate(PLAN, 1)]
    # second versions of three cards: same name + "2nd", different stats and id
    for idx in (2, 60, 140):
        src = rows[idx]
        dup = dict(src)
        dup["name"] = src["name"] + " 2nd"
        dup["player_id"] = str(int(src["player_id"]) + 500)
        for attr in ATTRS:
            if not attr.startswith("gk_") or src["position"] == "GK":
                dup[attr] = clamp(src[attr] + rng.randint(-2, 4))
        dup["progression_points"] = 66
        rows.append(dup)
    # The same squad twice: the test fixture, and the "Try it with sample players" file shipped
    # with the app (Welcome screen). A test checks the two stay identical.
    for out in (os.path.join(ROOT, "eFootballProgressionPlanner.Tests", "Fixtures", "players_invented.csv"),
                os.path.join(ROOT, "Templates", "Sample players.csv")):
        with open(out, "w", newline="", encoding="utf-8") as f:
            w = csv.DictWriter(f, fieldnames=COLUMNS, lineterminator="\n")
            w.writeheader()
            w.writerows(rows)
        print(f"wrote {len(rows)} invented cards to {out}")


if __name__ == "__main__":
    main()
