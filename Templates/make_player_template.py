"""Builds "Player template.xlsx" and "Player template.csv" (blank player file with fake samples).

Run from anywhere (needs openpyxl:  pip install openpyxl):
    python3 -I make_player_template.py
Outputs are written next to this script. Re-run after changing the columns below, then commit
both generated files. PlayerFileTemplateTests checks the planner loads them.
"""
import csv
import datetime
import os

from openpyxl import Workbook
from openpyxl.styles import Alignment, Font, PatternFill
from openpyxl.utils import get_column_letter

HERE = os.path.dirname(os.path.abspath(__file__))

POSITIONS = ["GK", "CB", "LB", "RB", "DMF", "CMF", "LMF", "RMF", "AMF", "LWF", "RWF", "SS", "CF"]
ATTRS = [
    "att_awareness", "ball_control", "dribbling", "tight_possession", "low_pass", "lofted_pass",
    "finishing", "heading", "set_piece", "curl", "def_awareness", "def_engagement", "tackling",
    "aggression", "gk_awareness", "gk_catching", "gk_parrying", "gk_reflexes", "gk_reach",
    "speed", "acceleration", "kicking_power", "jumping", "physical_contact", "balance", "stamina",
]
CARD = [
    "wf_usage", "wf_accuracy", "form", "injury_resistance", "position", "playstyle", "playstyle_d",
    "overall", "nationality", "league", "team", "height", "weight", "strong_foot", "age",
    "progression_points", "player_id", "card_type", "collection", "booster",
]
SKILLS = [f"skill_{i}" for i in range(1, 11)] + [f"add_skill_{i}" for i in range(1, 6)]
BODY = [
    "arm_length", "shoulder_width", "neck_length", "chest_measurement", "neck_size", "shoulder_height",
    "leg_length", "thigh_size", "waist_size", "arm_size", "calf_size",
    "leg_coverage_radius", "arm_coverage_radius", "jumping_height", "torso_collision",
    "leg_length_based_height",
]
COLUMNS = ["name"] + POSITIONS + ATTRS + CARD + SKILLS + BODY


def stats(base, **over):
    """All 26 attributes at `base`, with overrides."""
    d = {a: base for a in ATTRS}
    d.update(over)
    return d


