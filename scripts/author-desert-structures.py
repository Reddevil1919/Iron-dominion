"""Generate the original Desert Supply infrastructure and support fleet."""
import argparse
import math
import runpy
import sys
from pathlib import Path

import bpy
from mathutils import Vector

kit = runpy.run_path(str(Path(__file__).with_name("author-reference-tank.py")))
parts = kit["parts"]
materials = kit["materials"]
box, disc, shell = (kit[name] for name in ("box", "disc", "shell"))
WALL, STEEL, ROOF, GLASS, TRIM, TEAM, SIGNAL, DARK = range(8)


def beam(group, name, start, end, width, finish=STEEL):
    length = math.dist(start, end)
    at = tuple((a + b) / 2 for a, b in zip(start, end))
    obj = box(group, name, at, (width, length, width), finish, 0)
    aim = Vector(kit["point"](*(b - a for a, b in zip(start, end))))
    obj.rotation_euler = aim.to_track_quat("Z", "Y").to_euler()


def chamfer(w, d, c, z=0):
    return [(x, y + z) for x, y in
            [(-w+c,-d),(w-c,-d),(w,-d+c),(w,d-c),(w-c,d),(-w+c,d),(-w,d-c),(-w,-d+c)]]


def podium(g):
    shell(g, "Chamfered poured concrete foundation", [(0.02,chamfer(4.94,4.89,.47)),
          (.21,chamfer(4.84,4.76,.46))], TRIM, .025)


def ribs(g, name, y, z, count, span, width=.07):
    for i in range(count):
        x = (i/(count-1)-.5)*span
        box(g, name, (x,y,z), (width,.085,.42), DARK, 0)


def vents(g, x, y, z, span=1.3):
    box(g, "Pressed air handler", (x,y,z), (span,.42,.88), STEEL, .07)
    for i in range(6):
        box(g, "Steel ventilation louver", (x+(i-2.5)*span/7,y+.225,z), (.056,.036,.70), DARK, 0)


def emblem(g, x, y, z, scale):
    box(g, "Identification stencil plate", (x,y,z), (scale,.28,.054), TEAM, .012)
    for i in range(3):
        ob = box(g, "Original three-strike service insignia",
                 (x+(i-1)*scale*.18,y,z+.039), (scale*.085,.166,.031), TRIM, 0)
        ob.rotation_euler.y = -.22


