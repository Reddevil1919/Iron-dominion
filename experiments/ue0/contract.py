"""Validate the local UE0 interchange before launching the viewer."""
import json
import math
import sys
from pathlib import Path

HEADER = dict(version=1, scenario="desert_supply", hz=20, perspective=1,
              units="m", axes="x-east,z-south,y-up")
KINDS = set("Headquarters Barracks TankFactory Airport ResearchCenter SupplyCenter PowerPlant Tank InfantrySquad SupplyTruck ConstructionBulldozer MobileAirDefense ReconHelicopter".split())


def unreal(x, z, y=0):
    return -100*z, 100*x, 100*y


def require(value, message):
    if not value:
        raise ValueError(message)


def validate(data):
    require(isinstance(data, dict) and all(data.get(k) == v for k, v in HEADER.items()), "invalid header")
    frames = data.get("frames")
    require(isinstance(frames, list) and len(frames) == 201, "expected ticks 0..200")
    identities = {}
    for tick, frame in enumerate(frames):
        require(frame["tick"] == tick and type(frame["tick"]) is int, "invalid tick")
        require(frame["events"] in ([], ["move-accepted"]), "invalid events")
        previous = 0
        for actor in frame["actors"]:
            key = actor["id"]
            require(type(key) is int and previous < key <= 2147483647, "duplicate or unordered ID")
            previous = key
            require(actor["kind"] in KINDS and actor["team"] == 1 and actor["visible"] is True,
                    "unexpected or hidden actor")
            require(type(actor["moving"]) is bool, "movement")
            for field, low, high in (("x",-128,128), ("z",-128,128), ("y",0,20),
                                     ("yaw",-360,360), ("width",0,32), ("depth",0,32)):
                value = actor[field]
                require(type(value) in (float,int) and low <= value <= high, field)
            identity = (actor["kind"], actor["width"], actor["depth"])
            require(identities.setdefault(key, identity) == identity, "identity changed")
    return frames


def audit(path):
    frames = validate(json.loads(Path(path).read_bytes()))
    for tick, expected_z in [(0,52), (100,37), (200,52)]:
        actors = {a["id"]: a for a in frames[tick]["actors"]}
        require(set(actors) == {1,2,7,*range(18,28)}, "fixture roster")
        tank = actors[24]
        require(tank["kind"] == "Tank" and math.dist((tank["x"],tank["z"]), (-80,expected_z)) <= .01,
                f"tank at {tick}: {tank}")
        print(tick, sorted(actors), unreal(tank["x"], tank["z"]))
    return frames


if __name__ == "__main__":
    audit(sys.argv[1])
