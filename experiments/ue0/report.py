"""Summarize individual standalone runs using nearest-rank percentiles."""
import csv
import hashlib
import json
import math
import statistics
import struct
import sys
from pathlib import Path


def stats(path):
    with path.open(encoding="utf-8-sig") as stream:
        rows = list(csv.DictReader(stream))
    times = sorted(float(row["frame_ms"]) for row in rows)
    if not times or float(rows[-1]["elapsed"]) < 59 or min(times) <= 0:
        raise ValueError(f"Incomplete run {path}")
    def percentile(p):
        return times[math.ceil(len(times)*p)-1]
    return dict(fps=1000/statistics.mean(times), median_ms=statistics.median(times),
                p95_ms=percentile(.95), p99_ms=percentile(.99),
                projected_min=min(int(row["projected"]) for row in rows),
                peak_MiB=max(int(row["working_bytes"]) for row in rows)/2**20)


def summarize(folder):
    results = {}
    for mode in ("A","B"):
        for load in (0,200,400):
            key = f"{mode}-{load}"
            runs = [stats(folder/f"{key}-{i}.csv") for i in range(1,4)]
            aggregate = {}
            for column in runs[0]:
                values = [run[column] for run in runs]
                aggregate[column] = dict(median=statistics.median(values), spread=max(values)-min(values))
            results[key] = dict(runs=runs, aggregate=aggregate)
    return results


def manifest(folder):
    images = {}
    for i, view in enumerate(("tactical","developed","boundary"),1):
        for name in (view, f"A{i}", f"B{i}"):
            image = (folder/f"{name}.png").read_bytes()
            if image[:8] != b"\x89PNG\r\n\x1a\n" or struct.unpack(">II", image[16:24]) != (1920,1080):
                raise ValueError(name)
            images[name] = dict(sha256=hashlib.sha256(image).hexdigest(), view=view,
                                tick=0 if name != view else int((folder/f"{view}.tick").read_text().strip()),
                                settings="Godot Compatibility Medium" if name == view else "UE standalone 100%",
                                differences="See docs/ue0/RESULTS.md")
    return images


if __name__ == "__main__":
    folder = Path(__file__).resolve().parent / "Local"
    action = {"frames":summarize, "images":manifest}[sys.argv[1]]
    (folder/f"{sys.argv[1]}.json").write_text(json.dumps(action(folder), indent=2))