# Clearly fake sample cards (one row per card)
SAMPLES = [
    dict(name="Sample Goalkeeper", GK="N",
         **stats(45, gk_awareness=84, gk_catching=80, gk_parrying=79, gk_reflexes=85, gk_reach=82,
                 low_pass=62, lofted_pass=64, jumping=72, kicking_power=70, speed=55, acceleration=56,
                 stamina=60, physical_contact=70, balance=60),
         wf_usage="Rarely", wf_accuracy="Medium", form="Standard", injury_resistance="Medium",
         position="GK", playstyle="Defensive Goalkeeper", overall=86, nationality="Sampleland",
         league="Sample League", team="Sample FC", height=191, weight=86, strong_foot="Right", age=29,
         progression_points=48, player_id="9000000000001",
         skill_1="GK Long Throw", skill_2="GK Penalty Saver"),
    dict(name="Sample Centre-Back", CB="N", DMF="T", RB="T",
         **stats(55, def_awareness=83, def_engagement=80, tackling=82, aggression=81, heading=79,
                 jumping=80, physical_contact=84, speed=75, acceleration=72, stamina=78, balance=66,
                 low_pass=70, lofted_pass=68, ball_control=68),
         wf_usage="Occasionally", wf_accuracy="High", form="Unwavering", injury_resistance="High",
         position="CB", playstyle="Build Up", playstyle_d="Deep Defender", overall=85,
         nationality="Sampleland", league="Sample League", team="Sample FC", height=190, weight=84,
         strong_foot="Right", age=27, progression_points=60, player_id="9000000000002",
         booster="Aerial Block",
         skill_1="Interception", skill_2="Blocker", skill_3="Man Marking", skill_4="Aerial Superiority",
         arm_length=8, shoulder_width=9, neck_length=6, chest_measurement=8, neck_size=10, shoulder_height=7,
         leg_length=9, thigh_size=8, waist_size=7, arm_size=8, calf_size=8,
         leg_coverage_radius=183.5, arm_coverage_radius=172.0, jumping_height=268.4, torso_collision=53.1,
         leg_length_based_height=191),
    dict(name="Sample Midfielder", CMF="N", DMF="N", AMF="T",
         **stats(60, low_pass=82, lofted_pass=80, ball_control=80, tight_possession=78, dribbling=74,
                 def_awareness=72, def_engagement=74, tackling=72, aggression=74, stamina=84,
                 speed=74, acceleration=75, physical_contact=76, balance=74, curl=70, finishing=68),
         wf_usage="Regularly", wf_accuracy="High", form="Standard", injury_resistance="Medium",
         position="CMF", playstyle="Box-to-Box", overall=84, nationality="Sampleland",
         league="Sample League", team="Example United", height=181, weight=76, strong_foot="Right",
         age=25, progression_points=64, player_id="9000000000003",
         skill_1="Through Passing", skill_2="Interception", skill_3="One-touch Pass"),
    dict(name="Sample Winger", LWF="N", RWF="N", LMF="T", SS="T",
         **stats(50, dribbling=85, ball_control=83, tight_possession=84, speed=88, acceleration=89,
                 balance=85, finishing=76, curl=80, low_pass=74, lofted_pass=70, att_awareness=78,
                 stamina=76, physical_contact=60, kicking_power=74),
         wf_usage="Rarely", wf_accuracy="Medium", form="Inconsistent", injury_resistance="Low",
         position="LWF", playstyle="Prolific Winger", overall=85, nationality="Sampleland",
         league="Sample League", team="Example United", height=172, weight=65, strong_foot="Right",
         age=22, progression_points=66, player_id="9000000000004",
         skill_1="Double Touch", skill_2="Cut Behind & Turn", skill_3="Long-range Curler"),
    dict(name="Sample Striker", CF="N", SS="T",
         **stats(52, att_awareness=86, finishing=86, kicking_power=84, heading=78, ball_control=80,
                 dribbling=76, tight_possession=74, speed=82, acceleration=81, physical_contact=82,
                 balance=72, jumping=78, stamina=74, low_pass=70, curl=68),
         wf_usage="Occasionally", wf_accuracy="High", form="Standard", injury_resistance="Medium",
         position="CF", playstyle="Goal Poacher", overall=86, nationality="Sampleland",
         league="Sample League", team="Sample FC", height=186, weight=81, strong_foot="Left",
         age=26, progression_points=58, player_id="9000000000005",
         skill_1="First-time Shot", skill_2="Heading", skill_3="Acrobatic Finishing",
         arm_length=7, shoulder_width=8, neck_length=6, chest_measurement=8, neck_size=9, shoulder_height=6,
         leg_length=8, thigh_size=8, waist_size=7, arm_size=7, calf_size=7,
         leg_coverage_radius=176.2, arm_coverage_radius=165.0, jumping_height=259.8, torso_collision=51.4,
         leg_length_based_height=186),
]

# Columns sheet: Column | Required? | What it means | Example / allowed values
ATTR_NAMES = {
    "att_awareness": "Attacking Awareness", "ball_control": "Ball Control", "dribbling": "Dribbling",
    "tight_possession": "Tight Possession", "low_pass": "Low Pass", "lofted_pass": "Lofted Pass",
    "finishing": "Finishing", "heading": "Heading", "set_piece": "Set Piece Taking", "curl": "Curl",
    "def_awareness": "Defensive Awareness", "def_engagement": "Defensive Engagement", "tackling": "Tackling",
    "aggression": "Aggression", "gk_awareness": "GK Awareness", "gk_catching": "GK Catching",
    "gk_parrying": "GK Parrying", "gk_reflexes": "GK Reflexes", "gk_reach": "GK Reach", "speed": "Speed",
    "acceleration": "Acceleration", "kicking_power": "Kicking Power", "jumping": "Jumping",
    "physical_contact": "Physical Contact", "balance": "Balance", "stamina": "Stamina",
}
BOOSTERS = ("Accuracy, Aerial, Aerial Block, Agility, Balancer, Ball Protection, Ball-carrying, Breakthrough, "
            "Counter, Crossing, Defending, Duelling, Fantasista, Free-kick Taking, Goalkeeping, Hard Worker, "
            "Off the Ball, Offence Creator, Passing, Physicality, Rebuilding, Regista, Saving, Shooting, "
            "Shutdown, Stealing, Strength, Striker's Instinct, Technique")