def hq(g, detail=True):
    podium(g)
    shell(g, "Sloped armored bunker and concrete buttress", [
          (.20,chamfer(4.68,3.95,.95,-.4)),(1.28,chamfer(4.35,3.64,.8,-.4)),
          (2.68,chamfer(4.01,3.30,.76,-.42))], WALL, .055)
    shell(g, "Overhanging angled command room", [
          (2.62,chamfer(3.80,2.17,.76,-.33)),(3.30,chamfer(3.65,2.10,.73,-.33)),
          (3.50,chamfer(3.86,2.27,.84,-.33))], STEEL, .045)
    box(g,"Recessed panoramic armored view slit",(0,3.035,1.747),(6.1,.35,.13), GLASS,.036)
    box(g,"Armor lip over observation window",(0,3.30,1.84),(7.25,.16,.44), ROOF,.047)
    for sign in (-1,1):
        shell(g,"Splayed blast wing",[(.22,chamfer(1.00,1.72,.32,2.35)),
          (2.02,chamfer(.85,1.53,.28,2.26)),(2.21,chamfer(.91,1.59,.29,2.26))], WALL,.035).location.x=sign*2.5
        box(g,"Bunker wing steel coping",(sign*2.5,2.24,2.7),(1.78,.16,1.9),STEEL,.05)
    box(g,"Deep blast door recess",(0,1.05,2.95),(2.53,1.67,.18),DARK,.025)
    box(g,"Raised armoured entrance canopy",(0,2.05,3.52),(3.5,.36,2.08),ROOF,.068)
    emblem(g,0,2.06,4.585,1.56)
    vents(g,-.42,3.70,-1.39,1.45)
    vents(g,1.24,3.70,-1.39,1.205)
    disc(g,"Dish azimuth ring",(2.37,3.67,-.97),.64,.30,STEEL)
    dish = shell(g,"Concave dish reflector",[(4.0,chamfer(.03,.03,.008,-1.2)),
      (4.23,chamfer(.83,.81,.52,-1.2)),(4.30,chamfer(.92,.89,.54,-1.2))],TRIM,.019)
    dish.location.x=2.37
    beam(g,"Dish receiver strut",(2.37,4.03,-.97),(2.37,4.77,-.18),.075,DARK)
    for s in (-1,1):
        for t in (-1,1):
            beam(g,"Antenna lattice upright",(-2.7+s*.24,3.47,-1.4+t*.24),(-2.7+s*.07,5.62,-1.4+t*.07),.066,STEEL)
    box(g,"Radar antenna",(-2.70,5.67,-1.40),(1.24,.19,.18),TRIM,.026)
    if detail:
        for x in (-2.46,-1.64,-.82,0,.82,1.64,2.46):
            box(g,"Steel observation mullion",(x,3.03,1.831),(.058,.37,.079),TRIM,.008)
        for sign in (-1,1):
            for i in range(3):
                z=-2.61+i*1.67
                beam(g,"Foundation reinforcement",(sign*4.53,.22,z),(sign*3.94,2.48,z),.20,TRIM)
            for i in range(3):
                box(g,"Cable distribution cabinet",(sign*(1.31+i*.25),.71,-3.71),(.19,.64,.22),STEEL,.022)
        for y in (3.65,4.15,4.65,5.15):
            beam(g,"Antenna cross member",(-2.89,y,-1.4),(-2.52,y+.42,-1.4),.05,STEEL)


def barracks(g):
    podium(g)
    for s in (-1,1):
        x=s*2.53
        box(g,"Insulated expeditionary sleeping module",(x,1.29,-.4),(3.42,2.16,7.5), WALL,.14)
        shell(g,"Pitched folded roof",[(2.32,chamfer(1.87,3.98,.31,-.42)),
              (2.94,chamfer(.29,3.76,.16,-.42))],ROOF,.037).location.x=x
        for i in range(5):
            z=-3.2+i*1.47
            box(g,"Module window visor",(x+s*1.73,1.60,z),(.075,.62,.93), GLASS,.03)
            box(g,"Modular splice frame",(x+s*1.78,1.27,z+.67),(.14,2.16,.07),STEEL,.02)
        box(g,"Mud room portal",(x,1.17,3.37),(1.25,1.67,.11), DARK,.032)
        emblem(g,x,2.05,3.464,1.12)
    box(g,"Covered connecting muster lane",(0,2.40,-.39),(1.99,.14,7.3),STEEL,.045)
    for x in (-.76,.76):
        for z in (-3.83,0,3.19):
            box(g,"Muster lane column",(x,1.29,z),(.13,2.22,.14), STEEL,.02)
    for x in (-.56,0,.56):
        box(g,"Muster line",(x,.225,3.89),(.06,.017,1.0),SIGNAL,0)


def factory(g):
    podium(g)
    box(g,"Deep industrial bay rear wall",(0,1.80,-.96),(9.03,3.22,5.56), STEEL,.11)
    for s in (-1,1):
        box(g,"Portal shoulder wall",(s*3.55,1.72,1.99),(1.95,3.02,3.79), STEEL,.12)
        for z in (-2.9,-.7,1.4,3.47):
            beam(g,"Industrial I-beam column",(s*4.48,.23,z),(s*4.35,3.23,z),.24,TRIM)
        box(g,"Service hatch",(s*3.75,1.16,3.92),(1.05,1.80,.11),DARK,.05)
        box(g,"Loading bay hazard panel",(s*2.72,1.08,3.91),(.19,1.65,.14),SIGNAL,.025)
    shell(g,"Sawtooth assembly hall roof",[(3.18,chamfer(4.74,4.03,.26,-.27)),
          (4.02,chamfer(3.95,3.58,.27,-.48))],ROOF,.038)
    for z in (-2.82,-.84,1.04):
        box(g,"Raised clerestory spine",(0,4.28,z),(7.68,.62,.73),STEEL,.057)
        box(g,"Clerestory protected glazing",(0,4.32,z+.371),(6.92,.29,.045),GLASS,.018)
        box(g,"Clerestory rain cap",(0,4.65,z),(8.12,.16,.91),ROOF,.047)
    box(g,"Dispatch portal lintel",(0,3.22,3.91),(5.85,.33,.43),DARK,.038)
    emblem(g,0,3.22,4.158,1.53)
    for x in (-3.86,3.86):
        vents(g,x,3.48,-2.5,.91)
    for s in (-1,1):
        for i in range(4):
            box(g,"Painted exit shoulder",(s*(2.25+i*.34),.227,4.34),(.17,.018,.72), SIGNAL,0)


