import os
import sys
import zipfile
from collections import deque
import numpy as np
from PIL import Image

sys.path.insert(0, r"C:\Users\liylei\.gemini\antigravity\scratch\chibi-friends-pet\tools")
sys.path.insert(0, r"C:\Users\liylei\.gemini\antigravity\scratch\desk-pet-hub\tools")
import process_chibi_sprites as pcs
import build_hub_assets as bha

BRAIN = r"C:\Users\liylei\.gemini\antigravity\brain\b89b1484-aa35-41fc-a612-34edfde99fb7"
HUB_ROOT = r"C:\Users\liylei\.gemini\antigravity\scratch\desk-pet-hub"
SPRITES_DIR = os.path.join(HUB_ROOT, "Assets", "Sprites")
RAW_DIR = os.path.join(HUB_ROOT, "art_raw")
EXPORT_ROOT = os.path.join(HUB_ROOT, "exports", "闭眼素材_可自行修改")
EXPORT_ZIP = os.path.join(HUB_ROOT, "exports", "闭眼素材_可自行修改.zip")

SLEEP_SOURCES = [
    # (out_key, cn_name, ref_awake_file, src_jpg, mode, arg)
    ("fr_lyx", "lyx", "fr_lyx_mouse_idle.png", "fr_lyx_lyx_sleeping_closed_eyes_v2_1796220166061.jpg", "fr", "girl1"),
    ("fr_gyn", "gyn", "fr_gyn_mouse_idle.png", "fr_gyn_gyn_sleeping_closed_eyes_1796220215824.jpg", "fr", "girl2"),
    ("fr_msy", "msy", "fr_msy_mouse_idle.png", "fr_msy_msy_closed_eyes_white_1796220148344.jpg", "fr", "girl3"),
    ("hp_harry", "哈利", "hp_harry_mouse_idle.png", "hp_harry_sleeping_1796220148846.jpg", "hp", "harry"),
    ("hp_hermione", "赫敏", "hp_hermione_mouse_idle.png", "hp_hermione_sleeping_closed_eyes_1796220230456.jpg", "hp", "hermione"),
    ("hp_draco", "德拉科", "hp_draco_mouse_idle.png", "hp_draco_sleeping_closed_eyes_1796220225670.jpg", "hp", "draco"),
    ("tj_jerry", "杰瑞", "tj_jerry_idle.png", "tj_jerry_sleeping_closed_eyes_1796220160966.jpg", "tj", "jerry"),
    ("tj_tom", "汤姆", "tj_tom_idle.png", "tj_tom_sleeping_closed_eyes_v2_1796220173747.jpg", "tj", "tom"),
    ("tj_spike", "史派克", "tj_spike_mouse_idle.png", "tj_spike_sleeping_closed_eyes_1796220153494.jpg", "tj", "spike"),
]