BODY_NAMES = {
    "arm_length": "Arm Length", "shoulder_width": "Shoulder Width", "neck_length": "Neck Length",
    "chest_measurement": "Chest Measurement", "neck_size": "Neck Size", "shoulder_height": "Shoulder Height",
    "leg_length": "Leg Length", "thigh_size": "Thigh Size", "waist_size": "Waist Size",
    "arm_size": "Arm Size", "calf_size": "Calf Size",
}
PHYSICS = {
    "leg_coverage_radius": ("Leg Coverage Radius", "e.g. 166.0"),
    "arm_coverage_radius": ("Arm Coverage Radius", "e.g. 156.3"),
    "jumping_height": ("Jumping Height", "e.g. 246.6"),
    "torso_collision": ("Torso Collision", "e.g. 48.2"),
    "leg_length_based_height": ("Leg Length Based Height", "e.g. 172"),
}


def columns_sheet_rows():
    rows = [
        ("name", "Yes", "The card's name as you want it shown. Rows without a name are skipped. "
         "Add 1st/2nd/3rd etc. to tell versions of the same player apart.", "Sample Striker 2nd"),
    ]
    for p in POSITIONS:
        rows.append((p, "Yes (at least one per card)",
                     f"Can the card play {p}? A card only appears in the role tables for positions marked here.",
                     "N = natural, T = trainable, blank = no"))
    for a in ATTRS:
        rows.append((a, "Yes", f"{ATTR_NAMES[a]}: the card's BASE value, before any training points or boosters. "
                     "A missing or blank value is treated as 40.", "40-99"))
    rows += [
        ("wf_usage", "Optional", "Weak foot usage. Used by attribute rules.",
         "Almost Never, Rarely, Occasionally, Regularly (or 1-4)"),
        ("wf_accuracy", "Optional", "Weak foot accuracy. Used by attribute rules.", "Low, Medium, High, Very High (or 1-4)"),
        ("form", "Optional", "Form. Used by attribute rules.", "Inconsistent, Standard, Unwavering (or 1-3)"),
        ("injury_resistance", "Optional", "Injury resistance. Used by attribute rules.", "Low, Medium, High (or 1-3)"),
        ("position", "Recommended", "The position printed on the card (marked with a star in the Overview).",
         "CF, LWF, CB, GK ..."),
        ("playstyle", "Recommended", "Attacking/main playing style. Some roles prefer certain styles (Fit); "
         "also used by the Style filter.", "Goal Poacher, Prolific Winger, Box-to-Box ..."),
        ("playstyle_d", "Optional", "Defensive playing style, if the card has one.", "Deep Defender, Press Back ..."),
        ("overall", "Optional", "The card's overall rating. Only used to break ties.", "86"),
        ("nationality", "Optional", "Shown in the table and used by filters / First 23 setup.", "England"),
        ("league", "Optional", "Shown in the table and used by filters / First 23 setup.", "English League"),
        ("team", "Optional", "Club. Shown in the table and used by filters / First 23 setup.", "Arsenal FC"),
        ("height", "Recommended", "Height in cm. Used by the body bonus in Fit, the threat check and attribute rules.",
         "172"),
        ("weight", "Optional", "Weight in kg. Used by attribute rules.", "63"),
        ("strong_foot", "Recommended", "Stronger foot. Wingers get a small Fit bonus when cutting in on their "
         "stronger foot.", "Left or Right"),
        ("age", "Optional", "Age. Used by attribute rules.", "32"),
        ("progression_points", "Yes", "Progression points available to spend at max level. 0 or blank means "
         "the planner has nothing to allocate.", "48-70 for most cards"),
        ("player_id", "Yes (unique)", "The card's ID. Your shortlist and First 23 remember players by it, so every "
         "card needs a different one. Only the digits are used. Keep this column formatted as TEXT in Excel, "
         "otherwise long IDs turn into 5.5E+13 and lose digits.", "92000000003039"),
        ("card_type", "Optional", "Free text for your own reference.", "Epic, Highlight ..."),
        ("collection", "Optional", "Free text for your own reference.", "Big Time ..."),
        ("booster", "Optional", "The card's booster. Adds +1 in matches to each of its four attributes "
         "(after the 99 cap). Leave the attribute columns at their base values. Blank = none; two boosters "
         "can go in one cell separated by a comma.", BOOSTERS),
    ]
    for i in range(1, 11):
        rows.append((f"skill_{i}", "Optional", "A skill the card has, using the in-game skill name. "
                     "Required skills for a role and skill-based target cuts depend on these.",
                     "Interception, Double Touch, First-time Shot ..."))
    for i in range(1, 6):
        rows.append((f"add_skill_{i}", "Optional", "Additional skills you have added to the card (skill tokens).",
                     "Blocker, Through Passing ..."))
    for k, v in BODY_NAMES.items():
        rows.append((k, "Optional", f"Player model: {v}. Leave blank if you don't have it.", "1-15, e.g. 7"))
    for k, (n, ex) in PHYSICS.items():
        rows.append((k, "Optional", f"Physics: {n}. Lowers some role targets for the right physique (body "
                     "profiles) and adds to Fit. If blank, those body bonuses simply don't apply.", ex))
    rows.append(("joined (not in the template)", "Optional",
                 "Advanced: if any card has a value here, cards with this column blank count as New for the "
                 "New / Not New filter. Names starting with NEW also count as new.", "any text"))
    return rows


