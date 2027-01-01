"""Decode AI snow sprites into SnowForest, then remove temp files."""
import base64
import os
import re
import shutil

ROOT = os.getcwd()
SRC = os.path.join(ROOT, "tools/snow-assets-ai")
DST = os.path.join(
    ROOT,
    "The-Adventures-Of-The-Willow-2.0/Assets/TAOTW2.0/Game/Background/SnowForest",
)
count = 0
groups = {}
for name in sorted(os.listdir(SRC)):
    m = re.match(r"(.+\.png)\.b64(?:\.(\d+))?$", name)
    if m:
        groups.setdefault(m.group(1), []).append((int(m.group(2) or 0), name))
for png, parts in sorted(groups.items()):
    text = "".join(open(os.path.join(SRC, n)).read() for _, n in sorted(parts))
    data = base64.b64decode(text)
    open(os.path.join(DST, png), "wb").write(data)
    count += 1
    print(png, len(data))
print("decoded", count)
assert count == 26, count
shutil.rmtree(SRC)
wf = os.path.join(ROOT, ".github/workflows/snow-assets-ai.yml")
if os.path.exists(wf):
    os.remove(wf)
