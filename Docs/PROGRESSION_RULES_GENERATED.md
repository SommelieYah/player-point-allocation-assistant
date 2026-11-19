# Progression rules — generated tables

Generated 2026-11-08 by `Docs/tools/dump_rules.fsx` from the built engine. **Do not edit by hand** — regenerate instead.
Explanations, rule definitions and known issues live in [PROGRESSION_RULES_REFERENCE.md](PROGRESSION_RULES_REFERENCE.md).

Manager boost at generation time: **3** (SoftCap trained 92, HardCap trained 96). Floors below are **base in-match** values from `GetPriorityFloors`.

## 1. Role floors (base, in-match)

| Role | Family | Attacking (no Defending) | Affinity column | S | A | B | Required skills |
|---|---|---|---|---|---|---|---|
| GK | Gk |  | GK | gk_awareness 95, gk_reflexes 90, gk_reach 90 | gk_catching 85, gk_parrying 85 | — |  |
| GK-Sub | Gk |  | GK | gk_awareness 95, gk_reflexes 90, gk_reach 90 | gk_catching 85, gk_parrying 85 | — |  |
| CB | Defence |  | CB | def_awareness 95, tackling 90 | heading 89, physical_contact 85, acceleration 88 | speed 90, aggression 85 | Interception, Blocker, Aerial Superiority, Man Marking |
| CB-Sub | Defence |  | CB | def_awareness 95, tackling 90 | heading 89, physical_contact 85, acceleration 88 | speed 90, aggression 85 | Interception, Blocker, Aerial Superiority, Man Marking |
| LB-Def | Defence |  | LB | def_awareness 90, tackling 90 | acceleration 88, def_engagement 85 | physical_contact 85, heading 89, speed 90 | Interception, Man Marking, Sliding Tackle, One-touch Pass |
| LB-Def-Sub | Defence |  | LB | def_awareness 95, tackling 90 | acceleration 88, def_engagement 85 | physical_contact 85, heading 89, speed 90 | Interception, Man Marking, Sliding Tackle, One-touch Pass |
| RB-Def | Defence |  | RB | def_awareness 90, tackling 90 | acceleration 88, def_engagement 85 | physical_contact 85, heading 89, speed 90 | Interception, Man Marking, Sliding Tackle, One-touch Pass |
| RB-Def-Sub | Defence |  | RB | def_awareness 95, tackling 90 | acceleration 88, def_engagement 85 | physical_contact 85, heading 89, speed 90 | Interception, Man Marking, Sliding Tackle, One-touch Pass |
| LMF-Def | Defence |  | LMF | def_awareness 95, tackling 90 | speed 90, acceleration 88 | heading 89, physical_contact 85 | Interception, Blocker, Man Marking, Aerial Superiority |
| LMF-Def-Sub | Defence |  | LMF | def_awareness 95, tackling 90 | speed 90, acceleration 88 | heading 89, physical_contact 85 | Interception, Blocker, Man Marking, Aerial Superiority |
| RMF-Def | Defence |  | RMF | def_awareness 95, tackling 90 | speed 90, acceleration 88 | heading 89, physical_contact 85 | Interception, Blocker, Man Marking, Aerial Superiority |
| RMF-Def-Sub | Defence |  | RMF | def_awareness 95, tackling 90 | speed 90, acceleration 88 | heading 89, physical_contact 85 | Interception, Blocker, Man Marking, Aerial Superiority |
| LMF-Drib | Attack | yes | LMF | ball_control 86, dribbling 90, tight_possession 90 | balance 89, physical_contact 89, acceleration 90 | speed 90, low_pass 82, lofted_pass 82 | Double Touch, One-touch Pass, Through Passing, Outside Curler |
| LMF-Drib-Sub | Attack | yes | LMF | ball_control 86, dribbling 91, tight_possession 90 | acceleration 90, balance 89, physical_contact 89 | speed 90, att_awareness 85, finishing 80 | Double Touch, One-touch Pass, Through Passing, Outside Curler |
| RMF-Drib | Attack | yes | RMF | ball_control 86, dribbling 90, tight_possession 90 | balance 89, physical_contact 89, acceleration 90 | speed 90, low_pass 82, lofted_pass 82 | Double Touch, One-touch Pass, Through Passing, Outside Curler |
| RMF-Drib-Sub | Attack | yes | RMF | ball_control 86, dribbling 91, tight_possession 90 | acceleration 90, balance 89, physical_contact 89 | speed 90, att_awareness 85, finishing 80 | Double Touch, One-touch Pass, Through Passing, Outside Curler |
| DMF-Def | Defence |  | DMF | def_awareness 90, tackling 88 | acceleration 88, def_engagement 85, aggression 85 | physical_contact 85 | Interception, Man Marking, Blocker, One-touch Pass |
| DMF-Def-Sub | Defence |  | DMF | def_awareness 95, tackling 90 | acceleration 88, def_engagement 85, aggression 85 | physical_contact 85 | Interception, Man Marking, Blocker, One-touch Pass |
| DMF-Pivot | Defence |  | DMF | def_awareness 92, tackling 90 | heading 89, physical_contact 85, def_engagement 85 | acceleration 88 | Interception, Man Marking, Blocker, Aerial Superiority |
| DMF-Pivot-Sub | Defence |  | DMF | def_awareness 95, tackling 90 | heading 89, physical_contact 85, def_engagement 85 | acceleration 88, speed 90 | Interception, Man Marking, Blocker, Aerial Superiority |
| DMF-Launch | Defence |  | DMF | def_awareness 90, lofted_pass 88 | low_pass 85 | acceleration 88, physical_contact 85, ball_control 82 | Through Passing, One-touch Pass, Weighted Pass, Interception |
| DMF-Launch-Sub | Defence |  | DMF | def_awareness 95, lofted_pass 90 | low_pass 85 | acceleration 88, physical_contact 85, ball_control 82 | Through Passing, One-touch Pass, Weighted Pass, Interception |
| DMF | Defence |  | DMF | def_awareness 90, tackling 88 | acceleration 88 | physical_contact 85 | Interception, Man Marking, Blocker, One-touch Pass |
| DMF-Sub | Defence |  | DMF | def_awareness 95, tackling 90 | acceleration 88 | physical_contact 85 | Interception, Man Marking, Blocker, One-touch Pass |
| LB-Off | Attack | yes | LB | acceleration 90, speed 90 | ball_control 92, lofted_pass 85 | tight_possession 86 | One-touch Pass, Through Passing, Pinpoint Crossing, Outside Curler |
| LB-Off-Sub | Attack | yes | LB | acceleration 90, speed 90 | ball_control 92, lofted_pass 90 | tight_possession 86 | One-touch Pass, Through Passing, Pinpoint Crossing, Outside Curler |
| RB-Off | Attack | yes | RB | acceleration 90, speed 90 | ball_control 92, lofted_pass 85 | tight_possession 86 | One-touch Pass, Through Passing, Pinpoint Crossing, Outside Curler |
| RB-Off-Sub | Attack | yes | RB | acceleration 90, speed 90 | ball_control 92, lofted_pass 90 | tight_possession 86 | One-touch Pass, Through Passing, Pinpoint Crossing, Outside Curler |
| CMF | Mid |  | CMF | def_awareness 88, tackling 85 | low_pass 85, lofted_pass 85 | acceleration 88, ball_control 92 | One-touch Pass, Through Passing, Outside Curler, Interception |
| CMF-Sub | Mid |  | CMF | acceleration 90, aggression 92 | low_pass 85, lofted_pass 85 | speed 90, ball_control 92 | One-touch Pass, Through Passing, Outside Curler, Interception |
| AMF | Attack | yes | AMF | acceleration 90 | ball_control 92 | speed 85, finishing 85 | Double Touch, One-touch Pass, Through Passing, Long-range Shooting |
| AMF-Sub | Attack | yes | AMF | acceleration 90 | ball_control 92 | speed 90, finishing 85 | Super-Sub, Double Touch, One-touch Pass, Through Passing |
| AMF-Pass | Attack | yes | AMF | low_pass 90, lofted_pass 88 | ball_control 90 | balance 85, finishing 80 | One-touch Pass, Through Passing, Outside Curler, Double Touch |
| AMF-Pass-Sub | Attack | yes | AMF | low_pass 90, lofted_pass 90 | ball_control 90 | finishing 85, acceleration 88 | Super-Sub, One-touch Pass, Through Passing, Outside Curler |
| AMF-Drib | Attack | yes | AMF | ball_control 86, dribbling 90, tight_possession 90 | balance 89, physical_contact 89, acceleration 90 | speed 90, att_awareness 85, low_pass 82 | Double Touch, Marseille Turn, First-time Shot, One-touch Pass |
| AMF-Drib-Sub | Attack | yes | AMF | ball_control 86, dribbling 91, tight_possession 90 | acceleration 90, balance 89, physical_contact 89 | speed 90, finishing 85, att_awareness 88 | Super-Sub, Double Touch, Marseille Turn, First-time Shot |
| AMF-Speed | Attack | yes | AMF | acceleration 90, finishing 88 | speed 90, ball_control 88 | tight_possession 85, balance 85, physical_contact 80 | First-time Shot, Long-range Shooting, Through Passing, Double Touch |
| AMF-Speed-Sub | Attack | yes | AMF | acceleration 90, finishing 90 | speed 90, ball_control 88 | tight_possession 86, balance 88, physical_contact 80 | Super-Sub, First-time Shot, Long-range Shooting, Through Passing |
| LWF-Cut | Attack | yes | LWF | acceleration 90 | speed 90, ball_control 92 | curl 85, finishing 85 | Double Touch, Long Range Curler, First-time Shot, Long-range Shooting |
| LWF-Cut-Sub | Attack | yes | LWF | acceleration 90 | speed 90, ball_control 92 | curl 85, finishing 85 | Super-Sub, Double Touch, Long Range Curler, First-time Shot |
| RWF-Cut | Attack | yes | RWF | acceleration 90 | speed 90, ball_control 92 | curl 85, finishing 85 | Double Touch, Long Range Curler, First-time Shot, Long-range Shooting |
| RWF-Cut-Sub | Attack | yes | RWF | acceleration 90 | speed 90, ball_control 92 | curl 85, finishing 85 | Super-Sub, Double Touch, Long Range Curler, First-time Shot |
| LWF-Inside | Attack | yes | LWF | dribbling 90, acceleration 90 | finishing 90, curl 85, tight_possession 86 | ball_control 86, balance 89, speed 90 | Long Range Curler, Double Touch, Long-range Shooting, Phenomenal Finishing |
| LWF-Inside-Sub | Attack | yes | LWF | dribbling 90, acceleration 90 | finishing 90, curl 85, tight_possession 86 | ball_control 86, balance 89, speed 90 | Super-Sub, Long Range Curler, Double Touch, Long-range Shooting |
| RWF-Inside | Attack | yes | RWF | dribbling 90, acceleration 90 | finishing 90, curl 85, tight_possession 86 | ball_control 86, balance 89, speed 90 | Long Range Curler, Double Touch, Long-range Shooting, Phenomenal Finishing |
| RWF-Inside-Sub | Attack | yes | RWF | dribbling 90, acceleration 90 | finishing 90, curl 85, tight_possession 86 | ball_control 86, balance 89, speed 90 | Super-Sub, Long Range Curler, Double Touch, Long-range Shooting |
| LWF-Cross | Attack | yes | LWF | acceleration 90, speed 90 | lofted_pass 90, ball_control 92 | curl 85 | Pinpoint Crossing, Outside Curler, One-touch Pass, Double Touch |
| LWF-Cross-Sub | Attack | yes | LWF | acceleration 90, speed 90 | lofted_pass 90, ball_control 92 | curl 85 | Super-Sub, Pinpoint Crossing, Outside Curler, One-touch Pass |
| RWF-Cross | Attack | yes | RWF | acceleration 90, speed 90 | lofted_pass 90, ball_control 92 | curl 85 | Pinpoint Crossing, Outside Curler, One-touch Pass, Double Touch |
| RWF-Cross-Sub | Attack | yes | RWF | acceleration 90, speed 90 | lofted_pass 90, ball_control 92 | curl 85 | Super-Sub, Pinpoint Crossing, Outside Curler, One-touch Pass |
| SS | Attack | yes | SS | acceleration 90 | speed 90, ball_control 92 | balance 90, finishing 85 | Double Touch, First-time Shot, One-touch Pass, Long-range Shooting |
| SS-Sub | Attack | yes | SS | acceleration 90 | speed 90, ball_control 92 | balance 90, finishing 90 | Super-Sub, Double Touch, First-time Shot, One-touch Pass |
| CF-Pace | Attack | yes | CF | att_awareness 90, finishing 90, acceleration 90 | speed 90, ball_control 86, dribbling 85 | physical_contact 80 | First-time Shot, Double Touch, Long-range Shooting, Long Range Curler |
| CF-Pace-Sub | Attack | yes | CF | att_awareness 90, finishing 90, acceleration 90 | speed 90, ball_control 86, dribbling 85 | physical_contact 80 | Super-Sub, First-time Shot, Double Touch, Long-range Shooting |
| CF-Trgt | Attack | yes | CF | heading 89, physical_contact 85 | att_awareness 90, finishing 90, ball_control 86 | balance 85 | First-time Shot, Heading, Aerial Superiority, Long Range Curler |
| CF-Trgt-Sub | Attack | yes | CF | heading 89, physical_contact 85 | att_awareness 90, finishing 90, ball_control 86 | balance 85 | Super-Sub, First-time Shot, Heading, Aerial Superiority |
| CF-Drib | Attack | yes | CF | dribbling 90, tight_possession 90, acceleration 90 | finishing 90, balance 89, speed 90, ball_control 86 | physical_contact 85, att_awareness 90, curl 80 | Double Touch, Sole Control, First-time Shot, Long Range Curler |
| CF-Drib-Sub | Attack | yes | CF | dribbling 90, tight_possession 90, acceleration 90 | finishing 90, balance 89, speed 90, ball_control 86 | physical_contact 85, att_awareness 90, curl 80 | Super-Sub, Double Touch, Sole Control, First-time Shot |
| CF-Bal | Attack | yes | CF | balance 95, finishing 90, ball_control 86 | balance 95, tight_possession 90, physical_contact 89 | dribbling 90, att_awareness 90, acceleration 90 | First-time Shot, Double Touch, Long-range Shooting, Long Range Curler |
| CF-Bal-Sub | Attack | yes | CF | balance 95, finishing 90, ball_control 86 | balance 95, acceleration 90, tight_possession 90 | dribbling 91, physical_contact 89, att_awareness 90 | Super-Sub, First-time Shot, Double Touch, Long-range Shooting |

