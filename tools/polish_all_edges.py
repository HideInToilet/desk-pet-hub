import os
import zipfile
from collections import deque
import numpy as np
from PIL import Image, ImageDraw

HUB_ROOT = r"C:\Users\liylei\.gemini\antigravity\scratch\desk-pet-hub"
SPRITES_DIR = os.path.join(HUB_ROOT, "Assets", "Sprites")
RAW_DIR = os.path.join(HUB_ROOT, "art_raw")
BRAIN = r"C:\Users\liylei\.gemini\antigravity\brain\b89b1484-aa35-41fc-a612-34edfde99fb7"

# Exact verified trapped white background pockets in 512x512 sprite space:
# filename -> list of (x0, y0, x1, y1) search boxes where near-white paper pixels should be cleared!
TRAPPED_POCKET_BOXES = {
    "fr_lyx_special.png": [
        (305, 224, 358, 304),   # Huge 699px V-sign hand-to-cheek/collar white pocket!
        (188, 254, 214, 272),   # Small under-chin/ponytail white gap!
    ],
    "fr_lyx_mouse_idle.png": [
        (188, 256, 214, 274),   # Under-chin/ponytail white gap
        (360, 174, 378, 214),   # Right hair-strand loop gap
    ],
    "fr_lyx_mouse_tap.png": [
        (188, 256, 214, 274),   # Under-chin/ponytail white gap
        (360, 174, 378, 214),   # Right hair-strand loop gap
    ],
    "fr_lyx_kb_left.png": [
        (165, 256, 198, 274),   # Under-chin/ponytail white gap
        (338, 174, 360, 214),   # Right hair-strand loop gap
    ],
    "fr_lyx_sleep.png": [
        (188, 256, 214, 274),   # Under-chin/ponytail white gap
        (360, 174, 378, 214),   # Right hair-strand loop crescent
    ],
    "fr_gyn_sleep.png": [
        (276, 302, 306, 324),   # Neck-to-ponytail white gap
    ],
    "fr_msy_special.png": [
        (155, 258, 178, 292),   # Cheek-to-left-fist white gap
    ],
    "hp_harry_kb_left.png": [
        (320, 284, 358, 314),   # Raised-arm-to-ear/robe white gap
    ],
}


def flood_exterior_alpha(alpha: np.ndarray, thresh: int = 20) -> np.ndarray:
    """Returns mask of transparent pixels connected to the 4 outer borders (excludes internal punched eye holes!)."""
    h, w = alpha.shape
    trans = alpha < thresh
    ext = np.zeros((h, w), dtype=bool)
    q = deque()
    for x in range(w):
        if trans[0, x]:
            ext[0, x] = True
            q.append((0, x))
        if trans[h - 1, x] and not ext[h - 1, x]:
            ext[h - 1, x] = True
            q.append((h - 1, x))
    for y in range(h):
        if trans[y, 0] and not ext[y, 0]:
            ext[y, 0] = True
            q.append((y, 0))
        if trans[y, w - 1] and not ext[y, w - 1]:
            ext[y, w - 1] = True
            q.append((y, w - 1))
    while q:
        cy, cx = q.popleft()
        for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            ny, nx = cy + dy, cx + dx
            if 0 <= ny < h and 0 <= nx < w and trans[ny, nx] and not ext[ny, nx]:
                ext[ny, nx] = True
                q.append((ny, nx))
    return ext


def dilate4(mask: np.ndarray) -> np.ndarray:
    h, w = mask.shape
    out = mask.copy()
    out[:-1, :] |= mask[1:, :]
    out[1:, :] |= mask[:-1, :]
    out[:, :-1] |= mask[:, 1:]
    out[:, 1:] |= mask[:, :-1]
    return out