READ_ME = [
    "How to use this file",
    "1. Fill in one row per card. Delete the Sample rows once you have added your own.",
    "2. Keep the header row (row 1) exactly as it is. You can leave optional columns blank.",
    "3. Enter each attribute at the card's BASE value, before training points or boosters.",
    "4. Mark the positions a card can play with N (natural) or T (trainable) under GK ... CF.",
    "5. Keep player_id formatted as Text so Excel doesn't turn long IDs into 5.5E+13.",
    "6. Save it as .xlsx (or .ods / .csv) in the planner's Imports folder, with your own file name "
    "(not 'Player template', which the planner ignores).",
    "7. The planner loads the newest player file in Imports when it starts (or click Reload).",
    "The 'Columns' sheet explains every column.",
]


def write_xlsx(path):
    wb = Workbook()
    ws = wb.active
    ws.title = "Players"
    ws.append(COLUMNS)
    pid_col = COLUMNS.index("player_id") + 1
    for s in SAMPLES:
        ws.append([s.get(c, None) for c in COLUMNS])
    # player_id as text (never 5.5E+13)
    for r in range(1, ws.max_row + 1):
        cell = ws.cell(row=r, column=pid_col)
        if cell.value is not None:
            cell.value = str(cell.value)
        cell.number_format = "@"
    for r in range(len(SAMPLES) + 2, 501):        # empty rows ready for typing: also text
        ws.cell(row=r, column=pid_col).number_format = "@"
    head_fill = PatternFill("solid", fgColor="1B1E29")
    for i, c in enumerate(COLUMNS, start=1):
        h = ws.cell(row=1, column=i)
        h.font = Font(bold=True, color="E4E4E7")
        h.fill = head_fill
        h.alignment = Alignment(horizontal="center")
        width = 22 if c == "name" else 16 if c in ("player_id", "playstyle", "playstyle_d", "team", "league",
                                                     "nationality", "booster", "injury_resistance") \
            else 14 if c.startswith(("skill_", "add_skill_")) or c in BODY or c in CARD else 6 if c in POSITIONS else 9
        ws.column_dimensions[get_column_letter(i)].width = width
    ws.freeze_panes = "B2"

    cs = wb.create_sheet("Columns")
    cs.append(["Column", "Required?", "What it means", "Example / allowed values"])
    for row in columns_sheet_rows():
        cs.append(list(row))
    for i, w in enumerate((26, 22, 90, 60), start=1):
        cs.column_dimensions[get_column_letter(i)].width = w
    for cell in cs[1]:
        cell.font = Font(bold=True)
    for row in cs.iter_rows(min_row=2):
        for cell in row:
            cell.alignment = Alignment(wrap_text=True, vertical="top")
    cs.freeze_panes = "A2"

    rm = wb.create_sheet("Read me")
    for line in READ_ME:
        rm.append([line])
    rm["A1"].font = Font(bold=True, size=13)
    rm.column_dimensions["A"].width = 110

    fixed = datetime.datetime(2026, 1, 1)
    wb.properties.created = fixed
    wb.properties.modified = fixed
    wb.properties.creator = "eFootball Progression Planner"
    wb.save(path)


def write_csv(path):
    with open(path, "w", newline="", encoding="utf-8") as f:
        w = csv.writer(f)
        w.writerow(COLUMNS)
        for s in SAMPLES:
            w.writerow(["" if s.get(c) is None else s.get(c) for c in COLUMNS])


if __name__ == "__main__":
    write_xlsx(os.path.join(HERE, "Player template.xlsx"))
    write_csv(os.path.join(HERE, "Player template.csv"))
    print(f"Wrote {len(COLUMNS)} columns, {len(SAMPLES)} sample cards.")
