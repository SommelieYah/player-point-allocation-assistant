"""Builds Docs/screenshots-data/sample_players.csv: ~60 FICTIONAL cards for README screenshots.

Every name, club and id is invented (ids start 9100...). Nothing comes from real player data.
Standard library only; deterministic (fixed seed), so screenshots are reproducible:
    python3 -I Tools/make_screenshot_data.py
Column list is taken from Templates/make_player_template.py so it matches the player template.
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

rng = random.Random(20261118)

FIRST = ["Tomás", "Kai", "Mateo", "Elias", "Noah", "Luca", "Rafael", "Yannick", "Idris", "Bram", "Sander",
         "Oskar", "Jonas", "Milo", "Teo", "Aaron", "Ilan", "Dario", "Felix", "Leon", "Nils", "Ruben",
         "Hugo", "Emil", "Samu", "Tiago", "Malik", "Joel", "Arlo", "Kofi"]
LAST = ["Ferreira", "Lindqvist", "Okafor", "Varga", "Moreau", "Brandt", "Castellano", "Halvorsen",
        "Delacroix", "Novak", "Achterberg", "Quintero", "Mbeki", "Sørli", "Rautio", "Albrecht", "Ivanek",
        "Duarte", "Lemaire", "Kowalczyk", "Barros", "Nakamura", "Esposti", "Vandersteen", "Ortega",
        "Hollis", "Rydberg", "Santoro", "Adeyemi", "Kerrigan"]
NATIONS = ["Sampleland", "Northmark", "Costa Verde", "Eastvale", "Isla Brava", "Westerholm"]
CLUBS = [("Sample FC", "Sample League"), ("Northbridge United", "Sample League"),
         ("Rivermouth Athletic", "Sample League"), ("Porto Sereno", "Coastal League"),
         ("Valdora CF", "Coastal League"), ("Kingsford Rovers", "Northern League")]
BOOSTERS = ["Regista", "Aerial Block", "Speed", "Shooting", "Stealing", "Ball-carrying", "Defending"]

# archetype: positions (N / T), card position, playstyle, key stats, skills
ARCH = {
    "GK":  dict(N=["GK"], T=[], pos="GK", style=["Defensive Goalkeeper", "Offensive Goalkeeper"],
                key=dict(gk_awareness=84, gk_catching=80, gk_parrying=79, gk_reflexes=85, gk_reach=82,
                         jumping=72, kicking_power=72), base=45,
                skills=["GK Long Throw", "GK Penalty Saver", "GK High Punt", "Low Lofted Pass"]),
    "CB":  dict(N=["CB"], T=["DMF", "RB", "LB"], pos="CB", style=["Build Up", "Destroyer", "Extra Frontman"],
                key=dict(def_awareness=83, def_engagement=80, tackling=82, aggression=81, heading=79,
                         jumping=80, physical_contact=84, speed=75, acceleration=72), base=55,
                skills=["Interception", "Blocker", "Man Marking", "Aerial Superiority", "Sliding Tackle", "Heading"]),
    "FB":  dict(N=["LB", "RB"], T=["LMF", "RMF", "CB"], pos="LB",
                style=["Defensive Full-back", "Attacking Full-back", "Full-back Finisher"],
                key=dict(def_awareness=78, tackling=78, def_engagement=77, speed=84, acceleration=84,
                         stamina=84, lofted_pass=76, low_pass=74, ball_control=74), base=58,
                skills=["Interception", "Pinpoint Crossing", "Man Marking", "Sliding Tackle", "Track Back"]),
    "DMF": dict(N=["DMF"], T=["CMF", "CB"], pos="DMF", style=["Anchor Man", "Destroyer", "Orchestrator"],
                key=dict(def_awareness=82, tackling=81, def_engagement=80, aggression=80, low_pass=80,
                         lofted_pass=78, physical_contact=82, stamina=84), base=58,
                skills=["Interception", "Blocker", "Through Passing", "Man Marking", "Long-reach Tackle"]),
    "CMF": dict(N=["CMF"], T=["DMF", "AMF"], pos="CMF", style=["Box-to-Box", "Orchestrator", "Hole Player"],
                key=dict(low_pass=82, lofted_pass=80, ball_control=81, tight_possession=79, dribbling=76,
                         stamina=85, def_engagement=74, tackling=73), base=60,
                skills=["Through Passing", "One-touch Pass", "Interception", "Weighted Pass", "Long-range Shooting"]),
    "AMF": dict(N=["AMF"], T=["CMF", "SS"], pos="AMF", style=["Creative Playmaker", "Hole Player", "Classic No. 10"],
                key=dict(ball_control=84, dribbling=83, tight_possession=84, low_pass=82, finishing=76,
                         att_awareness=80, curl=78, acceleration=80, balance=82), base=55,
                skills=["Double Touch", "Through Passing", "Marseille Turn", "Long-range Curler", "One-touch Pass"]),
    "W":   dict(N=["LWF", "RWF"], T=["LMF", "RMF", "SS"], pos="LWF",
                style=["Prolific Winger", "Roaming Flank", "Cross Specialist"],
                key=dict(speed=88, acceleration=89, dribbling=84, ball_control=82, tight_possession=82,
                         finishing=78, balance=84, curl=78, att_awareness=78), base=55,
                skills=["Double Touch", "Scissors Feint", "Cut Behind & Turn", "Long-range Curler", "First-time Shot"]),
    "CF":  dict(N=["CF"], T=["SS"], pos="CF", style=["Goal Poacher", "Target Man", "Deep-lying Forward", "Fox in the Box"],
                key=dict(finishing=85, att_awareness=85, kicking_power=82, ball_control=80, speed=82,
                         acceleration=81, physical_contact=78, heading=74), base=55,
                skills=["First-time Shot", "Acrobatic Finishing", "Heading", "Long-range Shooting", "Chip Shot Control"]),
}
PLAN = ["GK"] * 5 + ["CB"] * 9 + ["FB"] * 8 + ["DMF"] * 6 + ["CMF"] * 8 + ["AMF"] * 6 + ["W"] * 10 + ["CF"] * 8


def clamp(v, lo=40, hi=99):
    return max(lo, min(hi, int(round(v))))


def make(i, arch_key, used_names):
    a = ARCH[arch_key]
    while True:
        name = f"{rng.choice(FIRST)} {rng.choice(LAST)}"
        if name not in used_names:
            break
    used_names.add(name)
    row = {c: "" for c in COLUMNS}
    row["name"] = name
    quality = rng.uniform(-6, 4)
    for attr in ATTRS:
        base = a["base"] + rng.uniform(-6, 8)
        if attr.startswith("gk_") and arch_key != "GK":
            base = 40
        row[attr] = clamp(a["key"].get(attr, base) + (quality + rng.uniform(-3, 3) if attr in a["key"] else 0))
    for p in a["N"]:
        row[p] = "N"
    for p in a["T"]:
        if rng.random() < 0.6:
            row[p] = "T"
    pos = a["pos"]
    if arch_key == "FB" and rng.random() < 0.5:
        pos = "RB"
    if arch_key == "W" and rng.random() < 0.5:
        pos = "RWF"
    nation = rng.choice(NATIONS)
    club, league = rng.choice(CLUBS)
    keyvals = [row[k] for k in a["key"]]
    row.update(
        wf_usage=rng.choice(["Rarely", "Occasionally", "Regularly"]),
        wf_accuracy=rng.choice(["Medium", "High", "Very High"]),
        form=rng.choice(["Inconsistent", "Standard", "Standard", "Unwavering"]),
        injury_resistance=rng.choice(["Medium", "High"]),
        position=pos, playstyle=rng.choice(a["style"]),
        overall=clamp(sum(keyvals) / len(keyvals) + 4, 70, 99),
        nationality=nation, league=league, team=club,
        height=rng.randint(184, 196) if arch_key in ("GK", "CB") else rng.randint(168, 188),
        weight=rng.randint(64, 88),
        strong_foot=rng.choice(["Right", "Right", "Left"]), age=rng.randint(19, 33),
        progression_points=rng.choice([0, 48, 56, 60, 62, 64, 66, 68]),
        player_id=str(9100000000000 + i),
        card_type=rng.choice(["Standard", "Epic", "Highlight", "Show Time"]),
        collection="Screenshot sample",
    )
    if rng.random() < 0.25:
        row["booster"] = rng.choice(BOOSTERS)
    for n, sk in enumerate(rng.sample(a["skills"], k=min(len(a["skills"]), rng.randint(2, 4))), 1):
        row[f"skill_{n}"] = sk
    if rng.random() < 0.5:
        tall = row["height"]
        row.update(arm_length=rng.randint(5, 9), shoulder_width=rng.randint(5, 9), neck_length=rng.randint(4, 8),
                   chest_measurement=rng.randint(5, 9), neck_size=rng.randint(6, 11), shoulder_height=rng.randint(4, 8),
                   leg_length=rng.randint(5, 10), thigh_size=rng.randint(5, 9), waist_size=rng.randint(5, 9),
                   arm_size=rng.randint(5, 9), calf_size=rng.randint(5, 9),
                   leg_coverage_radius=round(tall * 0.96 + rng.uniform(-4, 6), 1),
                   arm_coverage_radius=round(tall * 0.9 + rng.uniform(-4, 6), 1),
                   jumping_height=round(tall * 1.38 + rng.uniform(-6, 10), 1),
                   torso_collision=round(44 + (row["weight"] - 64) * 0.35 + rng.uniform(-2, 2), 1),
                   leg_length_based_height=tall)
    return row


def main():
    used = set()
    rows = [make(i, k, used) for i, k in enumerate(PLAN, 1)]
    # a second version of two cards, to show how versions are told apart
    for src in (rows[30], rows[52]):
        dup = dict(src)
        dup["name"] = src["name"] + " 2nd"
        dup["player_id"] = str(int(src["player_id"]) + 500)
        dup["progression_points"] = 66
        rows.append(dup)
    out_dir = os.path.join(ROOT, "Docs", "screenshots-data")
    os.makedirs(out_dir, exist_ok=True)
    path = os.path.join(out_dir, "sample_players.csv")
    with open(path, "w", newline="", encoding="utf-8") as f:
        w = csv.DictWriter(f, fieldnames=COLUMNS)
        w.writeheader()
        w.writerows(rows)
    print(f"wrote {len(rows)} fictional cards to {path}")


if __name__ == "__main__":
    main()