def remove_white_bg_tj(img_rgb: Image.Image, char_name: str) -> Image.Image:
    """Clean white-bg removal for classic cel-shaded Tom, Jerry, and Spike (including Tom's elbow triangles!)."""
    arr = np.array(img_rgb.convert("RGBA"), dtype=np.uint8)
    h, w, _ = arr.shape
    r = arr[:, :, 0].astype(np.int16)
    g = arr[:, :, 1].astype(np.int16)
    b = arr[:, :, 2].astype(np.int16)
    mx = np.maximum(np.maximum(r, g), b)
    mn = np.minimum(np.minimum(r, g), b)
    sat = mx - mn
    lum = 0.299 * r + 0.587 * g + 0.114 * b

    bg_cand = (r > 236) & (g > 236) & (b > 236) & (sat < 14)
    visited = np.zeros((h, w), dtype=bool)
    q = deque()
    for x in range(w):
        if bg_cand[0, x]:
            visited[0, x] = True
            q.append((0, x))
        if bg_cand[h - 1, x]:
            visited[h - 1, x] = True
            q.append((h - 1, x))
    for y in range(h):
        if bg_cand[y, 0] and not visited[y, 0]:
            visited[y, 0] = True
            q.append((y, 0))
        if bg_cand[y, w - 1] and not visited[y, w - 1]:
            visited[y, w - 1] = True
            q.append((y, w - 1))

    while q:
        cy, cx = q.popleft()
        for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            ny, nx = cy + dy, cx + dx
            if 0 <= ny < h and 0 <= nx < w and not visited[ny, nx] and bg_cand[ny, nx]:
                visited[ny, nx] = True
                q.append((ny, nx))

    # For Tom & Spike: remove enclosed pure-white arm-to-torso gaps!
    # Protect Tom's forehead tuft/muzzle/belly/gloves and Spike's small fangs (y < 0.45) & cream chest (sat > 15).
    if char_name in ("tom", "spike"):
        pocket = (r > 242) & (g > 242) & (b > 242) & (sat < 10) & (~visited)
        pvis = np.zeros((h, w), dtype=bool)
        for y in range(h):
            for x in range(w):
                if pocket[y, x] and not pvis[y, x]:
                    comp = []
                    cq = deque([(y, x)])
                    pvis[y, x] = True
                    while cq:
                        py, px = cq.popleft()
                        comp.append((py, px))
                        for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                            ny, nx = py + dy, px + dx
                            if 0 <= ny < h and 0 <= nx < w and pocket[ny, nx] and not pvis[ny, nx]:
                                pvis[ny, nx] = True
                                cq.append((ny, nx))
                    if len(comp) < 40:
                        continue
                    cys = np.array([p[0] for p in comp])
                    cxs = np.array([p[1] for p in comp])
                    my = float(cys.mean()) / h
                    mx_c = float(cxs.mean()) / w
                    if char_name == "tom":
                        in_gap = (0.54 <= my <= 0.79) and ((0.20 <= mx_c <= 0.39) or (0.61 <= mx_c <= 0.80))
                    else:
                        # Spike's armpit gap sits at y >= 0.55 on left/right sides (fangs are way up at y ~ 0.34!)
                        in_gap = (0.52 <= my <= 0.88) and ((0.18 <= mx_c <= 0.42) or (0.58 <= mx_c <= 0.84))
                    if in_gap:
                        for py, px in comp:
                            visited[py, px] = True

    arr[visited, 3] = 0

    # Two-pass outer white-fringe de-matting toward bold dark cartoon ink (32, 22, 18)
    for _ in range(2):
        bg_dil = visited.copy()
        for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            s = np.zeros_like(visited)
            if dy == -1: s[:-1, :] = visited[1:, :]
            elif dy == 1: s[1:, :] = visited[:-1, :]
            elif dx == -1: s[:, :-1] = visited[:, 1:]
            elif dx == 1: s[:, 1:] = visited[:, :-1]
            bg_dil |= s
        edge = bg_dil & (~visited) & (arr[:, :, 3] > 0)
        ys, xs = np.where(edge)
        for y, x in zip(ys, xs):
            cr, cg, cb = int(arr[y, x, 0]), int(arr[y, x, 1]), int(arr[y, x, 2])
            csat = max(cr, cg, cb) - min(cr, cg, cb)
            clum = 0.299 * cr + 0.587 * cg + 0.114 * cb
            if csat < 20 and clum > 228:
                arr[y, x, 3] = 0
                visited[y, x] = True
            elif csat < 24 and clum > 140:
                t = max(0.0, min(1.0, (242.0 - clum) / 142.0))
                arr[y, x, 3] = int(round(arr[y, x, 3] * (0.20 + 0.80 * t)))
                arr[y, x, 0] = 32
                arr[y, x, 1] = 22
                arr[y, x, 2] = 18

    return Image.fromarray(arr, "RGBA")


