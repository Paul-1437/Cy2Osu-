"""Make a local, unranked practice copy of an exported mania set for song select."""
import argparse
from pathlib import Path
import re
from zipfile import ZipFile, ZIP_DEFLATED


def convert(data):
    text = data.decode("utf-8-sig")
    if not re.search(r"(?m)^Mode:[ \t]*3[ \t]*\r?$", text):
        return None
    # Keep mania objects (including 128 hold flags) for lazer's legacy decoder.
    columns = max(1, round(float(re.search(r"(?m)^CircleSize:([0-9. ]+)", text)[1])))
    text = re.sub(r"(?m)^Mode:[ \t]*3", "Mode: 0", text)
    text = re.sub(r"(?m)^BeatmapID:[^\r\n]*", "BeatmapID:0", text)
    text = re.sub(r"(?m)^BeatmapSetID:[^\r\n]*", "BeatmapSetID:-1", text)
    text = text.replace("Version:", "Version:Cy2 ", 1)
    head, tail = text.split("[HitObjects]", 1)

    def centre(match):
        column = min(columns - 1, int(match[1]) * columns // 512)
        return str(round(512 * (column + .5) / columns))

    return (head + "[HitObjects]" + re.sub(r"(?m)^(\d+)(?=,)", centre, tail)).encode()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    path = parser.parse_args().source
    output = path.with_suffix(".cy2.osz")
    with ZipFile(path) as source:
        charts = {}
        for name in source.namelist():
            if name.lower().endswith(".osu"):
                chart = convert(source.read(name))
                if chart:
                    charts[name] = chart
        if not charts:
            parser.error("No mania difficulties found")
        with ZipFile(output, "x", compression=ZIP_DEFLATED) as dest:
            for name in source.namelist():
                if name in charts:
                    dest.writestr(name, charts[name])
                elif not name.lower().endswith((".osu", ".osb")):
                    dest.writestr(name, source.read(name))
    print(f"{len(charts)} difficulties written to {output}")


if __name__ == "__main__":
    main()
