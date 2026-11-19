"""Builds eFootballProgressionPlanner.Tests/Fixtures/players_sample.xls from the invented test squad.

The first 7 cards of Fixtures/players_invented.csv in an old-style Excel (.xls) file, the way Excel
saves them: numbers in number cells (so card 1's 15-digit player_id is a number), except card 2's
player_id, which is stored as text, plus a second sheet that the planner must ignore.
Needs xlwt (pip install xlwt); run after Tools/make_test_squad.py:
    python3 -I Tools/make_test_xls.py
"""
import csv
import os

import xlwt

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FIX = os.path.join(ROOT, "eFootballProgressionPlanner.Tests", "Fixtures")
ROWS = 7          # cards (PlayerFileImportTests.SampleRows)
TEXT_ID_ROW = 2   # 1-based card whose player_id is text (PlayerFileImportTests.TextIdRow)

with open(os.path.join(FIX, "players_invented.csv"), encoding="utf-8") as f:
    table = list(csv.reader(f))[: ROWS + 1]

book = xlwt.Workbook(encoding="utf-8")
sheet = book.add_sheet("Players")
id_col = table[0].index("player_id")
for r, row in enumerate(table):
    for c, value in enumerate(row):
        if r > 0 and not (r == TEXT_ID_ROW and c == id_col) and value.strip():
            try:
                sheet.write(r, c, float(value))
                continue
            except ValueError:
                pass
        sheet.write(r, c, value)
notes = book.add_sheet("Notes")
notes.write(0, 0, "name")
notes.write(1, 0, "Should Not Load")
book.save(os.path.join(FIX, "players_sample.xls"))
print("wrote", os.path.join(FIX, "players_sample.xls"))