## 2. Score weights and residual sinks

Weights before playstyle multipliers. S share 55, A 30, B 12 (split equally inside each band; an attribute in two bands gets both shares), residual-only sinks share 7.

| Role | Weights (sum ≈ 104) | Residual sink attributes |
|---|---|---|
| GK | gk_awareness 23.6, gk_reflexes 23.6, gk_reach 23.6, gk_catching 13.1, gk_parrying 13.1, jumping 3.1 | gk_awareness, gk_reflexes, gk_reach, jumping, gk_catching, gk_parrying |
| GK-Sub | gk_awareness 23.6, gk_reflexes 23.6, gk_reach 23.6, gk_catching 13.1, gk_parrying 13.1, jumping 3.1 | gk_awareness, gk_reflexes, gk_reach, jumping, gk_catching, gk_parrying |
| CB | def_awareness 22.2, tackling 22.2, heading 12.3, physical_contact 12.3, acceleration 12.3, speed 4.9, aggression 4.9, jumping 3.0, def_engagement 3.0, lofted_pass 3.0 | jumping, physical_contact, def_awareness, def_engagement, tackling, aggression, speed, acceleration, heading, lofted_pass |
| CB-Sub | def_awareness 22.2, tackling 22.2, heading 12.3, physical_contact 12.3, acceleration 12.3, speed 4.9, aggression 4.9, jumping 3.0, def_engagement 3.0, lofted_pass 3.0 | jumping, physical_contact, def_awareness, def_engagement, tackling, aggression, speed, acceleration, heading, lofted_pass |
| LB-Def | def_awareness 23.9, tackling 23.9, acceleration 13.3, def_engagement 13.3, physical_contact 5.3, heading 5.3, speed 5.3, aggression 3.2, jumping 3.2, lofted_pass 3.2 | physical_contact, def_awareness, def_engagement, tackling, aggression, speed, acceleration, heading, jumping, lofted_pass |
| LB-Def-Sub | def_awareness 23.9, tackling 23.9, acceleration 13.3, def_engagement 13.3, physical_contact 5.3, heading 5.3, speed 5.3, aggression 3.2, jumping 3.2, lofted_pass 3.2 | physical_contact, def_awareness, def_engagement, tackling, aggression, speed, acceleration, heading, jumping, lofted_pass |
| RB-Def | def_awareness 23.9, tackling 23.9, acceleration 13.3, def_engagement 13.3, physical_contact 5.3, heading 5.3, speed 5.3, aggression 3.2, jumping 3.2, lofted_pass 3.2 | physical_contact, def_awareness, def_engagement, tackling, aggression, speed, acceleration, heading, jumping, lofted_pass |
| RB-Def-Sub | def_awareness 23.9, tackling 23.9, acceleration 13.3, def_engagement 13.3, physical_contact 5.3, heading 5.3, speed 5.3, aggression 3.2, jumping 3.2, lofted_pass 3.2 | physical_contact, def_awareness, def_engagement, tackling, aggression, speed, acceleration, heading, jumping, lofted_pass |
| LMF-Def | def_awareness 24.5, tackling 24.5, speed 13.6, acceleration 13.6, heading 5.4, physical_contact 5.4, def_engagement 3.3, aggression 3.3, jumping 3.3, lofted_pass 3.3 | physical_contact, def_awareness, def_engagement, tackling, aggression, speed, acceleration, heading, jumping, lofted_pass |
| LMF-Def-Sub | def_awareness 24.5, tackling 24.5, speed 13.6, acceleration 13.6, heading 5.4, physical_contact 5.4, def_engagement 3.3, aggression 3.3, jumping 3.3, lofted_pass 3.3 | physical_contact, def_awareness, def_engagement, tackling, aggression, speed, acceleration, heading, jumping, lofted_pass |
| RMF-Def | def_awareness 24.5, tackling 24.5, speed 13.6, acceleration 13.6, heading 5.4, physical_contact 5.4, def_engagement 3.3, aggression 3.3, jumping 3.3, lofted_pass 3.3 | physical_contact, def_awareness, def_engagement, tackling, aggression, speed, acceleration, heading, jumping, lofted_pass |
| RMF-Def-Sub | def_awareness 24.5, tackling 24.5, speed 13.6, acceleration 13.6, heading 5.4, physical_contact 5.4, def_engagement 3.3, aggression 3.3, jumping 3.3, lofted_pass 3.3 | physical_contact, def_awareness, def_engagement, tackling, aggression, speed, acceleration, heading, jumping, lofted_pass |
| LMF-Drib | ball_control 18.8, dribbling 18.8, tight_possession 18.8, balance 10.4, physical_contact 10.4, acceleration 10.4, speed 4.2, low_pass 4.2, lofted_pass 4.2 | physical_contact, ball_control, tight_possession, dribbling, balance, acceleration, speed, low_pass |
| LMF-Drib-Sub | ball_control 18.3, dribbling 18.3, tight_possession 18.3, acceleration 10.2, balance 10.2, physical_contact 10.2, speed 4.1, att_awareness 4.1, finishing 4.1, low_pass 2.4 | physical_contact, ball_control, tight_possession, dribbling, balance, acceleration, speed, low_pass |
| RMF-Drib | ball_control 18.8, dribbling 18.8, tight_possession 18.8, balance 10.4, physical_contact 10.4, acceleration 10.4, speed 4.2, low_pass 4.2, lofted_pass 4.2 | physical_contact, ball_control, tight_possession, dribbling, balance, acceleration, speed, low_pass |
| RMF-Drib-Sub | ball_control 18.3, dribbling 18.3, tight_possession 18.3, acceleration 10.2, balance 10.2, physical_contact 10.2, speed 4.1, att_awareness 4.1, finishing 4.1, low_pass 2.4 | physical_contact, ball_control, tight_possession, dribbling, balance, acceleration, speed, low_pass |
| DMF-Def | def_awareness 22.6, tackling 22.6, acceleration 12.6, def_engagement 12.6, aggression 12.6, physical_contact 5.0, speed 3.0, heading 3.0, jumping 3.0, lofted_pass 3.0 | physical_contact, def_awareness, def_engagement, tackling, aggression, speed, acceleration, heading, jumping, lofted_pass |
| DMF-Def-Sub | def_awareness 22.6, tackling 22.6, acceleration 12.6, def_engagement 12.6, aggression 12.6, physical_contact 5.0, speed 3.0, heading 3.0, jumping 3.0, lofted_pass 3.0 | physical_contact, def_awareness, def_engagement, tackling, aggression, speed, acceleration, heading, jumping, lofted_pass |
| DMF-Pivot | def_awareness 22.6, tackling 22.6, heading 12.6, physical_contact 12.6, def_engagement 12.6, acceleration 5.0, aggression 3.0, speed 3.0, jumping 3.0, lofted_pass 3.0 | physical_contact, def_awareness, def_engagement, tackling, aggression, speed, acceleration, heading, jumping, lofted_pass |
| DMF-Pivot-Sub | def_awareness 22.2, tackling 22.2, heading 12.3, physical_contact 12.3, def_engagement 12.3, acceleration 4.9, speed 4.9, aggression 3.0, jumping 3.0, lofted_pass 3.0 | physical_contact, def_awareness, def_engagement, tackling, aggression, speed, acceleration, heading, jumping, lofted_pass |
| DMF-Launch | def_awareness 28.7, lofted_pass 28.7, low_pass 15.9, acceleration 6.4, physical_contact 6.4, ball_control 6.4, tackling 3.8, aggression 3.8 | physical_contact, def_awareness, tackling, aggression, lofted_pass, low_pass, acceleration |
| DMF-Launch-Sub | def_awareness 28.7, lofted_pass 28.7, low_pass 15.9, acceleration 6.4, physical_contact 6.4, ball_control 6.4, tackling 3.8, aggression 3.8 | physical_contact, def_awareness, tackling, aggression, lofted_pass, low_pass, acceleration |
| DMF | def_awareness 28.0, tackling 28.0, acceleration 15.5, physical_contact 6.2, def_engagement 3.7, aggression 3.7, speed 3.7, heading 3.7, jumping 3.7, lofted_pass 3.7 | physical_contact, def_awareness, def_engagement, tackling, aggression, speed, acceleration, heading, jumping, lofted_pass |
| DMF-Sub | def_awareness 28.0, tackling 28.0, acceleration 15.5, physical_contact 6.2, def_engagement 3.7, aggression 3.7, speed 3.7, heading 3.7, jumping 3.7, lofted_pass 3.7 | physical_contact, def_awareness, def_engagement, tackling, aggression, speed, acceleration, heading, jumping, lofted_pass |
| LB-Off | acceleration 25.0, speed 25.0, ball_control 13.9, lofted_pass 13.9, tight_possession 5.6, physical_contact 3.3, dribbling 3.3, balance 3.3, low_pass 3.3, att_awareness 3.3 | physical_contact, ball_control, tight_possession, dribbling, balance, low_pass, lofted_pass, acceleration, att_awareness |
| LB-Off-Sub | acceleration 25.0, speed 25.0, ball_control 13.9, lofted_pass 13.9, tight_possession 5.6, physical_contact 3.3, dribbling 3.3, balance 3.3, low_pass 3.3, att_awareness 3.3 | physical_contact, ball_control, tight_possession, dribbling, balance, low_pass, lofted_pass, acceleration, att_awareness |
| RB-Off | acceleration 25.0, speed 25.0, ball_control 13.9, lofted_pass 13.9, tight_possession 5.6, physical_contact 3.3, dribbling 3.3, balance 3.3, low_pass 3.3, att_awareness 3.3 | physical_contact, ball_control, tight_possession, dribbling, balance, low_pass, lofted_pass, acceleration, att_awareness |
| RB-Off-Sub | acceleration 25.0, speed 25.0, ball_control 13.9, lofted_pass 13.9, tight_possession 5.6, physical_contact 3.3, dribbling 3.3, balance 3.3, low_pass 3.3, att_awareness 3.3 | physical_contact, ball_control, tight_possession, dribbling, balance, low_pass, lofted_pass, acceleration, att_awareness |
| CMF | def_awareness 23.7, tackling 23.7, low_pass 13.2, lofted_pass 13.2, acceleration 5.3, ball_control 5.3, physical_contact 3.2, tight_possession 3.2, dribbling 3.2, balance 3.2, att_awareness 3.2 | physical_contact, ball_control, tight_possession, dribbling, balance, low_pass, lofted_pass, acceleration, att_awareness |
| CMF-Sub | acceleration 23.7, aggression 23.7, low_pass 13.2, lofted_pass 13.2, speed 5.3, ball_control 5.3, physical_contact 3.2, tight_possession 3.2, dribbling 3.2, balance 3.2, att_awareness 3.2 | physical_contact, ball_control, tight_possession, dribbling, balance, low_pass, lofted_pass, acceleration, att_awareness |
| AMF | acceleration 34.1, ball_control 18.9, speed 7.6, finishing 7.6, physical_contact 4.5, tight_possession 4.5, dribbling 4.5, balance 4.5, low_pass 4.5, lofted_pass 4.5, att_awareness 4.5 | physical_contact, ball_control, tight_possession, dribbling, balance, low_pass, lofted_pass, acceleration, att_awareness |
| AMF-Sub | acceleration 34.1, ball_control 18.9, speed 7.6, finishing 7.6, physical_contact 4.5, tight_possession 4.5, dribbling 4.5, balance 4.5, low_pass 4.5, lofted_pass 4.5, att_awareness 4.5 | physical_contact, ball_control, tight_possession, dribbling, balance, low_pass, lofted_pass, acceleration, att_awareness |
| AMF-Pass | low_pass 27.3, lofted_pass 27.3, ball_control 15.2, balance 6.1, finishing 6.1, physical_contact 3.6, tight_possession 3.6, dribbling 3.6, acceleration 3.6, att_awareness 3.6 | physical_contact, ball_control, tight_possession, dribbling, balance, low_pass, lofted_pass, acceleration, att_awareness |
| AMF-Pass-Sub | low_pass 27.3, lofted_pass 27.3, ball_control 15.2, finishing 6.1, acceleration 6.1, physical_contact 3.6, tight_possession 3.6, dribbling 3.6, balance 3.6, att_awareness 3.6 | physical_contact, ball_control, tight_possession, dribbling, balance, low_pass, lofted_pass, acceleration, att_awareness |
| AMF-Drib | ball_control 18.3, dribbling 18.3, tight_possession 18.3, balance 10.2, physical_contact 10.2, acceleration 10.2, speed 4.1, att_awareness 4.1, low_pass 4.1, lofted_pass 2.4 | physical_contact, ball_control, tight_possession, dribbling, balance, low_pass, lofted_pass, acceleration, att_awareness |
| AMF-Drib-Sub | ball_control 17.9, dribbling 17.9, tight_possession 17.9, acceleration 9.9, balance 9.9, physical_contact 9.9, speed 4.0, finishing 4.0, att_awareness 4.0, low_pass 2.4, lofted_pass 2.4 | physical_contact, ball_control, tight_possession, dribbling, balance, low_pass, lofted_pass, acceleration, att_awareness |
| AMF-Speed | acceleration 23.2, finishing 23.2, speed 12.9, ball_control 12.9, tight_possession 5.2, balance 5.2, physical_contact 5.2, dribbling 3.1, low_pass 3.1, lofted_pass 3.1, att_awareness 3.1 | physical_contact, ball_control, tight_possession, dribbling, balance, low_pass, lofted_pass, acceleration, att_awareness |
| AMF-Speed-Sub | acceleration 23.2, finishing 23.2, speed 12.9, ball_control 12.9, tight_possession 5.2, balance 5.2, physical_contact 5.2, dribbling 3.1, low_pass 3.1, lofted_pass 3.1, att_awareness 3.1 | physical_contact, ball_control, tight_possession, dribbling, balance, low_pass, lofted_pass, acceleration, att_awareness |
| LWF-Cut | acceleration 29.8, speed 16.6, ball_control 16.6, curl 6.6, finishing 6.6, physical_contact 4.0, tight_possession 4.0, dribbling 4.0, balance 4.0, att_awareness 4.0, kicking_power 4.0 | physical_contact, ball_control, tight_possession, dribbling, balance, finishing, att_awareness, acceleration, curl, kicking_power |
| LWF-Cut-Sub | acceleration 29.8, speed 16.6, ball_control 16.6, curl 6.6, finishing 6.6, physical_contact 4.0, tight_possession 4.0, dribbling 4.0, balance 4.0, att_awareness 4.0, kicking_power 4.0 | physical_contact, ball_control, tight_possession, dribbling, balance, finishing, att_awareness, acceleration, curl, kicking_power |
| RWF-Cut | acceleration 29.8, speed 16.6, ball_control 16.6, curl 6.6, finishing 6.6, physical_contact 4.0, tight_possession 4.0, dribbling 4.0, balance 4.0, att_awareness 4.0, kicking_power 4.0 | physical_contact, ball_control, tight_possession, dribbling, balance, finishing, att_awareness, acceleration, curl, kicking_power |
| RWF-Cut-Sub | acceleration 29.8, speed 16.6, ball_control 16.6, curl 6.6, finishing 6.6, physical_contact 4.0, tight_possession 4.0, dribbling 4.0, balance 4.0, att_awareness 4.0, kicking_power 4.0 | physical_contact, ball_control, tight_possession, dribbling, balance, finishing, att_awareness, acceleration, curl, kicking_power |
| LWF-Inside | dribbling 21.1, acceleration 21.1, finishing 11.7, curl 11.7, tight_possession 11.7, ball_control 4.7, balance 4.7, speed 4.7, kicking_power 2.8, att_awareness 2.8, physical_contact 2.8 | dribbling, tight_possession, finishing, curl, ball_control, balance, kicking_power, acceleration, att_awareness, physical_contact |
| LWF-Inside-Sub | dribbling 21.1, acceleration 21.1, finishing 11.7, curl 11.7, tight_possession 11.7, ball_control 4.7, balance 4.7, speed 4.7, kicking_power 2.8, att_awareness 2.8, physical_contact 2.8 | dribbling, tight_possession, finishing, curl, ball_control, balance, kicking_power, acceleration, att_awareness, physical_contact |
| RWF-Inside | dribbling 21.1, acceleration 21.1, finishing 11.7, curl 11.7, tight_possession 11.7, ball_control 4.7, balance 4.7, speed 4.7, kicking_power 2.8, att_awareness 2.8, physical_contact 2.8 | dribbling, tight_possession, finishing, curl, ball_control, balance, kicking_power, acceleration, att_awareness, physical_contact |
| RWF-Inside-Sub | dribbling 21.1, acceleration 21.1, finishing 11.7, curl 11.7, tight_possession 11.7, ball_control 4.7, balance 4.7, speed 4.7, kicking_power 2.8, att_awareness 2.8, physical_contact 2.8 | dribbling, tight_possession, finishing, curl, ball_control, balance, kicking_power, acceleration, att_awareness, physical_contact |
| LWF-Cross | acceleration 23.4, speed 23.4, lofted_pass 13.0, ball_control 13.0, curl 5.2, physical_contact 3.1, tight_possession 3.1, dribbling 3.1, balance 3.1, finishing 3.1, att_awareness 3.1, kicking_power 3.1 | physical_contact, ball_control, tight_possession, dribbling, balance, finishing, att_awareness, acceleration, curl, kicking_power |
| LWF-Cross-Sub | acceleration 23.4, speed 23.4, lofted_pass 13.0, ball_control 13.0, curl 5.2, physical_contact 3.1, tight_possession 3.1, dribbling 3.1, balance 3.1, finishing 3.1, att_awareness 3.1, kicking_power 3.1 | physical_contact, ball_control, tight_possession, dribbling, balance, finishing, att_awareness, acceleration, curl, kicking_power |
| RWF-Cross | acceleration 23.4, speed 23.4, lofted_pass 13.0, ball_control 13.0, curl 5.2, physical_contact 3.1, tight_possession 3.1, dribbling 3.1, balance 3.1, finishing 3.1, att_awareness 3.1, kicking_power 3.1 | physical_contact, ball_control, tight_possession, dribbling, balance, finishing, att_awareness, acceleration, curl, kicking_power |
| RWF-Cross-Sub | acceleration 23.4, speed 23.4, lofted_pass 13.0, ball_control 13.0, curl 5.2, physical_contact 3.1, tight_possession 3.1, dribbling 3.1, balance 3.1, finishing 3.1, att_awareness 3.1, kicking_power 3.1 | physical_contact, ball_control, tight_possession, dribbling, balance, finishing, att_awareness, acceleration, curl, kicking_power |
| SS | acceleration 29.8, speed 16.6, ball_control 16.6, balance 6.6, finishing 6.6, physical_contact 4.0, tight_possession 4.0, dribbling 4.0, att_awareness 4.0, curl 4.0, kicking_power 4.0 | physical_contact, ball_control, tight_possession, dribbling, balance, finishing, att_awareness, acceleration, curl, kicking_power |
| SS-Sub | acceleration 29.8, speed 16.6, ball_control 16.6, balance 6.6, finishing 6.6, physical_contact 4.0, tight_possession 4.0, dribbling 4.0, att_awareness 4.0, curl 4.0, kicking_power 4.0 | physical_contact, ball_control, tight_possession, dribbling, balance, finishing, att_awareness, acceleration, curl, kicking_power |
| CF-Pace | att_awareness 18.4, finishing 18.4, acceleration 18.4, speed 10.2, ball_control 10.2, dribbling 10.2, physical_contact 4.1, tight_possession 2.5, balance 2.5, curl 2.5, kicking_power 2.5 | physical_contact, ball_control, tight_possession, dribbling, balance, finishing, att_awareness, acceleration, curl, kicking_power |
| CF-Pace-Sub | att_awareness 18.4, finishing 18.4, acceleration 18.4, speed 10.2, ball_control 10.2, dribbling 10.2, physical_contact 4.1, tight_possession 2.5, balance 2.5, curl 2.5, kicking_power 2.5 | physical_contact, ball_control, tight_possession, dribbling, balance, finishing, att_awareness, acceleration, curl, kicking_power |
| CF-Trgt | heading 22.0, physical_contact 22.0, att_awareness 12.2, finishing 12.2, ball_control 12.2, balance 4.9, tight_possession 2.9, dribbling 2.9, acceleration 2.9, curl 2.9, kicking_power 2.9 | physical_contact, ball_control, tight_possession, dribbling, balance, finishing, att_awareness, acceleration, curl, kicking_power |
| CF-Trgt-Sub | heading 22.0, physical_contact 22.0, att_awareness 12.2, finishing 12.2, ball_control 12.2, balance 4.9, tight_possession 2.9, dribbling 2.9, acceleration 2.9, curl 2.9, kicking_power 2.9 | physical_contact, ball_control, tight_possession, dribbling, balance, finishing, att_awareness, acceleration, curl, kicking_power |
| CF-Drib | dribbling 16.6, tight_possession 16.6, acceleration 16.6, finishing 9.2, balance 9.2, speed 9.2, ball_control 9.2, physical_contact 3.7, att_awareness 3.7, curl 3.7, kicking_power 2.2 | physical_contact, ball_control, tight_possession, dribbling, balance, finishing, att_awareness, acceleration, curl, kicking_power |
| CF-Drib-Sub | dribbling 16.6, tight_possession 16.6, acceleration 16.6, finishing 9.2, balance 9.2, speed 9.2, ball_control 9.2, physical_contact 3.7, att_awareness 3.7, curl 3.7, kicking_power 2.2 | physical_contact, ball_control, tight_possession, dribbling, balance, finishing, att_awareness, acceleration, curl, kicking_power |
| CF-Bal | balance 19.8, finishing 19.8, ball_control 19.8, tight_possession 11.0, physical_contact 11.0, dribbling 4.4, att_awareness 4.4, acceleration 4.4, curl 2.6, kicking_power 2.6 | physical_contact, ball_control, tight_possession, dribbling, balance, finishing, att_awareness, acceleration, curl, kicking_power |
| CF-Bal-Sub | balance 19.8, finishing 19.8, ball_control 19.8, acceleration 11.0, tight_possession 11.0, dribbling 4.4, physical_contact 4.4, att_awareness 4.4, curl 2.6, kicking_power 2.6 | physical_contact, ball_control, tight_possession, dribbling, balance, finishing, att_awareness, acceleration, curl, kicking_power |

