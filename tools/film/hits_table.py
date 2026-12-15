"""Write media/intro/film/diag/hits.md from the solver's JSON (after) and the v2 staging's measurements (before).
  python tools/film/hits_table.py <dir with <beat>_hits.json> <out md>"""
import sys, os, json
BEFORE = {   # gap in cm at the reaction frame, measured on preview v2's staging (None: the strike never arrives)
    ("alley", "uppercut"): 58.5, ("alley", "flipslash"): -2.6, ("alley", "trade_jab"): 11.5, ("alley", "trade_cross"): -0.4,
    ("alley", "trade_spinkick"): None, ("alley", "kick_front"): 98.0,
    ("factory", "combo_jab"): 37.6, ("factory", "combo_cross"): 15.9, ("factory", "combo_bodycross"): 10.6,
    ("factory", "combo_flipkick"): 2.9, ("factory", "saw_strike"): 7.5,
    ("castle", "ph_chop"): 170.0, ("castle", "ph_heavy"): 147.1, ("castle", "sa_outward"): 77.4, ("castle", "drive_0"): 169.7,
    ("castle", "drive_1"): 85.4, ("castle", "drive_2"): 63.2, ("castle", "bash"): 75.9,
    ("volcano", "jacke_hammerside"): 116.3, ("volcano", "dino_clawswipe"): -11.8, ("volcano", "jacke_powerpunch"): 35.7,
    ("volcano", "dino_tailsmack"): 44.7, ("pit", "shoulder"): -11.6,
}
NAMES = {"speedzinc": "Speed Zinc", "phantom": "Phantom", "metalzinc": "Metal Zinc", "aurelius": "Aurelius", "jacke": "Jacke",
         "dino": "Intaragias", "megaton": "Megaton"}
src, out = sys.argv[1], sys.argv[2]
rows = []
for b in ("alley", "factory", "castle", "volcano", "pit"):
    p = os.path.join(src, b + "_hits.json")
    if os.path.exists(p): rows += json.load(open(p))
def cm(v): return "never arrives" if v is None else ("%+.1f" % v)
L = ["# Contact on every hit", "",
     "Gap between the striking surface and the target's body at the frame the target reacts, in cm.",
     "It is measured on the deformed meshes: fist, foot, claw, tail or shoulder vertices, or the sword or hammer mesh, against the target's skin and clothes.",
     "Positive is air, negative is inside the body.",
     "Before is preview v2's staging. After is preview v3, solved by `tools/film/hits.py`, which does three things:",
     "- moves the attack clip so it lands on the reaction frame (retime);",
     "- adds a short lunge to the attacker, and where that is not enough, a step-in from the target;",
     "- holds the contact for a 2-frame hit-pause and adds an impact flash, sparks or dust there.",
     "View is whether the film camera sees the contact point: on screen, and not behind another body part.", "",
     "| Scene | Hit | Attacker → target | Frame | Before | After | Retime (frames) | Lunge | Target step-in | View |",
     "|---|---|---|---|---|---|---|---|---|---|"]
for r in rows:
    L.append("| %s | %s | %s → %s | %d | %s | %s | %+d | %s cm | %s | %s |" % (
        r["beat"], r["hit"].replace("_", " "), NAMES.get(r["attacker"], r["attacker"]), NAMES.get(r["target"], r["target"]), r["frame"],
        cm(BEFORE.get((r["beat"], r["hit"]))), cm(r["after_cm"]), r.get("retimed_frames", 0), r.get("shift_cm", 0),
        ("%s cm" % r["target_step_cm"]) if r.get("target_step_cm") else "", r.get("view", "")))
ok = sum(1 for r in rows if abs(r["after_cm"]) <= 5)
L += ["", "%d of %d hits are within 5 cm after the fix." % (ok, len(rows)),
      "",
      "Not counted as hits:",
      "- Strikes that are meant to miss: the factory saw swings Speed Zinc dodges, and the alley cut he slides under.",
      "- Spells and projectiles: the Ice Queen's bolt and Chrome Sea's telekinesis.",
      "- The finale pile-up."]
open(out, "w", encoding="utf-8").write("\n".join(L) + "\n")
print("wrote", out, ok, len(rows))