def align_to_reference(sleep_rgba: Image.Image, ref_rgba: Image.Image) -> tuple[Image.Image, float]:
    """
    Aligns sleep_rgba onto a 512x512 canvas so its silhouette matches ref_rgba with maximum pixel IoU!
    Eliminates any 1-3% generator scale/shift drift so blinking and sleeping have ZERO jump!
    """
    ref_arr = np.array(ref_rgba)
    ref_mask = ref_arr[:, :, 3] > 40
    rys, rxs = np.where(ref_mask)
    rx0, rx1, ry0, ry1 = int(rxs.min()), int(rxs.max()), int(rys.min()), int(rys.max())
    ref_w = rx1 - rx0 + 1
    ref_h = ry1 - ry0 + 1

    s_arr = np.array(sleep_rgba)
    s_mask = s_arr[:, :, 3] > 40
    sys_, sxs = np.where(s_mask)
    sx0, sx1, sy0, sy1 = int(sxs.min()), int(sxs.max()), int(sys_.min()), int(sys_.max())
    cropped = sleep_rgba.crop((sx0, sy0, sx1 + 1, sy1 + 1))

    # Match exact width & height (aspect-preserving scale, then fine grid search ±3px for highest IoU!)
    base_scale = min(ref_w / cropped.width, ref_h / cropped.height)
    best_iou = -1.0
    best_canvas = None
    for ds in (-0.012, -0.006, 0.0, 0.006, 0.012):
        sc = base_scale * (1.0 + ds)
        nw = max(1, int(round(cropped.width * sc)))
        nh = max(1, int(round(cropped.height * sc)))
        resized = cropped.resize((nw, nh), Image.Resampling.LANCZOS)
        r_alpha = np.array(resized)[:, :, 3] > 40
        cx0 = rx0 + (ref_w - nw) // 2
        cy0 = ry1 - nh + 1  # Anchor bottom/waist strictly!
        for dy in range(-3, 4):
            for dx in range(-3, 4):
                px = cx0 + dx
                py = cy0 + dy
                # Compute IoU fast on overlapping rect
                x0 = max(0, px)
                y0 = max(0, py)
                x1 = min(512, px + nw)
                y1 = min(512, py + nh)
                if x1 <= x0 or y1 <= y0:
                    continue
                sub_s = r_alpha[y0 - py : y1 - py, x0 - px : x1 - px]
                sub_r = ref_mask[y0:y1, x0:x1]
                inter = int(np.logical_and(sub_s, sub_r).sum())
                union = int(ref_mask.sum() + r_alpha.sum() - inter)
                iou = inter / max(1, union)
                if iou > best_iou:
                    best_iou = iou
                    cand = Image.new("RGBA", (512, 512), (0, 0, 0, 0))
                    cand.paste(resized, (px, py), resized)
                    best_canvas = cand

    return best_canvas, best_iou


def main():
    audit_imgs = []
    dir_sleep = os.path.join(EXPORT_ROOT, "01_当前休眠闭眼图_透明底")
    dir_white = os.path.join(EXPORT_ROOT, "03_纯白底版_适合AI修图")
    os.makedirs(dir_sleep, exist_ok=True)
    os.makedirs(dir_white, exist_ok=True)

    for key, cn, ref_file, src_jpg, mode, arg in SLEEP_SOURCES:
        src_path = os.path.join(BRAIN, src_jpg)
        ref_path = os.path.join(SPRITES_DIR, ref_file)
        img_rgb = Image.open(src_path).convert("RGB")
        ref_rgba = Image.open(ref_path).convert("RGBA")

        if mode == "fr":
            rgba = pcs.flood_remove_white_bg(img_rgb, arg, pose="special")
        elif mode == "hp":
            rgba = bha.flood_remove_white_bg(img_rgb, arg, is_special=False)
        else:
            rgba = remove_white_bg_tj(img_rgb, arg)

        aligned, iou = align_to_reference(rgba, ref_rgba)
        out_path = os.path.join(SPRITES_DIR, f"{key}_sleep.png")
        aligned.save(out_path)

        # Also refresh user export pack with the new dedicated hand-drawn sleep art!
        aligned.save(os.path.join(dir_sleep, f"{key}_{cn}_闭眼.png"))
        white = Image.new("RGBA", (512, 512), (255, 255, 255, 255))
        white.alpha_composite(aligned)
        white.convert("RGB").save(os.path.join(dir_white, f"{key}_{cn}_闭眼_白底.png"))

        audit_imgs.append((key, aligned))
        print(f"{key:12s} -> {key}_sleep.png  IoU_vs_awake={iou:.4f}")

    # Render pitch-black #000000 3x3 audit sheet to guarantee ZERO white edge or elbow pocket!
    sheet = Image.new("RGBA", (3 * 300, 3 * 300), (0, 0, 0, 255))
    for i, (key, img) in enumerate(audit_imgs):
        r, c = divmod(i, 3)
        sheet.alpha_composite(img.resize((280, 280), Image.Resampling.LANCZOS), (c * 300 + 10, r * 300 + 10))
    audit_path = os.path.join(RAW_DIR, "sleep_sprites_black_audit.png")
    sheet.save(audit_path)

    # Refresh export zip
    if os.path.exists(EXPORT_ZIP):
        os.remove(EXPORT_ZIP)
    with zipfile.ZipFile(EXPORT_ZIP, "w", zipfile.ZIP_DEFLATED) as zf:
        for root, _, files in os.walk(EXPORT_ROOT):
            for fn in sorted(files):
                full = os.path.join(root, fn)
                rel = os.path.relpath(full, os.path.dirname(EXPORT_ROOT))
                zf.write(full, arcname=rel)

    print("Saved pitch-black audit:", audit_path)


if __name__ == "__main__":
    main()
