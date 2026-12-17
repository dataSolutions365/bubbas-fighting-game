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
for b in ("alley", "factory", "shrine", "castle", "temple", "volcano", "pit"):
    p = os.path.join(src, b + "_hits.json")
    if os.path.exists(p): rows += json.load(open(p))
def cm(v): return "never arrives" if v is None else ("%+.1f" % v)
L = ["# Contact on every hit", "",
     "Gap between the striking surface and the target's body at the frame the target reacts, in cm.",
     "It is measured on the deformed meshes: fist, foot, claw, tail or shoulder vertices, or the sword or hammer mesh, against the target's skin and clothes.",
     "Positive is air, negative is inside the body.",
     "Before is the staging as written. After is the render, solved by `tools/film/hits.py`, which does three things:",
     "- moves the attack clip so it lands on the reaction frame (retime);",
     "- adds a short lunge to the attacker, and where that is not enough, a step-in from the target;",
     "- holds the contact for a 2-frame hit-pause and adds an impact flash, sparks or dust there.",
     "View is whether the film camera sees the contact point: on screen, and not behind another body part.",
     "Reaction is the target's reaction clip playing at contact and when it started, in frames from contact (-1: one frame before).",
     "It is blended in over 1 frame, so the hit snaps the body; a block keeps the guard up early instead.",
     "Push is the stagger step back away from the blow.", "",
     "| Scene | Hit | Attacker → target | Frame | Before | After | Reaction | Push | Retime (frames) | Lunge | Target step-in | View |",
     "|---|---|---|---|---|---|---|---|---|---|---|---|"]
for r in rows:
    L.append("| %s | %s | %s → %s | %d | %s | %s | %s | %s | %+d | %s cm | %s | %s |" % (
        r["beat"], r["hit"].replace("_", " "), NAMES.get(r["attacker"], r["attacker"]), NAMES.get(r["target"], r["target"]), r["frame"],
        cm(BEFORE.get((r["beat"], r["hit"]), r.get("before_cm"))), cm(r["after_cm"]), r.get("reaction", ""), ("%d cm" % r["push_cm"]) if r.get("push_cm") else "moved by hand", r.get("retimed_frames", 0), r.get("shift_cm", 0),
        ("%s cm" % r["target_step_cm"]) if r.get("target_step_cm") else "", r.get("view", "")))
ok = sum(1 for r in rows if abs(r["after_cm"]) <= 5)
rx = sum(1 for r in rows if r.get("reaction", "NONE") != "NONE")
L += ["", "%d of %d hits are within 5 cm after the fix. %d of %d have a reaction playing at contact." % (ok, len(rows), rx, len(rows)),
      "",
      "Not counted as hits:",
      "- Strikes that are meant to miss: the saw swings Speed Zinc ducks or sways out of (alley and factory), and Metal Zinc's punch he slips.",
      "- Spells, projectiles and shockwaves (each still gets a reaction, keyed by hand): the Ice Queen's frost blast, Chrome Sea's water, Intaragias' tail swatting her water, Jacke's ground slam, the steam clash.",
      "- Holds: Jacke's lift and toss and Megaton's chokeslam (the held fighter's body follows the lifter's hands frame by frame).",
      "- The finale pile-up."]
open(out, "w", encoding="utf-8").write("\n".join(L) + "\n")
print("wrote", out, ok, len(rows))