def airport(g):
    podium(g)
    # The economy airport has a fixed local two-metre flight offset.
    pad = 1.25
    disc(g,"Low polygon concrete flight deck",(pad,.25,0),3.21,.12,ROOF,sides=12)
    disc(g,"Concrete operations deck",(pad,.296,0),2.64,.041,STEEL,sides=12)
    for x in (-.69,.69):
        box(g,"Painted helipad sidestroke",(pad+x,.329,0),(.19,.027,2.69),SIGNAL,0)
    box(g,"Painted helipad crossbar",(pad,.329,0),(1.45,.027,.22),SIGNAL,0)
    shell(g,"Tapered operations tower",[(.20,chamfer(1.14,1.48,.34,-2.84)),
      (2.08,chamfer(.91,1.31,.29,-2.84))], WALL,.037).location.x=-3.60
    box(g,"Air traffic observation glazing",(-3.56,2.18,-2.81),(2.02,.56,2.75),GLASS,.085)
    box(g,"Angled tower canopy",(-3.56,2.55,-2.81),(2.24,.18,2.85),ROOF,.06)
    beam(g,"Airfield aerial",(-3.6,2.58,-3.3),(-3.6,3.21,-3.3),.065,TRIM)
    for z in (-3.0,0,3.0):
        for x in (-1.48,4.0):
            box(g,"Flight safety marker",(x,.36,z),(.16,.25,.18),SIGNAL,.026)


def research(g):
    podium(g)
    shell(g,"Angled modular laboratory",[(.20,chamfer(4.45,3.30,.76,-.6)),
      (2.51,chamfer(4.28,2.99,.68,-.6)),(2.85,chamfer(3.96,2.72,.64,-.6))],STEEL,.055)
    box(g,"Glazed front airlock",(2.07,1.49,2.73),(2.99,2.60,1.59),GLASS,.12)
    box(g,"Airlock blast hood",(2.07,2.84,2.89),(3.37,.23,1.92),TRIM,.05)
    emblem(g,2.07,2.84,3.872,1.30)
    for x in (.78,1.47,2.16,2.85,3.52):
        box(g,"Reinforced airlock mullion",(x,1.48,3.552),(.072,2.35,.12),STEEL,.016)
    disc(g,"Radome support cradle",(-1.98,2.93,-1.41),1.52,.28, DARK,sides=18)
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=3, radius=1, location=kit["point"](-1.98,3.20,-1.41))
    dome=bpy.context.object
    dome.scale=(1.36,1.36,1.48)
    kit["mark"](dome,g,TRIM,"Faceted RF test radome")
    vents(g,1.67,3.08,-2.58,1.55)
    box(g,"Power and data manifold",(-1.42,1.66,2.72),(2.77,.53,.12),DARK,.035)


