import json
import unittest
from pathlib import Path
from contract import HEADER, unreal, validate


class Contract(unittest.TestCase):
    def setUp(self):
        self.actor = json.loads(Path(__file__).with_name("example-frame.json").read_text())["actors"][0]
        self.frames = [dict(tick=i, actors=[], events=[]) for i in range(201)]
        self.data = dict(HEADER, frames=self.frames)

    def test_axes(self):
        self.assertEqual(unreal(0,0), (0,0,0))
        self.assertEqual(unreal(1,0), (0,100,0))
        self.assertEqual(unreal(0,1), (-100,0,0))
        for x,z in [(-128,128), (128,-128), (12.345,-2.34)]:
            north,east,up = unreal(x,z,12)
            self.assertAlmostEqual(east/100, x, delta=.01)
            self.assertAlmostEqual(-north/100, z, delta=.01)
            self.assertEqual(up,1200)

    def test_lifetime_and_heading(self):
        self.frames[1]["actors"] = [dict(self.actor, yaw=90)]
        self.assertEqual([len(f["actors"]) for f in validate(self.data)[:3]], [0,1,0])
        self.frames[1]["actors"][0]["yaw"] = 361
        with self.assertRaises(ValueError):
            validate(self.data)

    def test_invalid(self):
        with self.assertRaises(ValueError):
            validate(dict(self.data, version=2))
        with self.assertRaises(ValueError):
            validate(json.loads(json.dumps(self.data)[:-2]))
        self.frames[9]["tick"] = -1
        with self.assertRaises(ValueError):
            validate(self.data)
        self.frames[9]["tick"] = 9
        for bad in [[self.actor]*2, [dict(self.actor, visible=False)], [dict(self.actor, team=2)]]:
            self.frames[9]["actors"] = bad
            with self.assertRaises(ValueError):
                validate(self.data)


class Reporting(unittest.TestCase):
    def test_percentiles_and_incomplete_run(self):
        from tempfile import TemporaryDirectory
        from report import stats
        with TemporaryDirectory() as tmp:
            path = Path(tmp) / "test.csv"
            path.write_text("elapsed,frame_ms,projected,working_bytes\n0,10,200,1048576\n")
            with self.assertRaises(ValueError):
                stats(path)
            with path.open("a") as stream:
                stream.write("60,30,198,2097152\n")
            self.assertEqual(stats(path), dict(fps=50, median_ms=20, p95_ms=30, p99_ms=30,
                                               projected_min=198, peak_MiB=2))

    def test_exported_route(self):
        from contract import audit
        path = Path(__file__).with_name("Local") / "replay.json"
        if not path.is_file():
            self.skipTest("Run Export first")
        frames = audit(path)
        self.assertEqual([r["tick"] for r in frames if r["events"]], [1,101])
        tank = [next(a for a in row["actors"] if a["id"] == 24) for row in frames]
        self.assertTrue(any(a["moving"] for a in tank))
        self.assertEqual(next(a["yaw"] for a in tank if a["z"] < 52), 0)
        self.assertEqual(abs(next(a["yaw"] for a in tank[101:] if a["z"] > 37)), 180)
        self.assertEqual(next(a["yaw"] for a in frames[0]["actors"] if a["id"] == 18), -90)
