"""Generate SnowForest versions of Decor and Platforms sprites.

Runs once in GitHub Actions on the snow-assets branch, then removes itself
and the temporary workflow. Preserves canvas size, alpha and Unity sprite
slicing (.meta copied with a fresh GUID) for every image.
"""
import base64
import io
import os
import re
import shutil
import uuid

import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = os.getcwd()
PROJECT = os.path.join(ROOT, "The-Adventures-Of-The-Willow-2.0")
SRC = os.path.join(PROJECT, "Assets/TAOTW2.0/Game/Background/Forest/Decor and Platforms")
DST = os.path.join(PROJECT, "Assets/TAOTW2.0/Game/Background/SnowForest")
DST_META = DST + ".meta"
MAP_HINTS = ("norm", "normal", "mask", "specular")


def snow_transform(im, strength=1.0, seed=7):
    im = im.convert("RGBA")
    arr = np.array(im).astype(np.float32)
    rgb, alpha = arr[..., :3], arr[..., 3]
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    mx = rgb.max(axis=2)
    hsv = np.array(Image.fromarray(rgb.astype(np.uint8)).convert("HSV")).astype(np.float32)
    hue, hsv_sat = hsv[..., 0] / 255.0, hsv[..., 1] / 255.0
    veg = ((hue > 0.11) & (hue < 0.48) & (hsv_sat > 0.18)).astype(np.float32)
    green_dom = np.clip(veg * (0.35 + hsv_sat), 0, 1)
    snow_mix = np.clip(green_dom * (0.12 + 0.85 * (mx / 255.0)) * strength, 0, 0.92)
    icy = np.stack([np.full_like(r, 205), np.full_like(r, 232), np.full_like(r, 240)], axis=2)
    icy = icy * (0.72 + 0.38 * (mx / 255.0))[..., None]
    out = rgb * (1 - snow_mix[..., None]) + icy * snow_mix[..., None]
    lum = (0.299 * out[..., 0] + 0.587 * out[..., 1] + 0.114 * out[..., 2])[..., None]
    out = lum + (out - lum) * 0.82
    out[..., 0] *= 0.94
    out[..., 2] = np.clip(out[..., 2] * 1.07 + 6, 0, 255)
    solid = alpha > 128
    if solid.any() and not solid.all():
        above = np.zeros_like(solid)
        above[1:] = solid[:-1]
        top_edge = solid & ~above
        h = im.height
        thick = max(3, int(round(h * 0.016 * strength)))
        rng = np.random.default_rng(seed)
        noise = ndimage.gaussian_filter(
            rng.random((h, im.width)).astype(np.float32), sigma=max(2, h // 300)
        )
        noise = (noise - noise.min()) / max(np.ptp(noise), 1e-6)
        cap = np.zeros((h, im.width), dtype=np.float32)
        for d in range(thick):
            shifted = np.zeros_like(top_edge)
            if d == 0:
                shifted = top_edge
            else:
                shifted[d:] = top_edge[:-d]
            cap = np.maximum(cap, shifted * (1.0 - d / thick))
        cap = np.clip(cap * solid * (0.55 + 0.45 * noise) * 1.15 * strength, 0, 0.96)
        snow_col = np.stack(
            [np.full_like(r, 242), np.full_like(r, 248), np.full_like(r, 252)], axis=2
        )
        out = out * (1 - cap[..., None]) + snow_col * cap[..., None]
    out = np.clip(out, 0, 255)
    out[alpha == 0] = 0
    return Image.fromarray(np.dstack([out, alpha]).astype(np.uint8), "RGBA")


def new_guid(name):
    return uuid.uuid5(uuid.NAMESPACE_URL, "snowforest:" + name).hex


def write_meta(src_png, dst_png):
    src_meta = src_png + ".meta"
    if not os.path.exists(src_meta):
        print("no meta for", src_png)
        return
    text = open(src_meta, encoding="utf-8").read()
    text = re.sub(r"^guid: [0-9a-f]+", "guid: " + new_guid(os.path.basename(dst_png)), text, count=1, flags=re.M)
    open(dst_png + ".meta", "w", encoding="utf-8").write(text)


def main():
    os.makedirs(DST, exist_ok=True)
    # AI-generated snow version of Forest_Decor_06, supplied as base64 text
    b64_path = os.path.join(ROOT, "tools/snow-assets/forest_decor_06_snow.png.b64")
    decor06_ai = Image.open(io.BytesIO(base64.b64decode(open(b64_path).read()))).convert("RGBA")

    count = 0
    for dirpath, dirnames, filenames in os.walk(SRC):
        if os.path.basename(dirpath) == "Snow":
            dirnames[:] = []
            continue
        dirnames[:] = [d for d in dirnames if d != "Snow"]
        for name in sorted(filenames):
            if not name.lower().endswith(".png"):
                continue
            src = os.path.join(dirpath, name)
            dst = os.path.join(DST, name)
            original = Image.open(src).convert("RGBA")
            if name == "Forest_Decor_06.png":
                result = decor06_ai.resize(original.size, Image.LANCZOS)
                result.putalpha(original.getchannel("A"))
            elif any(h in name.lower() for h in MAP_HINTS):
                shutil.copyfile(src, dst)
                result = None
            else:
                result = snow_transform(original)
            if result is not None:
                assert result.size == original.size, (name, result.size, original.size)
                result.save(dst)
            write_meta(src, dst)
            count += 1
            print(name, original.size)
    print("generated", count, "images in", DST)
    assert count == 41, count

    folder_meta = (
        "fileFormatVersion: 2\n"
        "guid: " + new_guid("SnowForest") + "\n"
        "folderAsset: yes\n"
        "DefaultImporter:\n"
        "  externalObjects: {}\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n"
    )
    open(DST_META, "w", encoding="utf-8").write(folder_meta)

    # Remove the temporary generator and workflow; only assets stay.
    shutil.rmtree(os.path.join(ROOT, "tools/snow-assets"), ignore_errors=True)
    wf = os.path.join(ROOT, ".github/workflows/snow-assets-generate.yml")
    if os.path.exists(wf):
        os.remove(wf)


if __name__ == "__main__":
    main()