def supply(g):
    podium(g)
    box(g,"Insulated warehouse back wall",(0,1.46,-1.88),(8.85,2.58,4.84), STEEL,.12)
    shell(g,"Folded warehouse shell",[(2.65,chamfer(4.61,3.87,.3,-.61)),
      (3.46,chamfer(3.69,3.57,.25,-.71))],ROOF,.055)
    for x in (-4.24,0,4.24):
        box(g,"Loading canopy upright",(x,1.27,3.03),(.23,2.1,.26),TRIM,.038)
    for s in (-1,1):
        x=s*2.27
        box(g,"Deep roll-up freight opening",(x,1.27,.56),(3.51,1.88,.10),DARK,.04)
        box(g,"Dock ramp",(x,.32,2.28),(3.15,.22,3.52),WALL,.034)
        emblem(g,x,2.65,3.314,1.31)
        for i in range(5):
            box(g,"Roller door crease",(x,.61+i*.27,.631),(3.34,.042,.06),STEEL,.009)
        container_x=x+s*.95
        box(g,"Covered palletized cargo",(container_x,.67,2.05),(1.17,.81,1.57),WALL,.07)
        for z in (1.74,2.36):
            box(g,"Pallet cargo strap",(container_x,1.091,z),(1.11,.048,.10),SIGNAL,.008)


def power(g):
    podium(g)
    box(g,"Reinforced turbine plinth",(0,1.06,-.78),(8.31,1.66,6.20), WALL,.13)
    box(g,"Generator service gallery",(0,2.12,-.83),(7.86,.39,5.42),ROOF,.084)
    for s in (-1,1):
        x=s*2.51
        disc(g,"Turbine extraction tower",(x,3.43,-1.89),.72,2.38,DARK,sides=16)
        for y in (2.41,4.19,4.66):
            disc(g,"Exhaust flange",(x,y,-1.89),.79,.19,TRIM,sides=16)
        disc(g,"Striped exhaust collar",(x,4.42,-1.89),.735,.19,TEAM,sides=16)
        disc(g,"Cooling fan shroud",(x,2.44,.39),.95,.32,STEEL,sides=16)
        disc(g,"Cooling fan inlet",(x,2.62,.39),.71,.061,DARK,sides=12)
        box(g,"Insulated transformer bank",(x,.73,3.02),(2.35,1.13,1.53),STEEL,.084)
        for i in range(4):
            z=2.58+i*.29
            box(g,"Transformer cooling fin",(x,.77,z),(2.53,.93,.076),DARK,.016)
        for dx in (-.44,.44):
            disc(g,"Ceramic terminal stand",(x+dx,1.43,3.22),.127,.54,TRIM,sides=12)
    box(g,"Generator instrument cabinet",(0,1.37,2.31),(1.35,.97,.28),DARK,.057)
    emblem(g,0,1.68,2.491,.91)


def wheels(g, stations, x, y, radius):
    for s in (-1,1):
        for z in stations:
            disc(g,"Treaded tire or road wheel",(s*x,y,z),radius,.32,DARK,"x",16)
            disc(g,"Service wheel hub",(s*(x+.176),y,z),radius*.57,.043,STEEL,"x",12)
            disc(g,"Wheel retaining plate",(s*(x+.202),y,z),radius*.24,.028,TRIM,"x",10)


def truck(g):
    box(g,"Six-wheel logistics chassis",(0,.59,.08),(2.16,.41,4.82),DARK,.09)
    shell(g,"Forward sloped armored cab",[(.77,chamfer(1.08,.95,.21,-1.24)),
          (1.58,chamfer(1.08,.95,.21,-1.24)),(2.02,chamfer(.97,.67,.20,-1.11))],STEEL,.045)
    shell(g,"Armored windshield band",[(1.52,chamfer(1.086,.958,.21,-1.24)),
          (1.88,chamfer(1.01,.74,.20,-1.12))],GLASS,.018)
    box(g,"Radiator intake",(0,1.14,-2.202),(1.58,.43,.075),DARK,.042)
    for x in (-.68,-.34,0,.34,.68):
        box(g,"Reinforced radiator slat",(x,1.14,-2.251),(.064,.36,.035),TRIM,.013)
    for s in (-1,1):
        box(g,"Mirrored convoy head lamp",(s*.77,.93,-2.23),(.23,.16,.10),SIGNAL,.022)
        box(g,"Cargo bed side panel",(s*1.06,1.20,.79),(.12,.47,2.94),STEEL,.055)
        box(g,"Logistics color flash",(s*1.123,1.28,1.50),(.025,.17,.68),TEAM,.008)
        box(g,"Cargo rack rail",(s*1.045,1.46,.79),(.12,.08,2.91),TRIM,.019)
        box(g,"Underslung fuel saddle",(s*.87,.70,.12),(.43,.40,.68),ROOF,.068)
    box(g,"Weighted bed floor",(0,.99,.83),(2.17,.16,3.12),WALL,.049)
    box(g,"Hinged tailgate",(0,1.19,2.38),(2.15,.46,.16),STEEL,.034)
    wheels(g,(-1.53,.90,1.72),1.0,.43,.405)


