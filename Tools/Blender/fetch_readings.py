"""
Fetches the passages of readings.tsv, for the voices that cut_sounds.py cuts, into <packs folder>/readings:

    python Tools/Blender/fetch_readings.py <packs folder>

They are LibriVox recordings, all in the public domain, kept by the Internet Archive. Only the seconds that are needed
are asked for (the files have a constant bit rate, so a time is a place in the file). The reader's page is
librivox.org/reader/<number>. The words were found with the transcripts of the Multilingual LibriSpeech set.
"""
import os
import sys
import time
import urllib.request

out = os.path.join(sys.argv[1], "readings")
os.makedirs(out, exist_ok=True)
with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "readings.tsv"), encoding="utf-8") as table:
    rows = [line.rstrip("\n").split("\t") for line in table][1:]
for name, _, path, start, end in rows:
    file = os.path.join(out, name + ".mp3")
    if os.path.exists(file):
        continue
    rate = 16000 if path.endswith("_128kb.mp3") else 8000
    ask = urllib.request.Request("https://archive.org/download/" + path, headers={"Range": f"bytes={int(float(start) * rate)}-{int(float(end) * rate)}"})
    with urllib.request.urlopen(ask, timeout=60) as answer, open(file, "wb") as f:
        f.write(answer.read(int((float(end) - float(start) + 1) * rate)))
    print(name)
    time.sleep(0.5)