def clear_trapped_pockets(arr: np.ndarray, boxes: list[tuple[int, int, int, int]]) -> np.ndarray:
    """Clears trapped near-white paper pockets inside verified boxes and returns mask of newly cleared background."""
    h, w, _ = arr.shape
    r = arr[:, :, 0].astype(np.int16)
    g = arr[:, :, 1].astype(np.int16)
    b = arr[:, :, 2].astype(np.int16)
    a = arr[:, :, 3]
    lum = 0.299 * r + 0.587 * g + 0.114 * b
    sat = np.maximum(np.maximum(r, g), b) - np.minimum(np.minimum(r, g), b)

    opened = np.zeros((h, w), dtype=bool)
    for (x0, y0, x1, y1) in boxes:
        # Seed on bright paper white inside the box
        seed = (a > 20) & (r > 240) & (g > 238) & (b > 234) & (sat < 16)
        # Grow strictly through true white paper (stops cleanly at gray hoodie collar & dark ink lines!)
        grow = (a > 0) & (r > 230) & (g > 228) & (b > 224) & (sat < 18)
        vis = np.zeros((h, w), dtype=bool)
        q = deque()
        for y in range(max(0, y0), min(h, y1)):
            for x in range(max(0, x0), min(w, x1)):
                if seed[y, x] and not vis[y, x]:
                    vis[y, x] = True
                    q.append((y, x))
        pad = 6
        bx0, by0, bx1, by1 = max(0, x0 - pad), max(0, y0 - pad), min(w, x1 + pad), min(h, y1 + pad)
        while q:
            cy, cx = q.popleft()
            for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                ny, nx = cy + dy, cx + dx
                if by0 <= ny < by1 and bx0 <= nx < bx1 and grow[ny, nx] and not vis[ny, nx]:
                    vis[ny, nx] = True
                    q.append((ny, nx))
        arr[vis, 3] = 0
        opened |= vis
    return opened


def polish_dark_ink_edges(arr: np.ndarray, bg_mask: np.ndarray, is_lyx: bool = False) -> np.ndarray:
    """
    Post-resize dark-ink anti-fringe pass on 512x512 sprites:
    Removes 1px pale cream/white outer halo and de-mattes semi-transparent boundary pixels toward warm dark ink
    so silhouettes look 100% velvet-crisp on BOTH pitch-black AND pure-white wallpapers!
    """
    h, w, _ = arr.shape
    ink = np.array([52.0, 34.0, 28.0], dtype=np.float32)

    # Pass 1 & 2: strip bright low-sat outer rim pixels directly touching bg_mask (especially lyx's warm-cream paper halo!)
    sat_cap = 36 if is_lyx else 28
    lum_strip = 186 if is_lyx else 204

    for _ in range(2):
        r = arr[:, :, 0].astype(np.int16)
        g = arr[:, :, 1].astype(np.int16)
        b = arr[:, :, 2].astype(np.int16)
        lum = 0.299 * r + 0.587 * g + 0.114 * b
        sat = np.maximum(np.maximum(r, g), b) - np.minimum(np.minimum(r, g), b)

        ring1 = dilate4(bg_mask) & (~bg_mask) & (arr[:, :, 3] > 0)
        # Do not erode below waist cutoff y >= 437
        ring1[437:, :] = False

        # Hard strip obvious pale paper fringe pixels on outer rim
        strip = ring1 & (lum > lum_strip) & (sat < sat_cap)
        arr[strip, 3] = 0
        bg_mask = bg_mask | strip

    # Pass 3: De-matte ALL semi-transparent & pale pixels in the outer 2px silhouette ring toward dark ink!
    r = arr[:, :, 0].astype(np.float32)
    g = arr[:, :, 1].astype(np.float32)
    b = arr[:, :, 2].astype(np.float32)
    a = arr[:, :, 3].astype(np.float32)
    lum = 0.299 * r + 0.587 * g + 0.114 * b
    sat = np.maximum(np.maximum(r, g), b) - np.minimum(np.minimum(r, g), b)

    ring1 = dilate4(bg_mask) & (~bg_mask) & (a > 0)
    ring2 = dilate4(bg_mask | ring1) & (~bg_mask) & (a > 0)

    # On outermost 1px rim: any pixel with lum > 118 and sat < 40 (or semi-transparent a < 245) is outline anti-aliasing against paper!
    rim_fix = ring1 & (((lum > 118) & (sat < 40)) | (a < 245))
    rim_fix[437:, :] = False
    ys, xs = np.where(rim_fix)
    for y, x in zip(ys, xs):
        clum = lum[y, x]
        ca = a[y, x]
        # Scale down alpha if still fairly bright
        if clum > 135:
            scale_a = max(0.18, min(1.0, (220.0 - clum) / 95.0))
            ca = min(ca, 255.0 * scale_a)
        af = max(0.18, ca / 255.0)
        for ch in range(3):
            unm = (arr[y, x, ch] - (1.0 - af) * 255.0) / af
            # Blend heavily toward warm dark ink so it NEVER glows light on black!
            val = 0.28 * np.clip(unm, 0, 255) + 0.72 * ink[ch]
            arr[y, x, ch] = int(np.clip(round(val), 0, 255))
        arr[y, x, 3] = int(np.clip(round(ca), 0, 255))

    # On 2nd ring (dist == 2): only fix semi-transparent anti-alias pixels (a < 225) so solid interior art is 100% untouched!
    ring2_only = ring2 & (~ring1) & (a < 225) & (lum > 105) & (sat < 38)
    ring2_only[437:, :] = False
    ys, xs = np.where(ring2_only)
    for y, x in zip(ys, xs):
        af = max(0.25, a[y, x] / 255.0)
        for ch in range(3):
            unm = (arr[y, x, ch] - (1.0 - af) * 255.0) / af
            val = 0.45 * np.clip(unm, 0, 255) + 0.55 * ink[ch]
            arr[y, x, ch] = int(np.clip(round(val), 0, 255))

    return arr