def bulldozer(g):
    shell(g,"Welded crawler chassis",[(.36,chamfer(1.10,1.93,.17)),(.95,chamfer(1.25,1.87,.22))],STEEL,.044)
    for s in (-1,1):
        shell(g,"Continuous crawler belt",[(.10,chamfer(.30,1.65,.18)),
              (.44,chamfer(.33,1.87,.22)),(.84,chamfer(.30,1.57,.18))],DARK,.043).location.x=s*1.15
        beam(g,"Hydraulic lift cylinder",(s*.87,1.04,-.58),(s*1.26,.55,-2.28),.19,STEEL)
        beam(g,"Hydraulic polished piston",(s*1.12,.70,-1.84),(s*1.40,.44,-2.64),.113,TRIM)
    wheels(g,(-1.19,-.60,0,.60,1.19),1.31,.43,.31)
    shell(g,"Roll-over protected cab",[(.84,chamfer(.83,.80,.18,.42)),
          (2.0,chamfer(.72,.72,.16,.36))],GLASS,.028)
    box(g,"Cab armor roof",(0,2.065,.35),(1.61,.17,1.63),ROOF,.061)
    for x in (-.76,.76):
        for z in (-.27,1.0):
            beam(g,"Roll-over cage post",(x,.90,z),(x*.94,2.0,z*.96),.115,STEEL)
    box(g,"Rear diesel cover",(0,1.04,1.35),(1.83,.58,.89),STEEL,.075)
    box(g,"Forward engine bonnet",(0,1.20,-1.08),(1.58,.60,1.39),STEEL,.080)
    box(g,"Builder identification stripe",(0,1.51,-1.32),(1.43,.022,.25),TEAM,.005)
    blade = [(-1.49,-2.91),(1.49,-2.91),(1.58,-2.68),(1.44,-2.34),(-1.44,-2.34),(-1.58,-2.68)]
    shell(g,"Concave hardened grading blade",[(.17,blade),(.73,[ (x,z+.17) for x,z in blade]),
          (.93,[(.96*x,z+.27) for x,z in blade])],WALL,.045)
    box(g,"Replaceable blade cutting edge",(0,.17,-2.93),(2.95,.105,.115),TRIM,.019)


def defense(g):
    shell(g,"Faceted six-wheel air-defense carrier",[(.46,chamfer(1.27,2.16,.28)),
          (1.37,chamfer(1.46,2.18,.32)),(1.66,chamfer(1.29,1.76,.31))],STEEL,.049)
    box(g,"Cab armored windscreen",(0,1.42,-1.89),(1.84,.32,.087),GLASS,.025)
    wheels(g,(-1.47,0,1.50),1.42,.48,.45)
    disc(g,"Launcher turntable",(0,1.68,.61),.80,.20,ROOF,sides=18)
    box(g,"Launcher cross cradle",(0,1.96,.65),(1.94,.60,.70),ROOF,.063)
    for s in (-1,1):
        for i in range(2):
            x=s*(.57+i*.35)
            beam(g,"Raked launch sleeve",(x,1.96,1.34),(x,2.66,-.55),.34,STEEL)
            box(g,"Sealed launch end",(x,2.66,-.52),(.29,.26,.13),DARK,.018)
        box(g,"Carrier unit identification",(s*1.43,1.23,.25),(.045,.22,1.06),TEAM,.012)
    beam(g,"Search radar mast",(0,2.00,.84),(0,3.07,.87),.15,TRIM)
    box(g,"Planar search radar",(0,3.16,.91),(1.64,.54,.19),STEEL,.047)
    for x in (-.56,-.28,0,.28,.56):
        box(g,"Radar element",(x,3.16,.80),(.10,.43,.05),TRIM,.01)