## 3. Skill → floor cuts (one skill at a time)

Each row: a card owning **only** that skill, no body data. Shows base→effective floor for every role where it changes something.
Super-Sub is applied first in the real pipeline, so on `-Sub` roles other cuts start from the Super-Sub-reduced value.

| Skill | Roles where it changes a floor (base→effective) |
|---|---|
| Super-Sub | GK-Sub: gk_awareness 95→94, gk_reflexes 90→89, gk_reach 90→89, gk_catching 85→84, gk_parrying 85→84<br>CB-Sub: def_awareness 95→94, tackling 90→89, heading 89→88, physical_contact 85→84, acceleration 88→87, speed 90→89, aggression 85→84<br>LB-Def-Sub: def_awareness 95→94, tackling 90→89, acceleration 88→87, def_engagement 85→84, physical_contact 85→84, heading 89→88, speed 90→89<br>RB-Def-Sub: def_awareness 95→94, tackling 90→89, acceleration 88→87, def_engagement 85→84, physical_contact 85→84, heading 89→88, speed 90→89<br>LMF-Def-Sub: def_awareness 95→94, tackling 90→89, speed 90→89, acceleration 88→87, heading 89→88, physical_contact 85→84<br>RMF-Def-Sub: def_awareness 95→94, tackling 90→89, speed 90→89, acceleration 88→87, heading 89→88, physical_contact 85→84<br>LMF-Drib-Sub: ball_control 86→85, dribbling 91→90, tight_possession 90→89, acceleration 90→89, balance 89→88, physical_contact 89→88, speed 90→89, att_awareness 85→84, finishing 80→79<br>RMF-Drib-Sub: ball_control 86→85, dribbling 91→90, tight_possession 90→89, acceleration 90→89, balance 89→88, physical_contact 89→88, speed 90→89, att_awareness 85→84, finishing 80→79<br>DMF-Def-Sub: def_awareness 95→94, tackling 90→89, acceleration 88→87, def_engagement 85→84, aggression 85→84, physical_contact 85→84<br>DMF-Pivot-Sub: def_awareness 95→94, tackling 90→89, heading 89→88, physical_contact 85→84, def_engagement 85→84, acceleration 88→87, speed 90→89<br>DMF-Launch-Sub: def_awareness 95→94, lofted_pass 90→89, low_pass 85→84, acceleration 88→87, physical_contact 85→84, ball_control 82→81<br>DMF-Sub: def_awareness 95→94, tackling 90→89, acceleration 88→87, physical_contact 85→84<br>LB-Off-Sub: acceleration 90→89, speed 90→89, ball_control 92→91, lofted_pass 90→89, tight_possession 86→85<br>RB-Off-Sub: acceleration 90→89, speed 90→89, ball_control 92→91, lofted_pass 90→89, tight_possession 86→85<br>CMF-Sub: acceleration 90→89, aggression 92→91, low_pass 85→84, lofted_pass 85→84, speed 90→89, ball_control 92→91<br>AMF-Sub: acceleration 90→89, ball_control 92→91, speed 90→89, finishing 85→84<br>AMF-Pass-Sub: low_pass 90→89, lofted_pass 90→89, ball_control 90→89, finishing 85→84, acceleration 88→87<br>AMF-Drib-Sub: ball_control 86→85, dribbling 91→90, tight_possession 90→89, acceleration 90→89, balance 89→88, physical_contact 89→88, speed 90→89, finishing 85→84, att_awareness 88→87<br>AMF-Speed-Sub: acceleration 90→89, finishing 90→89, speed 90→89, ball_control 88→87, tight_possession 86→85, balance 88→87, physical_contact 80→79<br>LWF-Cut-Sub: acceleration 90→89, speed 90→89, ball_control 92→91, curl 85→84, finishing 85→84<br>RWF-Cut-Sub: acceleration 90→89, speed 90→89, ball_control 92→91, curl 85→84, finishing 85→84<br>LWF-Inside-Sub: dribbling 90→89, acceleration 90→89, finishing 90→89, curl 85→84, tight_possession 86→85, ball_control 86→85, balance 89→88, speed 90→89<br>RWF-Inside-Sub: dribbling 90→89, acceleration 90→89, finishing 90→89, curl 85→84, tight_possession 86→85, ball_control 86→85, balance 89→88, speed 90→89<br>LWF-Cross-Sub: acceleration 90→89, speed 90→89, lofted_pass 90→89, ball_control 92→91, curl 85→84<br>RWF-Cross-Sub: acceleration 90→89, speed 90→89, lofted_pass 90→89, ball_control 92→91, curl 85→84<br>SS-Sub: acceleration 90→89, speed 90→89, ball_control 92→91, balance 90→89, finishing 90→89<br>CF-Pace-Sub: att_awareness 90→89, finishing 90→89, acceleration 90→89, speed 90→89, ball_control 86→85, dribbling 85→84, physical_contact 80→79<br>CF-Trgt-Sub: heading 89→88, physical_contact 85→84, att_awareness 90→89, finishing 90→89, ball_control 86→85, balance 85→84<br>CF-Drib-Sub: dribbling 90→89, tight_possession 90→89, acceleration 90→89, finishing 90→89, balance 89→88, speed 90→89, ball_control 86→85, physical_contact 85→84, att_awareness 90→89, curl 80→79<br>CF-Bal-Sub: balance 95→94, finishing 90→89, ball_control 86→85, acceleration 90→89, tight_possession 90→89, dribbling 91→90, physical_contact 89→88, att_awareness 90→89 |
| Pinpoint Crossing | LMF-Drib: lofted_pass 82→80<br>RMF-Drib: lofted_pass 82→80<br>DMF-Launch: lofted_pass 88→84<br>DMF-Launch-Sub: lofted_pass 90→86<br>CMF: lofted_pass 85→81<br>CMF-Sub: lofted_pass 85→81<br>AMF-Pass: lofted_pass 88→84<br>AMF-Pass-Sub: lofted_pass 90→86 |
| Through Passing | LMF-Drib: low_pass 82→80<br>RMF-Drib: low_pass 82→80<br>DMF-Launch: low_pass 85→82<br>DMF-Launch-Sub: low_pass 85→82<br>CMF: low_pass 85→82<br>CMF-Sub: low_pass 85→82<br>AMF-Pass: low_pass 90→82<br>AMF-Pass-Sub: low_pass 90→82<br>AMF-Drib: low_pass 82→80 |
| Weighted Pass | **never fires** |
| Outside Curler | LWF-Cut: curl 85→82<br>LWF-Cut-Sub: curl 85→82<br>RWF-Cut: curl 85→82<br>RWF-Cut-Sub: curl 85→82<br>LWF-Inside: curl 85→82<br>LWF-Inside-Sub: curl 85→82<br>RWF-Inside: curl 85→82<br>RWF-Inside-Sub: curl 85→82<br>LWF-Cross: curl 85→82<br>LWF-Cross-Sub: curl 85→82<br>RWF-Cross: curl 85→82<br>RWF-Cross-Sub: curl 85→82<br>CF-Drib: curl 80→78<br>CF-Drib-Sub: curl 80→78 |
| Fighting Spirit | **never fires** |
| Aerial Superiority | **never fires** |
| Sole Control | **never fires** |
| Cut Behind & Turn | **never fires** |
| One-Touch Pass | **never fires** |
| Blocker | **never fires** |
| Interception | **never fires** |
| First-Time Shot | **never fires** |
| Long-Range Shooting | AMF: finishing 85→82<br>AMF-Sub: finishing 85→82<br>AMF-Pass: finishing 80→77<br>AMF-Pass-Sub: finishing 85→82<br>AMF-Drib-Sub: finishing 85→82<br>AMF-Speed: finishing 88→85<br>AMF-Speed-Sub: finishing 90→85<br>LWF-Inside: finishing 90→85<br>LWF-Inside-Sub: finishing 90→85<br>RWF-Inside: finishing 90→85<br>RWF-Inside-Sub: finishing 90→85<br>SS: finishing 85→82<br>SS-Sub: finishing 90→85 |
| Long Range Curler | AMF: finishing 85→82<br>AMF-Sub: finishing 85→82<br>AMF-Pass: finishing 80→77<br>AMF-Pass-Sub: finishing 85→82<br>AMF-Drib-Sub: finishing 85→82<br>AMF-Speed: finishing 88→85<br>AMF-Speed-Sub: finishing 90→85<br>LWF-Inside: finishing 90→85<br>LWF-Inside-Sub: finishing 90→85<br>RWF-Inside: finishing 90→85<br>RWF-Inside-Sub: finishing 90→85<br>SS: finishing 85→82<br>SS-Sub: finishing 90→85 |
| Gamesmanship | **never fires** |
| Edged Crossing | DMF-Launch: lofted_pass 88→85<br>DMF-Launch-Sub: lofted_pass 90→85<br>LB-Off-Sub: lofted_pass 90→85<br>RB-Off-Sub: lofted_pass 90→85<br>AMF-Pass: lofted_pass 88→85<br>AMF-Pass-Sub: lofted_pass 90→85<br>LWF-Cross: lofted_pass 90→85, curl 85→82<br>LWF-Cross-Sub: lofted_pass 90→85, curl 85→82<br>RWF-Cross: lofted_pass 90→85, curl 85→82<br>RWF-Cross-Sub: lofted_pass 90→85, curl 85→82 |
| Low Screamer | **never fires** |
| Phenomenal Pass | **never fires** |
| Visionary Pass | **never fires** |
| Track Back | **never fires** |
| Attacking Surge | **never fires** |
| Willpower | AMF: finishing 85→82<br>AMF-Sub: finishing 85→82<br>AMF-Pass-Sub: finishing 85→82<br>AMF-Drib-Sub: finishing 85→82<br>AMF-Speed: finishing 88→85<br>AMF-Speed-Sub: finishing 90→87<br>LWF-Cut: finishing 85→82<br>LWF-Cut-Sub: finishing 85→82<br>RWF-Cut: finishing 85→82<br>RWF-Cut-Sub: finishing 85→82<br>LWF-Inside: finishing 90→87<br>LWF-Inside-Sub: finishing 90→87<br>RWF-Inside: finishing 90→87<br>RWF-Inside-Sub: finishing 90→87<br>SS: finishing 85→82<br>SS-Sub: finishing 90→87<br>CF-Pace: finishing 90→87<br>CF-Pace-Sub: finishing 90→87<br>CF-Trgt: finishing 90→87<br>CF-Trgt-Sub: finishing 90→87<br>CF-Drib: finishing 90→87<br>CF-Drib-Sub: finishing 90→87<br>CF-Bal: finishing 90→87<br>CF-Bal-Sub: finishing 90→87 |
| Phenomenal Finishing | AMF: finishing 85→83<br>AMF-Sub: finishing 85→83<br>AMF-Pass: finishing 80→83 ⚠️**raised**<br>AMF-Pass-Sub: finishing 85→83<br>AMF-Drib-Sub: finishing 85→83<br>AMF-Speed: finishing 88→85<br>AMF-Speed-Sub: finishing 90→85<br>LWF-Inside: finishing 90→85<br>LWF-Inside-Sub: finishing 90→85<br>RWF-Inside: finishing 90→85<br>RWF-Inside-Sub: finishing 90→85<br>SS: finishing 85→83<br>SS-Sub: finishing 90→85<br>CF-Pace: finishing 90→85<br>CF-Pace-Sub: finishing 90→85<br>CF-Trgt: finishing 90→85<br>CF-Trgt-Sub: finishing 90→85<br>CF-Drib: finishing 90→85<br>CF-Drib-Sub: finishing 90→85<br>CF-Bal: finishing 90→85<br>CF-Bal-Sub: finishing 90→85 |
| Acrobatic Finishing | **never fires** |
| Bullet Header | **never fires** |
| Aerial Fort | CB: def_awareness 95→92, heading 89→86<br>CB-Sub: def_awareness 95→92, heading 89→86<br>DMF-Def: def_awareness 90→87<br>DMF-Def-Sub: def_awareness 95→92<br>DMF-Pivot: def_awareness 92→89, heading 89→86<br>DMF-Pivot-Sub: def_awareness 95→92, heading 89→86<br>DMF: def_awareness 90→87<br>DMF-Sub: def_awareness 95→92 |
| Long-reach Tackle | CB: tackling 90→87<br>CB-Sub: tackling 90→87<br>LB-Def: tackling 90→87<br>LB-Def-Sub: tackling 90→87<br>RB-Def: tackling 90→87<br>RB-Def-Sub: tackling 90→87<br>LMF-Def: tackling 90→87<br>LMF-Def-Sub: tackling 90→87<br>RMF-Def: tackling 90→87<br>RMF-Def-Sub: tackling 90→87<br>DMF-Def: tackling 88→85<br>DMF-Def-Sub: tackling 90→87<br>DMF: tackling 88→85<br>DMF-Sub: tackling 90→87 |
| Dipping Shot | **never fires** |
| Knuckle Shot | **never fires** |
| Rising Shot | **never fires** |
| Low Lofted Pass | **never fires** |
| Acrobatic Clearance | **never fires** |
| Blitz Curler | **never fires** |
| Momentum Dribbling | LMF-Drib: dribbling 90→86, speed 90→87<br>LMF-Drib-Sub: dribbling 91→87, speed 90→87<br>RMF-Drib: dribbling 90→86, speed 90→87<br>RMF-Drib-Sub: dribbling 91→87, speed 90→87<br>AMF-Drib: dribbling 90→86, speed 90→87<br>AMF-Drib-Sub: dribbling 91→87, speed 90→87<br>AMF-Speed: speed 90→87<br>AMF-Speed-Sub: speed 90→87<br>LWF-Cut: speed 90→87<br>LWF-Cut-Sub: speed 90→87<br>RWF-Cut: speed 90→87<br>RWF-Cut-Sub: speed 90→87<br>LWF-Inside: dribbling 90→86, speed 90→87<br>LWF-Inside-Sub: dribbling 90→86, speed 90→87<br>RWF-Inside: dribbling 90→86, speed 90→87<br>RWF-Inside-Sub: dribbling 90→86, speed 90→87<br>SS: speed 90→87<br>SS-Sub: speed 90→87<br>CF-Pace: speed 90→87, dribbling 85→82<br>CF-Pace-Sub: speed 90→87, dribbling 85→82<br>CF-Drib: dribbling 90→86, speed 90→87<br>CF-Drib-Sub: dribbling 90→86, speed 90→87 |
| Game-changing Pass | DMF-Launch: lofted_pass 88→82, low_pass 85→82<br>DMF-Launch-Sub: lofted_pass 90→84, low_pass 85→82<br>CMF: low_pass 85→82, lofted_pass 85→82<br>CMF-Sub: low_pass 85→82, lofted_pass 85→82<br>AMF-Pass: low_pass 90→84, lofted_pass 88→82<br>AMF-Pass-Sub: low_pass 90→84, lofted_pass 90→84<br>LWF-Cross: lofted_pass 90→84<br>LWF-Cross-Sub: lofted_pass 90→84<br>RWF-Cross: lofted_pass 90→84<br>RWF-Cross-Sub: lofted_pass 90→84 |
| Fortress | CB: def_awareness 95→91, tackling 90→88<br>CB-Sub: def_awareness 95→91, tackling 90→88<br>LMF-Def: def_awareness 95→91, tackling 90→88<br>LMF-Def-Sub: def_awareness 95→91, tackling 90→88<br>RMF-Def: def_awareness 95→91, tackling 90→88<br>RMF-Def-Sub: def_awareness 95→91, tackling 90→88<br>DMF-Def: def_awareness 90→88<br>DMF-Def-Sub: def_awareness 95→91, tackling 90→88<br>DMF-Pivot: def_awareness 92→88, tackling 90→88<br>DMF-Pivot-Sub: def_awareness 95→91, tackling 90→88<br>DMF: def_awareness 90→88<br>DMF-Sub: def_awareness 95→91, tackling 90→88 |
| Acceleration Burst | **never fires** |
| Man Marking | **never fires** |
| Double Touch + Flip Flap + Sole Control | **never fires** |

