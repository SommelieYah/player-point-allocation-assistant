# Phase B3 skills + First 23 hybrid preference

## First 23 — `preferAlsoRoles` (settings)

File: `efp/Settings/first23_slots.json`

```json
{
  "comment": "...",
  "slots": [
    {
      "role": "DMF-Def-Sub",
      "count": 1,
      "preferAlsoRoles": ["CB", "CB-Sub"],
      "preferAlsoBoost": 12
    }
  ]
}
```

- When ranking DMF-Def-Sub, players who also appear in the CB / CB-Sub pools under the same filters get **+preferAlsoBoost** fit points.
- Default seed includes DMF-Def-Sub → CB, CB-Sub with boost 12.
- Edit JSON and rebuild First 23 to change dual-role rules for any seat.

## Phase B3 skill floors (max with body)

| Skill | Effect | Roles |
|-------|--------|--------|
| Phenomenal Finishing | Balance −4; finishing toward ≤85 | Strikers / AMF-CMF-SS |
| Acrobatic Finishing | TP −3; Balance −3 | CF/SS |
| Bullet Header | heading toward ≤82 | CB, CF-Trgt |
| Aerial Fort | heading −3; DA −3 | CB, DMF-Def |
| Long-reach Tackle | tackling −3 | Def core |
| Dipping/Knuckle Shot | KP −4 | Strikers / AMF family |
| Rising Shot | finishing toward ≤84 | AMF/CMF |
| Low Lofted Pass | lofted toward ≤82 | any |
| Acrobatic Clearance | Balance −3 | CB |
| Fighting Spirit | PC −2 (plus existing stamina) | starters |

Still `max(body, skill)` per attribute.
