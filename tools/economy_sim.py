"""Plays the economy for 90 days with three kinds of players, with and without ads.

    python tools/economy_sim.py
"""
import json
import pathlib

ROOT = pathlib.Path(__file__).resolve().parent.parent
E = json.loads((ROOT / "Content" / "economy.json").read_text(encoding="utf-8"))
REGION_ENDS = {28: "Green Valley", 62: "Iron District", 100: "Blue Coast"}
PLAYERS = {"casual": (8, 0.7), "regular": (15, 0.9), "engaged": (35, 1.0)}  # minutes a day, share of days played


def simulate(minutes, attendance, ads, days=90):
    gold = material = 0.0
    done = upgrades = vehicles = decorations = landmarks = 0
    ends, idle, best_hoard, first_waits = {}, 0, 0.0, 0
    total = E["building_count"] * E["stages_per_building"]
    credit = 0.0
    for day in range(1, days + 1):
        credit += attendance
        if day == 1:
            credit = 1.0
        if credit < 1:
            continue
        credit -= 1
        left, jobs, changes, income = float(minutes if day > 1 else max(minutes, 14)), 0, 0, 0.0

        def reward(n):
            g = E["mission_gold"]
            m = E["mission_material"]
            return g["base"] * (1 + g["growth_per_mission"] * n), m["base"] * (1 + m["growth_per_mission"] * n)

        while left > 0:
            g, m = reward(done)
            unlocked = done < 100 and upgrades >= int(done * E["story_upgrades_per_mission"])
            if unlocked:
                got, stuff, cost, done = g * (1 + E["star_bonus"]), m, 2.6 + 0.5, done + 1
                if done in REGION_ENDS:
                    ends[REGION_ENDS[done]] = day
                changes += 1
            else:
                got, stuff, cost, jobs = g * E["job_share_of_mission"], m * E["job_share_of_mission"], E["job_minutes"], jobs + 1
            left -= cost
            if jobs == 3:
                got += g * E["daily_goal_gold_share"]
                jobs += 1
            gold, material, income = gold + got, material + stuff, income + got
            # Buildings first, because the story asks for them; then vehicles; then decoration.
            while upgrades < total:
                cg = E["upgrade_gold"]["base"] * E["upgrade_gold"]["growth"] ** upgrades
                cm = E["upgrade_material"]["base"] * E["upgrade_material"]["growth"] ** upgrades
                if gold < cg or material < cm:
                    break
                gold, material, upgrades, changes = gold - cg, material - cm, upgrades + 1, changes + 1
            waiting = done < 100 and upgrades < int(done * E["story_upgrades_per_mission"])
            if not waiting and vehicles < E["vehicle_steps"] and vehicles < upgrades / 2:
                cv = E["vehicle_gold"]["base"] * E["vehicle_gold"]["growth"] ** vehicles
                if gold >= cv:
                    gold, vehicles, changes = gold - cv, vehicles + 1, changes + 1
            if upgrades >= total and decorations < E["decorations"] and gold >= g * E["decoration_gold_in_missions"]:
                gold, decorations, changes = gold - g * E["decoration_gold_in_missions"], decorations + 1, changes + 1
        # Landmarks never run out: each level is a visible addition and costs more than the last.
        while upgrades >= total and vehicles >= E["vehicle_steps"]:
            cost = E["landmark_gold"]["base"] * E["landmark_gold"]["growth"] ** landmarks
            if gold < cost:
                break
            gold, landmarks, changes = gold - cost, landmarks + 1, changes + 1
        g, _ = reward(done)
        gold += ads * g * E["ad"]["gold_share_of_mission"]
        gold -= min(gold, income * E["weekly_project_share"])
        idle += changes == 0
        best_hoard = max(best_hoard, gold / max(income, 1))
    return dict(ends=ends, done=done, upgrades=upgrades, vehicles=vehicles, decorations=decorations, landmarks=landmarks, idle=idle, hoard=best_hoard, days=round(days * attendance))


def main():
    print(f"{'player':9}{'ads':>4}  region ends (day)                          story  city  vehicle  decor  landmark  quiet days  biggest saving")
    for name, (minutes, attendance) in PLAYERS.items():
        for ads in (0, 3):
            r = simulate(minutes, attendance, ads)
            ends = ", ".join(f"{k} {v}" for k, v in r["ends"].items()) or "-"
            print(f"{name:9}{ads:>4}  {ends:43}{r['done']:>5}{r['upgrades']:>6}{r['vehicles']:>9}{r['decorations']:>7}{r['landmarks']:>10}{r['idle']:>8}/{r['days']}{r['hoard']:>12.1f} days")


if __name__ == "__main__":
    main()