## 4. Body metric → floor cuts (one field at a time)

| Body field (test value) | Roles where it changes a floor |
|---|---|
| arm_coverage_radius 175 | GK: gk_reach 90→87<br>GK-Sub: gk_reach 90→87 |
| arm_length 10 (no other body data) | **never fires** |
| arm_length 10 + leg_length 6 | GK: gk_reach 90→87<br>GK-Sub: gk_reach 90→87 |
| jumping_height 270 | CF-Trgt: heading 89→87<br>CF-Trgt-Sub: heading 89→87 |
| leg_coverage_radius 185 | CB: tackling 90→87<br>CB-Sub: tackling 90→87<br>LB-Def: tackling 90→88<br>LB-Def-Sub: tackling 90→88<br>RB-Def: tackling 90→88<br>RB-Def-Sub: tackling 90→88<br>LMF-Def: tackling 90→88<br>LMF-Def-Sub: tackling 90→88<br>RMF-Def: tackling 90→88<br>RMF-Def-Sub: tackling 90→88<br>DMF-Def: tackling 88→86<br>DMF-Def-Sub: tackling 90→88<br>DMF-Pivot: tackling 90→88<br>DMF-Pivot-Sub: tackling 90→88<br>DMF: tackling 88→86<br>DMF-Sub: tackling 90→88 |
| torso_collision 55 | CB: physical_contact 85→82<br>CB-Sub: physical_contact 85→82<br>LB-Def: physical_contact 85→81<br>LB-Def-Sub: physical_contact 85→81<br>RB-Def: physical_contact 85→81<br>RB-Def-Sub: physical_contact 85→81<br>LMF-Def: physical_contact 85→81<br>LMF-Def-Sub: physical_contact 85→81<br>RMF-Def: physical_contact 85→81<br>RMF-Def-Sub: physical_contact 85→81<br>DMF-Def: physical_contact 85→81<br>DMF-Def-Sub: physical_contact 85→81<br>DMF-Pivot: physical_contact 85→81<br>DMF-Pivot-Sub: physical_contact 85→81<br>DMF-Launch: physical_contact 85→81<br>DMF-Launch-Sub: physical_contact 85→81<br>DMF: physical_contact 85→81<br>DMF-Sub: physical_contact 85→81 |
| leg_length 4 (short legs / low CoG) | **never fires** |

