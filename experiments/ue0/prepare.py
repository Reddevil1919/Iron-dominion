"""Bake authored OBJ triangles into text sections. Positions stay in simulation metres."""
import math
from pathlib import Path
from contract import KINDS

ROOT = Path(__file__).resolve().parent
ASSETS = ROOT.parents[1] / "game/Assets"
LOCAL = ROOT / "Local"
KIT = ASSETS / "DesertKit"
MODELS = dict(Headquarters="headquarters", Barracks="barracks", TankFactory="tank_factory",
              ResearchCenter="research_center", Airport="airport", SupplyCenter="supply_center",
              PowerPlant="power_plant", ConstructionBulldozer="support_builder",
              SupplyTruck="support_truck", MobileAirDefense="support_defense",
              ReconHelicopter="support_helicopter")


def obj(path, offset=(0,0,0), paint=None):
    vertices, finishes = [], []
    for line in path.read_text().splitlines():
        fields = line.split()
        if not fields:
            continue
        if fields[0] == "v":
            vertices.append(tuple(float(v)+d for v,d in zip(fields[1:],offset)))
        elif fields[0] == "vt":
            finishes.append(int(float(fields[1])*8))
        elif fields[0] == "f":
            face = [token.split("/") for token in fields[1:]]
            color = paint if paint is not None else finishes[int(face[0][1])-1]
            for i in range(1,len(face)-1):
                yield color, [vertices[int(face[k][0])-1] for k in (0,i,i+1)]


def block(x,y,z,w,h,d,paint):
    corners = [(x+i*w/2,y+j*h/2,z+k*d/2) for i in (-1,1) for j in (-1,1) for k in (-1,1)]
    for a,b,c,e in [(0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(0,2,6,4),(1,5,7,3)]:
        yield paint, [corners[a],corners[b],corners[c]]
        yield paint, [corners[a],corners[c],corners[e]]


def model(kind):
    if kind == "Tank":
        for part, position, color in [("hull",(0,0,0),7), ("turret",(0,1.43,0),7), ("gun",(0,1.81,-1.12),2)]:
            yield from obj(ASSETS / f"ReferenceTank/tank-{part}-lod1.obj", position, color)
        for side in (-1,1):
            yield from block(side*1.42,.36,0,.72,.69,4.5,2)
            yield from block(side*1.17,1.27,.28,.35,.05,1,5)
    elif kind == "InfantrySquad":
        for x,z in [(-1,0),(1,0),(0,-1),(0,1)]:
            yield from block(x,1.12,z,.52,.78,.34,7)
            yield from block(x,1.63,z,.36,.32,.38,5)
            yield from block(x+.22,1.23,z-.37,.12,.14,1,2)
            for side in (-1,1):
                yield from block(x+.14*side,.38,z,.2,.76,.25,1)
    else:
        yield from obj(KIT / (MODELS[kind]+".obj"))
        if kind == "ReconHelicopter":
            for angle in (0,1):
                yield from block(0,2.5,0,8 if angle else .15,.04,.15 if angle else 8,2)


def landscape(enhanced):
    # Flat playable floor, dune ridges beyond the map. Shared edges across tiles.
    def point(x,z):
        edge = min(1, max(0, (max(abs(x),abs(z))-135)/55))
        y = edge*(14+8*math.sin(.05*x)+5*math.cos(.11*z))
        return (x,y,z)

    for x in range(-400,400,5):
        for z in range(-400,400,5):
            noise = math.sin(x*.047+z*.04) + math.cos(z*.09-x*.021)
            tone = 8 if noise > .1 else 9
            if enhanced and noise < -1:
                tone = 10
            a,b,c,d = point(x,z),point(x,z+5),point(x+5,z+5),point(x+5,z)
            yield tone,[a,b,c]
            yield tone,[a,c,d]

    def strip(start,end,width,height,tone):
        x,z = start
        u,v = end
        length = math.dist(start,end)
        dx,dz = (z-v)*width/length, (u-x)*width/length
        a,b = (x-dx,height,z-dz),(x+dx,height,z+dz)
        c,d = (u+dx,height,v+dz),(u-dx,height,v-dz)
        yield tone,[a,b,c]
        yield tone,[a,c,d]

    road = [(-134,46.34),(-100,43),(-58,29),(-25,12),(0,0)]
    for start,end in zip(road,road[1:]):
        yield from strip(start,end,4.6,.018,11)
        yield from strip(start,end,2.95,.035,12)
        if enhanced:
            for side in (-1,1):
                offset = 2.7*side
                yield from strip((start[0],start[1]+offset),(end[0],end[1]+offset),.05,.06,4)
    yield from strip((-74,35),(-66,78),2,.012,13)
    if enhanced:
        for x,z,w,d in [(-92,48,11,9),(-76,24,14,10),(-92,74,10,12),(-109,32,9,11),
                        (-50,27,16,14),(-58,51,8,10),(-111,65,8,10)]:
            yield from block(x,.02,z,w+1.5,.12,d+1.5,11)
            yield from block(x,.06,z,w+.6,.09,d+.6,0)
        for i in range(26):
            x,z = -117+i*2.7, 10+math.sin(i*.6)*3
            yield from obj(KIT/"namaqualand_rock.obj",(x,0,z),10)
        for lane in (-1,1):
            for i in range(55):
                yield from block(-74+8*i/55+lane,.027,35+43*i/55,.39,.02,.32,11)


def bake():
    LOCAL.mkdir(exist_ok=True)
    for kind in sorted(KINDS | {"A","B"}):
        count = 0
        with (LOCAL / (kind+".mesh")).open("w", encoding="ascii") as output:
            triangles = landscape(kind == "B") if kind in ("A","B") else model(kind)
            for paint, points in triangles:
                values = [v for p in points for v in p]
                if len(values) != 9 or not all(math.isfinite(v) for v in values) or not 0 <= paint <= 13:
                    raise ValueError(kind)
                print(paint, *(f"{v:.6f}" for v in values), file=output)
                count += 1
        if not count:
            raise ValueError(kind)
        print(kind, count)


if __name__ == "__main__":
    bake()