def main():
    # Polish all 30 Friends + Harry Potter sprites in-place
    targets = sorted(fn for fn in os.listdir(SPRITES_DIR) if fn.endswith(".png") and (fn.startswith("fr_") or fn.startswith("hp_")))
    for fn in targets:
        path = os.path.join(SPRITES_DIR, fn)
        im = Image.open(path).convert("RGBA")
        arr = np.array(im, dtype=np.uint8)

        bg_ext = flood_exterior_alpha(arr[:, :, 3], thresh=20)
        if fn in TRAPPED_POCKET_BOXES:
            opened = clear_trapped_pockets(arr, TRAPPED_POCKET_BOXES[fn])
            bg_ext = bg_ext | opened
            print(f"  Cleared trapped pockets on {fn}: {int(opened.sum())} px")

        arr = polish_dark_ink_edges(arr, bg_ext, is_lyx=fn.startswith("fr_lyx_"))
        Image.fromarray(arr, "RGBA").save(path)

    # Render full-res 512x512 black-bg audit for lyx_special + all 5 lyx poses + bonus 3!
    lyx_files = ["fr_lyx_mouse_idle.png", "fr_lyx_mouse_tap.png", "fr_lyx_kb_left.png", "fr_lyx_special.png", "fr_lyx_sleep.png"]
    strip = Image.new("RGB", (512 * 3, 512 * 2), (0, 0, 0))
    for i, fn in enumerate(lyx_files):
        im = Image.open(os.path.join(SPRITES_DIR, fn)).convert("RGBA")
        bg = Image.new("RGBA", (512, 512), (0, 0, 0, 255))
        bg.alpha_composite(im)
        if fn == "fr_lyx_special.png":
            bg.convert("RGB").save(os.path.join(RAW_DIR, "lyx_special_512_black_fixed.png"))
        r, c = divmod(i, 3)
        strip.paste(bg.convert("RGB"), (c * 512, r * 512))
    strip.save(os.path.join(RAW_DIR, "lyx_all5_512_black_fixed.png"))

    bonus = Image.new("RGB", (512 * 3, 512), (0, 0, 0))
    for i, fn in enumerate(["fr_gyn_sleep.png", "fr_msy_special.png", "hp_harry_kb_left.png"]):
        bg = Image.new("RGBA", (512, 512), (0, 0, 0, 255))
        bg.alpha_composite(Image.open(os.path.join(SPRITES_DIR, fn)).convert("RGBA"))
        bonus.paste(bg.convert("RGB"), (i * 512, 0))
    bonus.save(os.path.join(RAW_DIR, "bonus3_black_fixed.png"))

    # Also update lyx_4_比耶_透明底.png, msy_4_眨眼嘟嘴_透明底.png, group card & sleep export pack cleanly!
    # For the special poses (which have no punched eyes!), we can export directly from the spotless polished sprites!
    fr_out = os.path.join(HUB_ROOT, "exports", "lyx_gyn_msy_Q版图片")
    fr_zip = os.path.join(HUB_ROOT, "exports", "lyx_gyn_msy_Q版图片包.zip")
    if os.path.isdir(fr_out):
        for sp_fn, exp_fn, av_fn in [
            ("fr_lyx_special.png", "lyx_4_比耶_透明底.png", "头像_lyx_比耶头像.png"),
            ("fr_gyn_special.png", "gyn_4_比耶_透明底.png", "头像_gyn_比耶头像.png"),
            ("fr_msy_special.png", "msy_4_眨眼嘟嘴_透明底.png", "头像_msy_嘟嘴头像.png"),
        ]:
            sp = Image.open(os.path.join(SPRITES_DIR, sp_fn)).convert("RGBA")
            bbox = sp.getbbox()
            if bbox:
                pad = 14
                crop = sp.crop((max(0, bbox[0]-pad), max(0, bbox[1]-pad), min(512, bbox[2]+pad), min(512, bbox[3]+pad)))
                canvas = Image.new("RGBA", (640, 640), (0, 0, 0, 0))
                sc = min(592 / crop.width, 592 / crop.height)
                nw, nh = int(round(crop.width * sc)), int(round(crop.height * sc))
                rs = crop.resize((nw, nh), Image.Resampling.LANCZOS)
                canvas.paste(rs, ((640 - nw) // 2, (640 - nh) // 2), rs)
                canvas.save(os.path.join(fr_out, exp_fn))
                bg = Image.new("RGBA", (600, 600), (255, 249, 242, 255))
                ImageDraw.Draw(bg).ellipse((24, 24, 576, 576), fill=(255, 240, 228, 255))
                bg.alpha_composite(canvas.resize((540, 540), Image.Resampling.LANCZOS), (30, 38))
                bg.convert("RGB").save(os.path.join(fr_out, av_fn))

        # Rebuild special group card
        card = Image.new("RGBA", (1560, 640), (255, 249, 242, 255))
        draw = ImageDraw.Draw(card)
        for cx in (290, 780, 1270):
            draw.ellipse((cx - 210, 110, cx + 210, 530), fill=(255, 238, 224, 255))
        for i, exp_fn in enumerate(["lyx_4_比耶_透明底.png", "gyn_4_比耶_透明底.png", "msy_4_眨眼嘟嘴_透明底.png"]):
            im_c = Image.open(os.path.join(fr_out, exp_fn)).convert("RGBA").resize((520, 520), Image.Resampling.LANCZOS)
            card.alpha_composite(im_c, ([30, 520, 1010][i], 56))
        card.convert("RGB").save(os.path.join(fr_out, "三人合照_比耶嘟嘴版.png"))
        card.convert("RGB").save(os.path.join(BRAIN, "export_三人合照_比耶嘟嘴版.png"))

        if os.path.exists(fr_zip):
            os.remove(fr_zip)
        with zipfile.ZipFile(fr_zip, "w", zipfile.ZIP_DEFLATED) as zf:
            for fn in sorted(os.listdir(fr_out)):
                if fn.endswith(".png"):
                    zf.write(os.path.join(fr_out, fn), arcname=os.path.join("lyx_gyn_msy_Q版图片", fn))

    # Also refresh sleep export pack transparent PNGs from the freshly edge-polished sleep sprites!
    sl_root = os.path.join(HUB_ROOT, "exports", "闭眼素材_可自行修改")
    sl_zip = os.path.join(HUB_ROOT, "exports", "闭眼素材_可自行修改.zip")
    if os.path.isdir(sl_root):
        for key, cn in [
            ("fr_lyx", "lyx"), ("fr_gyn", "gyn"), ("fr_msy", "msy"),
            ("hp_harry", "哈利"), ("hp_hermione", "赫敏"), ("hp_draco", "德拉科"),
        ]:
            im = Image.open(os.path.join(SPRITES_DIR, f"{key}_sleep.png")).convert("RGBA")
            im.save(os.path.join(sl_root, "01_当前休眠闭眼图_透明底", f"{key}_{cn}_闭眼.png"))
            w = Image.new("RGBA", (512, 512), (255, 255, 255, 255))
            w.alpha_composite(im)
            w.convert("RGB").save(os.path.join(sl_root, "03_纯白底版_适合AI修图", f"{key}_{cn}_闭眼_白底.png"))
        if os.path.exists(sl_zip):
            os.remove(sl_zip)
        with zipfile.ZipFile(sl_zip, "w", zipfile.ZIP_DEFLATED) as zf:
            for root, _, files in os.walk(sl_root):
                for fn in sorted(files):
                    full = os.path.join(root, fn)
                    zf.write(full, arcname=os.path.relpath(full, os.path.dirname(sl_root)))

    print("Polished all 30 chibi sprites & refreshed export packs!")


if __name__ == "__main__":
    main()