## 6. Role gates (from `Data/roles.builtin.json`)

Which role-gated skill rules, body-cut profile, body-fit profile and diagnostics each role uses. Rule IDs: `Domain/Roles/SkillRuleCatalog.cs`.

| Role | Skill rules | Body cuts | Body fit | Core skills (diagnostics) | Slide Tackle notice |
|---|---|---|---|---|---|
| GK | — | Goalkeeper | Goalkeeper | — |  |
| GK-Sub | — | Goalkeeper | Goalkeeper | — |  |
| CB | Blocker, AerialFort, LongReachTackle, AcrobaticClearance, Fortress | CentreBack | CentreBackFrame | Interception, Blocker | yes |
| CB-Sub | Blocker, AerialFort, LongReachTackle, AcrobaticClearance, Fortress | CentreBack | CentreBackFrame | Interception, Blocker |  |
| LB-Def | PinpointCrossingCross, LongReachTackle | DefensiveLine | DefensiveLine | Interception, Blocker |  |
| LB-Def-Sub | PinpointCrossingCross, LongReachTackle | DefensiveLine | DefensiveLine | Interception, Blocker |  |
| RB-Def | PinpointCrossingCross, LongReachTackle | DefensiveLine | DefensiveLine | Interception, Blocker |  |
| RB-Def-Sub | PinpointCrossingCross, LongReachTackle | DefensiveLine | DefensiveLine | Interception, Blocker |  |
| LMF-Def | PinpointCrossingCross, TrackBack, LongReachTackle, Fortress | DefensiveLine | CentreBackFrame | Interception, Blocker |  |
| LMF-Def-Sub | PinpointCrossingCross, TrackBack, LongReachTackle, Fortress | DefensiveLine | CentreBackFrame | Interception, Blocker |  |
| RMF-Def | PinpointCrossingCross, TrackBack, LongReachTackle, Fortress | DefensiveLine | CentreBackFrame | Interception, Blocker |  |
| RMF-Def-Sub | PinpointCrossingCross, TrackBack, LongReachTackle, Fortress | DefensiveLine | CentreBackFrame | Interception, Blocker |  |
| LMF-Drib | TrackBack, MomentumDribbling | None | Dribbler | — |  |
| LMF-Drib-Sub | TrackBack, MomentumDribbling | None | Dribbler | — |  |
| RMF-Drib | TrackBack, MomentumDribbling | None | Dribbler | — |  |
| RMF-Drib-Sub | TrackBack, MomentumDribbling | None | Dribbler | — |  |
| DMF-Def | Blocker, AerialFort, LongReachTackle, Fortress | DefensiveLine | DefensiveLine | Interception, Blocker | yes |
| DMF-Def-Sub | Blocker, AerialFort, LongReachTackle, Fortress | DefensiveLine | DefensiveLine | Interception, Blocker | yes |
| DMF-Pivot | Blocker, AerialFort, Fortress | DefensiveLine | DefensiveLine | Interception, Blocker | yes |
| DMF-Pivot-Sub | Blocker, AerialFort, Fortress | DefensiveLine | DefensiveLine | Interception, Blocker | yes |
| DMF-Launch | OneTouchPass, LongReachTackle, GameChangingPass | DefensiveLine | DefensiveLine | Interception, Through Passing |  |
| DMF-Launch-Sub | OneTouchPass, LongReachTackle, GameChangingPass | DefensiveLine | DefensiveLine | Interception, Through Passing |  |
| DMF | Blocker, AerialFort, LongReachTackle, Fortress | DefensiveLine | DefensiveLine | Interception, Blocker | yes |
| DMF-Sub | Blocker, AerialFort, LongReachTackle, Fortress | DefensiveLine | DefensiveLine | Interception, Blocker | yes |
| LB-Off | PinpointCrossingCross | None | None | Interception, Blocker |  |
| LB-Off-Sub | PinpointCrossingCross | None | None | Interception, Blocker |  |
| RB-Off | PinpointCrossingCross | None | None | Interception, Blocker |  |
| RB-Off-Sub | PinpointCrossingCross | None | None | Interception, Blocker |  |
| CMF | OneTouchPass, LongRangeShooting, LowScreamer, PhenomenalFinishing, DippingKnuckleShot, GameChangingPass | None | PaceAttacker | One-touch Pass |  |
| CMF-Sub | OneTouchPass, LongRangeShooting, LowScreamer, PhenomenalFinishing, DippingKnuckleShot, GameChangingPass | None | PaceAttacker | One-touch Pass |  |
| AMF | LongRangeShooting, LowScreamer, PhenomenalFinishing, DippingKnuckleShot, GameChangingPass | None | PaceAttacker | One-touch Pass |  |
| AMF-Sub | LongRangeShooting, LowScreamer, PhenomenalFinishing, DippingKnuckleShot, GameChangingPass | None | PaceAttacker | One-touch Pass |  |
| AMF-Pass | LongRangeShooting, LowScreamer, PhenomenalFinishing, DippingKnuckleShot, GameChangingPass | None | PaceAttacker | One-touch Pass |  |
| AMF-Pass-Sub | LongRangeShooting, LowScreamer, PhenomenalFinishing, DippingKnuckleShot, GameChangingPass | None | PaceAttacker | One-touch Pass |  |
| AMF-Drib | LongRangeShooting, LowScreamer, PhenomenalFinishing, DippingKnuckleShot, MomentumDribbling | None | Dribbler | One-touch Pass |  |
| AMF-Drib-Sub | LongRangeShooting, LowScreamer, PhenomenalFinishing, DippingKnuckleShot, MomentumDribbling | None | Dribbler | One-touch Pass |  |
| AMF-Speed | LongRangeShooting, LowScreamer, PhenomenalFinishing, DippingKnuckleShot, MomentumDribbling | None | PaceAttacker | One-touch Pass |  |
| AMF-Speed-Sub | LongRangeShooting, LowScreamer, PhenomenalFinishing, DippingKnuckleShot, MomentumDribbling | None | PaceAttacker | One-touch Pass |  |
| LWF-Cut | LowScreamer, TrackBack, MomentumDribbling | None | PaceAttacker | — |  |
| LWF-Cut-Sub | LowScreamer, TrackBack, MomentumDribbling | None | PaceAttacker | — |  |
| RWF-Cut | LowScreamer, TrackBack, MomentumDribbling | None | PaceAttacker | — |  |
| RWF-Cut-Sub | LowScreamer, TrackBack, MomentumDribbling | None | PaceAttacker | — |  |
| LWF-Inside | LongRangeShooting, PhenomenalFinishing, LowScreamer, TrackBack, MomentumDribbling | None | Dribbler | — |  |
| LWF-Inside-Sub | LongRangeShooting, PhenomenalFinishing, LowScreamer, TrackBack, MomentumDribbling | None | Dribbler | — |  |
| RWF-Inside | LongRangeShooting, PhenomenalFinishing, LowScreamer, TrackBack, MomentumDribbling | None | Dribbler | — |  |
| RWF-Inside-Sub | LongRangeShooting, PhenomenalFinishing, LowScreamer, TrackBack, MomentumDribbling | None | Dribbler | — |  |
| LWF-Cross | PinpointCrossingCross, TrackBack, GameChangingPass | None | PaceAttacker | — |  |
| LWF-Cross-Sub | PinpointCrossingCross, TrackBack, GameChangingPass | None | PaceAttacker | — |  |
| RWF-Cross | PinpointCrossingCross, TrackBack, GameChangingPass | None | PaceAttacker | — |  |
| RWF-Cross-Sub | PinpointCrossingCross, TrackBack, GameChangingPass | None | PaceAttacker | — |  |
| SS | LongRangeShooting, LowScreamer, TrackBack, PhenomenalFinishing, DippingKnuckleShot, MomentumDribbling | None | PaceAttacker | First-time Shot |  |
| SS-Sub | LongRangeShooting, LowScreamer, TrackBack, PhenomenalFinishing, DippingKnuckleShot, MomentumDribbling | None | PaceAttacker | First-time Shot |  |
| CF-Pace | LowScreamer, TrackBack, PhenomenalFinishing, DippingKnuckleShot, MomentumDribbling | None | PaceAttacker | First-time Shot |  |
| CF-Pace-Sub | LowScreamer, TrackBack, PhenomenalFinishing, DippingKnuckleShot, MomentumDribbling | None | PaceAttacker | First-time Shot |  |
| CF-Trgt | TrackBack, PhenomenalFinishing, DippingKnuckleShot | TargetForward | TargetForward | First-time Shot |  |
| CF-Trgt-Sub | TrackBack, PhenomenalFinishing, DippingKnuckleShot | TargetForward | TargetForward | First-time Shot |  |
| CF-Drib | TrackBack, PhenomenalFinishing, DippingKnuckleShot, MomentumDribbling | None | Dribbler | First-time Shot |  |
| CF-Drib-Sub | TrackBack, PhenomenalFinishing, DippingKnuckleShot, MomentumDribbling | None | Dribbler | First-time Shot |  |
| CF-Bal | TrackBack, PhenomenalFinishing, DippingKnuckleShot | None | Dribbler | First-time Shot |  |
| CF-Bal-Sub | TrackBack, PhenomenalFinishing, DippingKnuckleShot | None | Dribbler | First-time Shot |  |

## 5. Manager boost: in-match target → trained target

| In-match (effective) target | Trained target allocation aims for |
|---:|---:|
| 80 | 80 |
| 82 | 82 |
| 83 | 83 |
| 84 | 83 |
| 85 | 83 |
| 86 | 83 |
| 87 | 84 |
| 88 | 85 |
| 89 | 86 |
| 90 | 87 |
| 91 | 88 |
| 92 | 89 |
| 93 | 90 |
| 94 | 91 |
| 95 | 92 |
| 99 | 96 |