def helicopter(g):
    shell(g,"Faceted reconnaissance fuselage",[(.71,chamfer(.56,1.64,.34,-.33)),
          (1.09,chamfer(.98,1.82,.45,-.30)),(1.73,chamfer(.91,1.58,.42,-.22)),
          (2.03,chamfer(.65,1.02,.29,.04))],STEEL,.059)
    shell(g,"Wrap-around angular canopy",[(1.27,chamfer(.91,.90,.36,-1.25)),
          (1.71,chamfer(.94,.77,.38,-1.05)),(2.01,chamfer(.71,.59,.29,-.80))],GLASS,.029)
    for s in (-1,1):
        beam(g,"Cockpit framing",(s*.91,1.35,-1.27),(s*.71,2.03,-.87),.072,ROOF)
        beam(g,"Skid front strut",(s*.72,.97,-1.1),(s*1.12,.30,-1.39),.083,ROOF)
        beam(g,"Skid rear strut",(s*.77,.98,.83),(s*1.12,.30,.91),.083,ROOF)
        beam(g,"Landing skid",(s*1.11,.26,-1.52),(s*1.11,.26,1.46),.12,DARK)
        beam(g,"Upturned skid toe",(s*1.11,.27,-1.52),(s*1.11,.39,-1.89),.116,DARK)
        box(g,"Side identification strip",(s*.96,1.41,.32),(.033,.16,.68),TEAM,.008)
        box(g,"Pressurized engine intake",(s*.54,2.07,.13),(.42,.16,.77),DARK,.04)
    beam(g,"Tapered-tail lower member",(0,1.25,1.11),(0,1.81,3.55),.39,STEEL)
    beam(g,"Tail mast",(0,1.72,3.38),(0,2.62,3.72),.19,STEEL)
    box(g,"Horizontal tailplane",(0,1.78,2.92),(1.72,.115,.52),STEEL,.05)
    disc(g,"Rotor shaft",(0,2.52,0),.13,.54,TRIM,sides=12)
    disc(g,"Nose optical sensor",(0,.91,-1.80),.23,.27,DARK,sides=12)


def write_model(output, key):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in parts[key]:
        for layer in list(obj.data.uv_layers):
            obj.data.uv_layers.remove(layer)
        uv = obj.data.uv_layers.new(name="Surface class")
        index = materials.index(obj.data.materials[0])
        for loop in uv.data:
            loop.uv = ((index + .5) / 8, .5)
        obj.select_set(True)
    target = output / (key + ".obj")
    bpy.ops.wm.obj_export(filepath=str(target), export_selected_objects=True,
                         forward_axis="NEGATIVE_Z", up_axis="Y", export_triangulated_mesh=True,
                         export_materials=False, export_normals=True, export_uv=True)
    lines = [line for line in target.read_text().splitlines() if not line.startswith(("o ", "g "))]
    target.write_text("o " + key + "\n" + "\n".join(lines) + "\n")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--output", required=True, type=Path)
    opts = parser.parse_args(sys.argv[sys.argv.index("--") + 1:])
    opts.output.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for name in ("Concrete", "Coated steel", "Roof", "Optics", "Trim", "Team", "Signal", "Recess"):
        materials.append(bpy.data.materials.new(name))
    models = {
        "headquarters": hq, "headquarters-far": lambda group: hq(group, False),
        "barracks": barracks, "tank_factory": factory, "airport": airport,
        "research_center": research, "supply_center": supply, "power_plant": power,
        "support_truck": truck, "support_builder": bulldozer, "support_defense": defense, "support_helicopter": helicopter,
    }
    for key, model in models.items():
        parts[key] = []
        model(key)
        write_model(opts.output, key)


if __name__ == "__main__":
    main()
