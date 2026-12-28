#!/usr/bin/env python3
"""Fabrique les missions chargées de l'auto-test à partir de autotest.miz.

    pip install pydcs
    python3 missions/generer.py

Toutes les unités sont immortelles : la charge reste la même d'un essai à l'autre.
Les positions vont avec les scènes de lua/loucetios_autotest.lua.
"""
import logging
import math
import os
import warnings

warnings.filterwarnings("ignore")
import dcs
from dcs import planes, ships, task, vehicles
from dcs.mapping import Point

logging.disable(logging.CRITICAL)
HERE = os.path.dirname(os.path.abspath(__file__))
A, G, D, U = vehicles.Armor, vehicles.Artillery, vehicles.AirDefence, vehicles.Unarmed

# Une rangée = un type. Les deux camps se font face de part et d'autre de la piste de Senaki.
BLUE = [A.M_1_Abrams, A.M_2_Bradley, A.Leopard_2, A.M_113, D.Vulcan, A.M_1_Abrams, A.M_2_Bradley, G.M_109, U.M_818, U.Hummer]
RED = [A.T_72B, A.BMP_2, A.T_90, A.BTR_80, D.ZSU_23_4_Shilka, A.T_80UD, A.BMP_3, G.SAU_Msta, U.Ural_375, U.Ural_375]
FLEET = [ships.TICONDEROG, ships.PERRY, ships.USS_Arleigh_Burke_IIa, ships.Dry_cargo_ship_1, ships.Dry_cargo_ship_2]
WINGS = [planes.F_15C, planes.Mirage_2000_5, planes.Tornado_GR4, planes.F_4E]

# niveau : véhicules par rangée, rangées par camp, navires, patrouilles de 4 avions
LEVELS = {1: (16, 3, 4, 5), 2: (24, 6, 10, 13), 3: (34, 10, 20, 25)}

FIELD, AXIS = (-281782, 647279), math.radians(94.7)   # piste de Senaki
SEA = (-310000, 590000)
SKY, HEIGHT, SPEED = (-300000, 600000), 3000, 200


def tasks(group, *more):
    group.points[0].tasks.append(task.SetImmortalCommand(True))
    group.points[0].tasks.extend(more)


def build(level):
    per_row, rows, boats, wings = LEVELS[level]
    m = dcs.Mission()
    m.load_file(os.path.join(HERE, "autotest.miz"))
    usa, russia = m.country("USA"), m.country("Russia")
    here = lambda x, y: Point(x, y, m.terrain)
    count = 11  # avions déjà présents dans la mission d'origine

    ux, uy = math.cos(AXIS), math.sin(AXIS)
    for side, country, kinds in ((1, usa, BLUE), (-1, russia, RED)):
        facing = math.degrees(AXIS) + (-90 if side == 1 else 90)
        for r in range(rows):
            across = side * (120 + 40 * r)
            for start in range(0, per_row, 8):
                size = min(8, per_row - start)
                at = lambda i: ((start + i - (per_row - 1) / 2) * 40)
                spot = lambda i: here(FIELD[0] + at(i) * ux - across * uy, FIELD[1] + at(i) * uy + across * ux)
                g = m.vehicle_group(country, "%s %d-%d" % ("SUD" if side == 1 else "NORD", r + 1, start // 8 + 1), kinds[r], spot(0), facing % 360, size)
                for i, u in enumerate(g.units):
                    u.position, u.heading = spot(i), facing % 360
                tasks(g, task.OptROE(task.OptROE.Values.OpenFire), task.OptAlarmState(2))
                count += size

    for i in range(boats):
        g = m.ship_group(usa, "FLOTTE %d" % (i + 1), FLEET[i % len(FLEET)], here(SEA[0] + 350 * (i // 4), SEA[1] + 300 * (i % 4) - 450), 0)
        tasks(g, task.OptROE(task.OptROE.Values.WeaponHold))
        count += 1

    for i in range(wings):
        p = here(SKY[0] + 220 * (i % 5) - 440, SKY[1] - 260 * (i // 5))
        g = m.flight_group_inflight(usa, "PATROUILLE %d" % (i + 1), WINGS[i % len(WINGS)], p, HEIGHT, SPEED * 3.6, task.Nothing, 4)
        g.add_waypoint(here(p.x, p.y + 100000), HEIGHT, SPEED * 3.6)
        for u in g.units:
            u.heading = 90
        tasks(g, task.OptROE(task.OptROE.Values.WeaponHold), task.OptReactOnThreat(task.OptReactOnThreat.Values.NoReaction))
        count += 4

    m.save(os.path.join(HERE, "autotest_%d.miz" % level))
    return count


if __name__ == "__main__":
    for n in sorted(LEVELS):
        print("niveau %d : %d unités" % (n, build(n)))
