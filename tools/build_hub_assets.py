import os
import re
import shutil
from collections import deque
import numpy as np
from PIL import Image, ImageDraw

BRAIN = r"C:\Users\liylei\.gemini\antigravity\brain\b89b1484-aa35-41fc-a612-34edfde99fb7"
TJ_ROOT = r"C:\Users\liylei\.gemini\antigravity\scratch\tom-jerry-pet"
FR_ROOT = r"C:\Users\liylei\.gemini\antigravity\scratch\chibi-friends-pet"
HUB_ROOT = r"C:\Users\liylei\.gemini\antigravity\scratch\desk-pet-hub"

SPRITES_DIR = os.path.join(HUB_ROOT, "Assets", "Sprites")
AVATARS_DIR = os.path.join(HUB_ROOT, "Assets", "Avatars")
RAW_DIR = os.path.join(HUB_ROOT, "art_raw")
os.makedirs(SPRITES_DIR, exist_ok=True)
os.makedirs(AVATARS_DIR, exist_ok=True)
os.makedirs(RAW_DIR, exist_ok=True)

HP_SHEETS = {
    "harry": os.path.join(BRAIN, "chibi_harry_potter_spritesheet_1796216352880.jpg"),
    "hermione": os.path.join(BRAIN, "hermione_chibi_sprite_sheet_v2_1796216384539.jpg"),
    "draco": os.path.join(BRAIN, "draco_malfoy_chibi_2x2_sprite_sheet_1796216360331.jpg"),
}

FR_SHEETS_FOR_AVATAR = {
    "lyx": os.path.join(BRAIN, "girl1_pose_sheet_v2_1796214384297.jpg"),
    "gyn": os.path.join(BRAIN, "girl2_sprite_sheet_1796214349932.jpg"),
    "msy": os.path.join(BRAIN, "girl3_sprite_sheet_2x2_clean_1796214395595.jpg"),
}

TJ_SHEETS_FOR_AVATAR = {
    "jerry": os.path.join(BRAIN, "jerry_sheet_final_1796057678261.jpg"),
    "tom": os.path.join(BRAIN, "tom_sheet_final_1796057681586.jpg"),
    "spike": os.path.join(BRAIN, "spike_sheet_1796057648924.jpg"),
}

QUADRANTS = [
    ("mouse_idle", 0, 0),
    ("mouse_tap", 1, 0),
    ("kb_left", 0, 1),
    ("special", 1, 1),
]

TARGET_SIZE = 512
WAIST_Y = 438


def find_clean_split(sheet_rgb: Image.Image):
    arr = np.array(sheet_rgb, dtype=np.float32)
    h, w, _ = arr.shape
    lum = 0.299 * arr[:, :, 0] + 0.587 * arr[:, :, 1] + 0.114 * arr[:, :, 2]
    row_means = lum[h // 2 - 40 : h // 2 + 40, :].mean(axis=1)
    col_means = lum[:, w // 2 - 40 : w // 2 + 40].mean(axis=0)
    return (w // 2 - 40) + int(np.argmax(col_means)), (h // 2 - 40) + int(np.argmax(row_means))


def flood_remove_white_bg(img_rgb: Image.Image, char_name: str, is_special: bool = False) -> Image.Image:
    arr = np.array(img_rgb.convert("RGBA"), dtype=np.uint8)
    h, w, _ = arr.shape
    r = arr[:, :, 0].astype(np.int16)
    g = arr[:, :, 1].astype(np.int16)
    b = arr[:, :, 2].astype(np.int16)
    mx = np.maximum(np.maximum(r, g), b)
    mn = np.minimum(np.minimum(r, g), b)
    sat = mx - mn
    lum = 0.299 * r + 0.587 * g + 0.114 * b

    # Protect Draco's pale platinum-blonde hair (warm butter tint sat >= 14 or lum < 238)
    bg_cand = (r > 236) & (g > 234) & (b > 232) & (sat < 14)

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

    # Remove enclosed white pockets bordered by dark hair/robes (outside face center & shirt collar)
    pocket_cand = (r >= 242) & (g >= 242) & (b >= 242) & (sat < 12) & (~visited)
    pw_vis = np.zeros((h, w), dtype=bool)
    for y in range(h):
        for x in range(w):
            if pocket_cand[y, x] and not pw_vis[y, x]:
                comp = []
                cq = deque([(y, x)])
                pw_vis[y, x] = True
                while cq:
                    py, px = cq.popleft()
                    comp.append((py, px))
                    for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                        ny, nx = py + dy, px + dx
                        if 0 <= ny < h and 0 <= nx < w and pocket_cand[ny, nx] and not pw_vis[ny, nx]:
                            pw_vis[ny, nx] = True
                            cq.append((ny, nx))
                if len(comp) < 8:
                    continue
                cys = np.array([p[0] for p in comp])
                cxs = np.array([p[1] for p in comp])
                my = float(cys.mean()) / h
                mx_c = float(cxs.mean()) / w
                # Protect eyes/glasses/mouth (center face) and Hogwarts white shirt collar (center chest y ∈ [0.64..0.82])
                if (0.30 <= my <= 0.66) and (0.24 <= mx_c <= 0.76):
                    continue
                if (0.62 <= my <= 0.86) and (0.36 <= mx_c <= 0.64):
                    continue
                dark_border = 0
                total_border = 0
                for py, px in comp:
                    for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                        ny, nx = py + dy, px + dx
                        if 0 <= ny < h and 0 <= nx < w and not pocket_cand[ny, nx] and not visited[ny, nx]:
                            total_border += 1
                            if lum[ny, nx] < 150:
                                dark_border += 1
                if total_border == 0 or (dark_border / total_border) < 0.72:
                    continue
                for py, px in comp:
                    visited[py, px] = True

    arr[visited, 3] = 0

    # Drop tiny border spillover specks while KEEPING floating golden/green wand sparkles on special poses!
    fg = arr[:, :, 3] > 20
    fg_vis = np.zeros((h, w), dtype=bool)
    comps = []
    for y in range(h):
        for x in range(w):
            if fg[y, x] and not fg_vis[y, x]:
                comp = []
                cq = deque([(y, x)])
                fg_vis[y, x] = True
                while cq:
                    py, px = cq.popleft()
                    comp.append((py, px))
                    for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                        ny, nx = py + dy, px + dx
                        if 0 <= ny < h and 0 <= nx < w and fg[ny, nx] and not fg_vis[ny, nx]:
                            fg_vis[ny, nx] = True
                            cq.append((ny, nx))
                comps.append(comp)
    if comps:
        biggest = max(len(c) for c in comps)
        for comp in comps:
            if len(comp) < biggest * 0.015:
                if is_special:
                    # Keep wand sparkles if they aren't touching the image border and have color saturation!
                    cys = np.array([p[0] for p in comp])
                    cxs = np.array([p[1] for p in comp])
                    touches_border = cys.min() <= 4 or cys.max() >= h - 5 or cxs.min() <= 4 or cxs.max() >= w - 5
                    mean_sat = float(np.mean([sat[py, px] for py, px in comp]))
                    if not touches_border and (mean_sat > 24 or len(comp) >= 18):
                        continue
                for py, px in comp:
                    arr[py, px, 3] = 0
                    visited[py, px] = True

    # Two-pass bright white edge de-halo + true white de-matting (zero pale rim over dark wallpapers!)
    for _pass in range(2):
        bg_dil = visited.copy()
        for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            shifted = np.zeros_like(visited)
            sy0 = max(0, -dy); sy1 = h - max(0, dy)
            sx0 = max(0, -dx); sx1 = w - max(0, dx)
            dy0 = max(0, dy); dy1 = h - max(0, -dy)
            dx0 = max(0, dx); dx1 = w - max(0, -dx)
            shifted[dy0:dy1, dx0:dx1] = visited[sy0:sy1, sx0:sx1]
            bg_dil |= shifted

        edge = bg_dil & (~visited) & (lum > 188) & (sat < 22)
        if _pass == 0:
            hard = edge & (lum > 226)
            arr[hard, 3] = 0
            visited[hard] = True
            soft = edge & (~hard)
            new_a = np.clip((236.0 - lum[soft]) * 3.5, 0.0, 255.0)
            arr[soft, 3] = new_a.astype(np.uint8)
            a_frac = np.maximum(0.15, new_a / 255.0)
            for ch, ink_val in ((0, 58.0), (1, 38.0), (2, 32.0)):
                unmatted = (arr[soft, ch].astype(np.float32) - (1.0 - a_frac) * 255.0) / a_frac
                arr[soft, ch] = np.clip(0.5 * unmatted + 0.5 * ink_val, 0, 255).astype(np.uint8)
        else:
            new_a = np.minimum(arr[edge, 3].astype(np.float32), np.clip((232.0 - lum[edge]) * 3.8, 0.0, 255.0))
            arr[edge, 3] = new_a.astype(np.uint8)
            a_frac = np.maximum(0.18, new_a / 255.0)
            for ch, ink_val in ((0, 58.0), (1, 38.0), (2, 32.0)):
                unmatted = (arr[edge, ch].astype(np.float32) - (1.0 - a_frac) * 255.0) / a_frac
                arr[edge, ch] = np.clip(0.5 * unmatted + 0.5 * ink_val, 0, 255).astype(np.uint8)

    return Image.fromarray(arr, "RGBA")


def detect_waist_y(rgba: Image.Image) -> int:
    arr = np.array(rgba)
    alpha = arr[:, :, 3] > 60
    h, w = alpha.shape
    ys, xs = np.where(alpha)
    if len(ys) == 0:
        return h - 1
    x_min, x_max = xs.min(), xs.max()
    cx0 = int(x_min + (x_max - x_min) * 0.36)
    cx1 = int(x_min + (x_max - x_min) * 0.64)
    cys = np.where(alpha[:, cx0:cx1].any(axis=1))[0]
    return int(cys.max()) if len(cys) > 0 else int(ys.max())


def normalize_sprite(rgba: Image.Image, target_char_h: float = 408.0) -> Image.Image:
    arr = np.array(rgba)
    alpha = arr[:, :, 3] > 40
    ys, xs = np.where(alpha)
    y_top = int(ys.min())
    y_waist = detect_waist_y(rgba)
    y_bot = int(ys.max())

    head_end = y_top + int((y_waist - y_top) * 0.58)
    head_mask = alpha[y_top:head_end, :]
    _, hxs = np.where(head_mask)
    head_cx = float(hxs.min() + hxs.max()) * 0.5 if len(hxs) > 0 else float(xs.min() + xs.max()) * 0.5

    char_h = max(10, y_waist - y_top)
    scale = target_char_h / char_h

    total_w = xs.max() - xs.min() + 1
    if total_w * scale > 484:
        scale = 484.0 / total_w
    if WAIST_Y + (y_bot - y_waist) * scale > 504:
        scale = min(scale, (504.0 - WAIST_Y) / max(1, y_bot - y_waist))

    new_w = max(1, int(round(rgba.width * scale)))
    new_h = max(1, int(round(rgba.height * scale)))
    resized = rgba.resize((new_w, new_h), Image.Resampling.LANCZOS)

    canvas = Image.new("RGBA", (TARGET_SIZE, TARGET_SIZE), (0, 0, 0, 0))
    paste_x = int(round(TARGET_SIZE * 0.5 - head_cx * scale))
    paste_y = int(round(WAIST_Y - y_waist * scale))
    canvas.paste(resized, (paste_x, paste_y), resized)
    return canvas


def connected_components(mask: np.ndarray):
    h, w = mask.shape
    vis = np.zeros((h, w), dtype=bool)
    comps = []
    for y in range(h):
        for x in range(w):
            if mask[y, x] and not vis[y, x]:
                pts = []
                q = deque([(y, x)])
                vis[y, x] = True
                while q:
                    cy, cx = q.popleft()
                    pts.append((cy, cx))
                    for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                        ny, nx = cy + dy, cx + dx
                        if 0 <= ny < h and 0 <= nx < w and mask[ny, nx] and not vis[ny, nx]:
                            vis[ny, nx] = True
                            q.append((ny, nx))
                comps.append(pts)
    return comps


def punch_hp_eye_windows(img: Image.Image, char_name: str, pose: str):
    """
    Surgical eye-window puncher for Harry (preserving thin round glasses 100%!),
    Hermione (glossy caramel eyes), and Draco (glossy silver-ice-blue eyes).
    """
    arr = np.array(img, dtype=np.uint8)
    h, w, _ = arr.shape
    r = arr[:, :, 0].astype(np.int16)
    g = arr[:, :, 1].astype(np.int16)
    b = arr[:, :, 2].astype(np.int16)
    a = arr[:, :, 3]
    lum = 0.299 * r + 0.587 * g + 0.114 * b
    mx = np.maximum(np.maximum(r, g), b)
    mn = np.minimum(np.minimum(r, g), b)
    sat = mx - mn

    is_skin = (a > 120) & (lum > 196) & (r > 222) & ((r - b) >= 14) & ((r - g) >= 4)
    is_sclera = (a > 150) & (lum > 194) & (sat < 24) & ((r - b) < 16)

    # Estimate horizontal face center from bright cheek skin in y ∈ [185, 295]
    mid_face_skin = np.zeros((h, w), dtype=bool)
    mid_face_skin[185:295, 130:382] = is_skin[185:295, 130:382]
    fys, fxs = np.where(mid_face_skin)
    face_cx = int(round(np.median(fxs)))

    ey_band0 = 172
    ey_band1 = 282

    # For Harry: seed directly from EMERALD-GREEN iris pixels so we NEVER select or merge into the round dark glasses wire frame!
    if char_name == "harry":
        seed_mask = (a > 120) & ((g - r) >= 12) & ((g - b) >= 8) & (g >= 48)
    elif char_name == "draco":
        # Draco has cool slate-silver-blue eyes (B >= R - 4, lum <= 165, clearly distinct from warm peach skin & warm blonde hair)
        seed_mask = (a > 120) & (~is_skin) & (lum <= 155) & ((r - b) <= 18)
    else:
        # Hermione: dark-brown iris + upper lash core
        seed_mask = (a > 120) & (~is_skin) & (lum <= 148)

    eye_boxes = []
    for side in ("left", "right"):
        if side == "left":
            sx0 = max(118, face_cx - 96)
            sx1 = face_cx - 4
        else:
            sx0 = face_cx + 4
            sx1 = min(394, face_cx + 96)

        sub_seed = seed_mask[ey_band0:ey_band1, sx0:sx1]
        comps = connected_components(sub_seed)

        min_area = 180 if char_name == "harry" else 380
        best_comp = None
        best_score = -1e9
        for comp in comps:
            if len(comp) < min_area:
                continue
            ys_c = np.array([p[0] for p in comp]) + ey_band0
            xs_c = np.array([p[1] for p in comp]) + sx0
            ch = int(ys_c.max() - ys_c.min() + 1)
            cw = int(xs_c.max() - xs_c.min() + 1)
            cy_c = float(ys_c.mean())
            cx_c = float(xs_c.mean())
            if ch < 20 or cw < 20:
                continue
            touches_outer = (xs_c.min() <= sx0 + 1) if side == "left" else (xs_c.max() >= sx1 - 1)
            if touches_outer and ch > 68:
                continue
            if ys_c.min() <= ey_band0 + 1 and ch > 68:
                continue

            pad_y0 = max(ey_band0, int(ys_c.min()) - 6)
            pad_y1 = min(ey_band1, int(ys_c.max()) + 6)
            pad_x0 = max(sx0, int(xs_c.min()) - 10)
            pad_x1 = min(sx1, int(xs_c.max()) + 10)
            sclera_cnt = int(is_sclera[pad_y0:pad_y1, pad_x0:pad_x1].sum())

            dist_x = abs(abs(cx_c - face_cx) - 54.0)
            dist_y = abs(cy_c - 228.0)
            score = sclera_cnt * 3.5 + min(len(comp), 2200) * 0.6 - dist_x * 5.0 - dist_y * 2.5
            if score > best_score:
                best_score = score
                best_comp = comp

        if best_comp is None:
            raise RuntimeError(f"Could not locate {side} eye for hp_{char_name}_{pose}")

        eye_blob = np.zeros((h, w), dtype=bool)
        for py, px in best_comp:
            eye_blob[py + ey_band0, px + sx0] = True

        bys, bxs = np.where(eye_blob)
        by0, by1 = int(bys.min()), int(bys.max())
        bx0, bx1 = int(bxs.min()), int(bxs.max())

        # On Harry, also include the dark pupil/catchlight strictly INSIDE the emerald iris bounding box (NEVER expanding into the round glasses wire!)
        if char_name == "harry":
            ir_cx = 0.5 * (bx0 + bx1)
            ir_cy = 0.5 * (by0 + by1)
            ir_rx = max(14.0, (bx1 - bx0) * 0.55)
            ir_ry = max(14.0, (by1 - by0) * 0.55)
            for y in range(max(ey_band0, by0 - 4), min(ey_band1, by1 + 4)):
                for x in range(max(sx0, bx0 - 4), min(sx1, bx1 + 4)):
                    dx_n = (x - ir_cx) / ir_rx
                    dy_n = (y - ir_cy) / ir_ry
                    if dx_n * dx_n + dy_n * dy_n <= 1.0 and not is_skin[y, x]:
                        eye_blob[y, x] = True
            bys, bxs = np.where(eye_blob)
            by0, by1 = int(bys.min()), int(bys.max())
            bx0, bx1 = int(bxs.min()), int(bxs.max())

        # Expand ONLY into adjacent bright white sclera / catchlights (stops cleanly at Harry's dark round glasses wire frame & at peach skin!)
        interior = eye_blob.copy()
        lim_x0 = max(112, bx0 - 15)
        lim_x1 = min(400, bx1 + 15)
        lim_y0 = max(ey_band0, by0 - 10)
        lim_y1 = min(ey_band1, by1 + 6)

        is_bright_eye = (a > 100) & (~is_skin) & (lum >= 168) & (sat < 28)

        q = deque(zip(bys.tolist(), bxs.tolist()))
        while q:
            cy, cx = q.popleft()
            for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                ny, nx = cy + dy, cx + dx
                if lim_y0 <= ny <= lim_y1 and lim_x0 <= nx <= lim_x1 and not interior[ny, nx]:
                    if is_bright_eye[ny, nx]:
                        interior[ny, nx] = True
                        q.append((ny, nx))

        col_heights = {}
        iys, ixs = np.where(interior)
        for x in range(int(ixs.min()), int(ixs.max()) + 1):
            ys_col = np.where(interior[:, x])[0]
            if len(ys_col) > 0:
                col_heights[x] = (int(ys_col.min()), int(ys_col.max()), int(ys_col.max() - ys_col.min() + 1))

        open_cols = [x for x, (_, _, ch) in col_heights.items() if ch >= 10]
        ex0 = min(open_cols)
        ex1 = max(open_cols)

        mid_cols = range(ex0 + max(3, (ex1 - ex0) // 5), ex1 - max(3, (ex1 - ex0) // 5) + 1)
        dark_top_cnt = 0
        total_mid = 0
        for x in mid_cols:
            if x in col_heights:
                y_t_c = col_heights[x][0]
                total_mid += 1
                if lum[y_t_c, x] < 135:
                    dark_top_cnt += 1
        lash_is_fused = (char_name != "harry") and (total_mid > 0) and (dark_top_cnt / total_mid >= 0.45)

        lash_xs, lash_ys, bot_xs, bot_ys = [], [], [], []
        for x in range(ex0 + 2, ex1 - 1):
            if x in col_heights:
                y_t, y_b, _ = col_heights[x]
                lash_xs.append(x)
                lash_ys.append(y_t)
                bot_xs.append(x)
                bot_ys.append(y_b)

        top_poly = np.poly1d(np.polyfit(lash_xs, lash_ys, 2))
        bot_poly = np.poly1d(np.polyfit(bot_xs, bot_ys, 2))

        lash_thick = 4.6 if lash_is_fused else 0.0
        ecx = 0.5 * (ex0 + ex1)
        top_mid = float(top_poly(ecx)) + lash_thick
        bot_mid = float(bot_poly(ecx))
        ecy = 0.5 * (top_mid + bot_mid)
        erx = max(14.0, (ex1 - ex0) * 0.5)
        ery = max(14.0, (bot_mid - top_mid) * 0.5)

        for x in range(ex0, ex1 + 1):
            if x not in col_heights:
                continue
            y_t_col, y_b_col, _ = col_heights[x]
            nx = abs(x - ecx) / max(1.0, erx)
            local_lash = lash_thick * (1.0 - 0.16 * (nx * nx))
            y_cut_top = (max(float(top_poly(x)), y_t_col) + local_lash) if lash_is_fused else float(y_t_col)

            for y in range(y_t_col, y_b_col + 1):
                if is_skin[y, x] and y >= y_b_col - 1:
                    continue
                if y >= y_cut_top:
                    arr[y, x, 3] = 0
                elif lash_is_fused and y >= y_cut_top - 1.2:
                    frac = max(0.0, min(1.0, y_cut_top - y))
                    arr[y, x, 3] = int(round(arr[y, x, 3] * frac))

        eye_boxes.append((round(ecx, 1), round(ecy, 1), round(erx, 1), round(ery, 1)))

    return Image.fromarray(arr, "RGBA"), eye_boxes[0], eye_boxes[1]


def detect_mouse_paw(img: Image.Image):
    arr = np.array(img)
    alpha = arr[:, :, 3] > 80
    sub = alpha[390:505, 295:505]
    ys, xs = np.where(sub)
    if len(xs) < 20:
        return 370.0, 435.0
    hand_mask = xs + 295 >= 332
    if hand_mask.sum() >= 25:
        hx = float(np.median(xs[hand_mask] + 295))
        hy = float(np.median(ys[hand_mask] + 390))
    else:
        hx = float(np.median(xs + 295))
        hy = float(np.median(ys + 390))
    return round(hx, 1), round(hy, 1)


def make_circular_avatar(src_rgba: Image.Image, out_path: str, bg_color=(255, 244, 224, 255), size=128):
    arr = np.array(src_rgba)
    ys, xs = np.where(arr[:, :, 3] > 20)
    cx = (xs.min() + xs.max()) // 2
    cy = ys.min() + int((ys.max() - ys.min()) * 0.44)
    rad = int((ys.max() - ys.min()) * 0.44)
    box = (max(0, cx - rad), max(0, cy - rad), min(src_rgba.width, cx + rad), min(src_rgba.height, cy + rad))
    crop = src_rgba.crop(box).resize((int(size * 0.88), int(size * 0.88)), Image.Resampling.LANCZOS)

    layer = Image.new("RGBA", (size, size), bg_color)
    off = (size - crop.width) // 2
    layer.paste(crop, (off, off + 3), crop)

    mask = Image.new("L", (size, size), 0)
    ImageDraw.Draw(mask).ellipse((4, 4, size - 5, size - 5), fill=255)
    badge = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    badge.paste(layer, (0, 0), mask)
    ImageDraw.Draw(badge).ellipse((3, 3, size - 4, size - 4), outline=(72, 46, 36, 255), width=4)
    badge.save(out_path)


def make_trio_avatar(av_paths, out_path: str, bg_color=(255, 244, 224, 255), size=128):
    layer = Image.new("RGBA", (size, size), bg_color)
    scale = size / 128.0
    # Left, Right, Center neatly filling the circular badge!
    positions = [
        (int(4 * scale), int(34 * scale), int(64 * scale)),
        (int(60 * scale), int(34 * scale), int(64 * scale)),
        (int(30 * scale), int(16 * scale), int(68 * scale)),
    ]
    order = [0, 2, 1]
    for idx, (px, py, sz) in zip(order, positions):
        im = Image.open(av_paths[idx]).convert("RGBA").resize((sz, sz), Image.Resampling.LANCZOS)
        layer.paste(im, (px, py), im)

    mask = Image.new("L", (size, size), 0)
    ImageDraw.Draw(mask).ellipse((4, 4, size - 5, size - 5), fill=255)
    badge = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    badge.paste(layer, (0, 0), mask)
    ImageDraw.Draw(badge).ellipse((3, 3, size - 4, size - 4), outline=(72, 46, 36, 255), width=max(4, int(4 * scale)))
    badge.save(out_path)


def parse_existing_meta(cs_path: str):
    """Parses PoseRigMeta entries from existing SpriteEyeMetadata.cs / ChibiSpriteMetadata.cs."""
    text = open(cs_path, "r", encoding="utf-8").read()
    # Matches: Table[(int)CharacterId.X, (int)CharacterPose.Y] = new PoseRigMeta(...);
    pat = re.compile(
        r"CharacterId\.(\w+)\s*,\s*\(int\)CharacterPose\.(\w+)\]\s*=\s*new PoseRigMeta\(([^;]+)\);"
    )
    out = {}
    for m in pat.finditer(text):
        out[(m.group(1), m.group(2))] = m.group(3).strip()
    return out


def remove_chroma_green_bg(img_rgb: Image.Image) -> Image.Image:
    """Removes bright chroma-key green (#00FF00) background from raw Tom & Jerry sheets for crisp avatars."""
    arr = np.array(img_rgb.convert("RGBA"), dtype=np.uint8)
    h, w, _ = arr.shape
    r = arr[:, :, 0].astype(np.int16)
    g = arr[:, :, 1].astype(np.int16)
    b = arr[:, :, 2].astype(np.int16)
    # Neon chroma green (#00FF00) never appears inside Jerry/Tom/Spike (Tom's eyes are warm yellow-green with g-r < 45)
    is_green = (g > 150) & ((g - r) > 60) & ((g - b) > 60)
    vis = is_green.copy()
    arr[vis, 3] = 0
    # Soft de-spill 1px green fringe
    dil = vis.copy()
    for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
        sh = np.zeros_like(vis)
        sy0 = max(0, -dy); sy1 = h - max(0, dy)
        sx0 = max(0, -dx); sx1 = w - max(0, dx)
        dy0 = max(0, dy); dy1 = h - max(0, -dy)
        dx0 = max(0, dx); dx1 = w - max(0, -dx)
        sh[dy0:dy1, dx0:dx1] = vis[sy0:sy1, sx0:sx1]
        dil |= sh
    fringe = dil & (~vis) & ((g - r) > 20) & ((g - b) > 20)
    arr[fringe, 3] = 0
    return Image.fromarray(arr, "RGBA")


def main():
    # 1. Copy Tom & Jerry (18 sprites)
    tj_map = {"jerry": "jerry", "tom": "tom", "spike": "spike"}
    tj_poses = ["idle", "left", "right", "special", "mouse_idle", "mouse_tap"]
    for c in tj_map:
        for p in tj_poses:
            src = os.path.join(TJ_ROOT, "Assets", "Sprites", f"{c}_{p}.png")
            dst = os.path.join(SPRITES_DIR, f"tj_{c}_{p}.png")
            shutil.copy2(src, dst)
    print("Copied 18 Tom & Jerry sprites.")

    # 2. Copy Friends (12 sprites)
    fr_map = {"girl1": "lyx", "girl2": "gyn", "girl3": "msy"}
    fr_poses = ["mouse_idle", "mouse_tap", "kb_left", "special"]
    for old_c, new_c in fr_map.items():
        for p in fr_poses:
            src = os.path.join(FR_ROOT, "Assets", "Sprites", f"{old_c}_{p}.png")
            dst = os.path.join(SPRITES_DIR, f"fr_{new_c}_{p}.png")
            shutil.copy2(src, dst)
    print("Copied 12 Friends (lyx/gyn/msy) sprites.")

    # 3. Process Harry Potter (12 new sprites) + save unpunched mouse_idle for crisp avatars!
    hp_meta = {}
    hp_unpunched = {}
    for char_name, sheet_path in HP_SHEETS.items():
        sheet = Image.open(sheet_path).convert("RGB")
        sx, sy = find_clean_split(sheet)
        print(f"Processing HP {char_name} split=({sx},{sy})")
        x_ranges = [(0, sx), (sx, sheet.width)]
        y_ranges = [(0, sy), (sy, sheet.height)]

        for pose, qx, qy in QUADRANTS:
            quad = sheet.crop((x_ranges[qx][0], y_ranges[qy][0], x_ranges[qx][1], y_ranges[qy][1]))
            rgba = flood_remove_white_bg(quad, char_name, is_special=(pose == "special"))
            norm = normalize_sprite(rgba, target_char_h=408.0)
            if pose == "mouse_idle":
                hp_unpunched[char_name] = norm.copy()

            paw_x, paw_y = detect_mouse_paw(norm)
            if pose != "special":
                punched, le, re_box = punch_hp_eye_windows(norm, char_name, pose)
                out_img = punched
                hp_meta[(char_name, pose)] = (True, le, re_box, paw_x, paw_y)
            else:
                out_img = norm
                hp_meta[(char_name, pose)] = (False, None, None, paw_x, paw_y)

            out_img.save(os.path.join(SPRITES_DIR, f"hp_{char_name}_{pose}.png"))

    # 400% zoomed eye audit for Harry Potter
    cell_w, cell_h = 400, 200
    audit = Image.new("RGBA", (cell_w * 3, cell_h * 3), (255, 0, 220, 255))
    draw = ImageDraw.Draw(audit)
    hp_chars = ["harry", "hermione", "draco"]
    open_poses = ["mouse_idle", "mouse_tap", "kb_left"]
    for r_idx, cname in enumerate(hp_chars):
        for c_idx, pname in enumerate(open_poses):
            im = Image.open(os.path.join(SPRITES_DIR, f"hp_{cname}_{pname}.png")).convert("RGBA")
            _, le, re_box, _, _ = hp_meta[(cname, pname)]
            cx = int(round((le[0] + re_box[0]) * 0.5))
            cy = int(round((le[1] + re_box[1]) * 0.5))
            crop = im.crop((cx - 100, cy - 50, cx + 100, cy + 50)).resize((cell_w, cell_h), Image.Resampling.NEAREST)
            bg = Image.new("RGBA", (cell_w, cell_h), (255, 0, 220, 255))
            comp = Image.alpha_composite(bg, crop)
            ox, oy = c_idx * cell_w, r_idx * cell_h
            audit.paste(comp, (ox, oy))
            draw.rectangle((ox, oy, ox + cell_w - 1, oy + cell_h - 1), outline=(0, 0, 0, 255), width=2)
            draw.text((ox + 8, oy + 6), f"hp_{cname}_{pname} L={le} R={re_box}", fill=(0, 0, 0, 255))
    audit.save(os.path.join(RAW_DIR, "eyes_audit_hp.png"))

    # Pitch-black #000000 bg pose overview for Harry Potter
    ov = Image.new("RGBA", (256 * 4, 256 * 3), (0, 0, 0, 255))
    for r_idx, cname in enumerate(hp_chars):
        for c_idx, (pname, _, _) in enumerate(QUADRANTS):
            im = Image.open(os.path.join(SPRITES_DIR, f"hp_{cname}_{pname}.png")).convert("RGBA").resize((256, 256), Image.Resampling.LANCZOS)
            ov.paste(im, (c_idx * 256, r_idx * 256), im)
    ov.save(os.path.join(RAW_DIR, "poses_audit_hp.png"))
    print("Saved HP audits.")

    # 4. Build crisp circular Avatar Thumbnails (128x128) for SettingsWindow cards!
    # Tom & Jerry avatars (from unpunched top-left idle panel of original 2x2 sheets)
    tj_bgs = {"jerry": (255, 232, 166, 255), "tom": (214, 232, 250, 255), "spike": (236, 222, 206, 255)}
    for cname, spath in TJ_SHEETS_FOR_AVATAR.items():
        sh = Image.open(spath).convert("RGB")
        quad = sh.crop((0, 0, sh.width // 2, sh.height // 2))
        rgba = remove_chroma_green_bg(quad)
        make_circular_avatar(rgba, os.path.join(AVATARS_DIR, f"tj_{cname}.png"), tj_bgs[cname])
    make_trio_avatar(
        [os.path.join(AVATARS_DIR, f"tj_{c}.png") for c in ("tom", "jerry", "spike")],
        os.path.join(AVATARS_DIR, "tj_trio.png"),
        (255, 224, 152, 255),
    )

    # Friends avatars (from unpunched top-left panel of their watercolor sheets)
    fr_bgs = {"lyx": (244, 224, 248, 255), "gyn": (255, 234, 212, 255), "msy": (222, 240, 252, 255)}
    for cname, spath in FR_SHEETS_FOR_AVATAR.items():
        sh = Image.open(spath).convert("RGB")
        sx, sy = find_clean_split(sh)
        quad = sh.crop((0, 0, sx, sy))
        rgba = flood_remove_white_bg(quad, cname)
        make_circular_avatar(rgba, os.path.join(AVATARS_DIR, f"fr_{cname}.png"), fr_bgs[cname])
    make_trio_avatar(
        [os.path.join(AVATARS_DIR, f"fr_{c}.png") for c in ("lyx", "gyn", "msy")],
        os.path.join(AVATARS_DIR, "fr_trio.png"),
        (255, 226, 234, 255),
    )

    # Harry Potter avatars (from unpunched normalized mouse_idle)
    hp_bgs = {"harry": (252, 218, 204, 255), "hermione": (255, 236, 198, 255), "draco": (212, 242, 226, 255)}
    for cname in hp_chars:
        make_circular_avatar(hp_unpunched[cname], os.path.join(AVATARS_DIR, f"hp_{cname}.png"), hp_bgs[cname])
    make_trio_avatar(
        [os.path.join(AVATARS_DIR, f"hp_{c}.png") for c in ("harry", "hermione", "draco")],
        os.path.join(AVATARS_DIR, "hp_trio.png"),
        (236, 226, 252, 255),
    )
    print("Built all 12 circular avatars.")

    # 5. Build multi-size app.ico from a cute star/sparkle trio badge (Harry + Jerry + lyx!)
    icon_badge = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
    make_trio_avatar(
        [
            os.path.join(AVATARS_DIR, "tj_jerry.png"),
            os.path.join(AVATARS_DIR, "fr_lyx.png"),
            os.path.join(AVATARS_DIR, "hp_harry.png"),
        ],
        os.path.join(HUB_ROOT, "Assets", "app_icon.png"),
        (255, 238, 196, 255),
        size=256,
    )
    icon_img = Image.open(os.path.join(HUB_ROOT, "Assets", "app_icon.png")).convert("RGBA")
    icon_img.save(
        os.path.join(HUB_ROOT, "Assets", "app.ico"),
        format="ICO",
        sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)],
    )
    print("Saved unified app.ico.")

    # 6. Emit unified Rendering/PetSpriteMetadata.cs
    tj_parsed = parse_existing_meta(os.path.join(TJ_ROOT, "Rendering", "SpriteEyeMetadata.cs"))
    fr_parsed = parse_existing_meta(os.path.join(FR_ROOT, "Rendering", "ChibiSpriteMetadata.cs"))

    cs_dir = os.path.join(HUB_ROOT, "Rendering")
    os.makedirs(cs_dir, exist_ok=True)
    lines = [
        "using DeskPetHub.Models;",
        "",
        "namespace DeskPetHub.Rendering;",
        "",
        "public readonly record struct EyeBox(double Cx, double Cy, double Rx, double Ry);",
        "",
        "public readonly record struct PoseRigMeta(",
        "    bool HasLiveEyes,",
        "    EyeBox LeftEye,",
        "    EyeBox RightEye,",
        "    double MousePawX,",
        "    double MousePawY);",
        "",
        "/// <summary>",
        "/// Unified per-character, per-pose eye-window & mouse-paw anchors (512x512 sprite space)",
        "/// for all 9 characters across Tom & Jerry, Friends (lyx/gyn/msy), and Harry Potter.",
        "/// Generated by tools/build_hub_assets.py.",
        "/// </summary>",
        "public static class PetSpriteMetadata",
        "{",
        "    private static readonly PoseRigMeta[,] Table = new PoseRigMeta[9, 6];",
        "",
        "    static PetSpriteMetadata()",
        "    {",
    ]

    # Tom & Jerry (Jerry=0, Tom=1, Spike=2)
    for (c_name, p_name), args in tj_parsed.items():
        lines.append(f"        Table[(int)PetCharacter.{c_name}, (int)CharacterPose.{p_name}] = new PoseRigMeta({args});")

    # Friends (Lyx=3, Gyn=4, Msy=5)
    fr_enum_map = {"Girl1": "Lyx", "Girl2": "Gyn", "Girl3": "Msy"}
    fr_pose_map = {"MouseIdle": "MouseIdle", "MouseTap": "MouseTap", "KbLeft": "Left", "Special": "Special"}
    for (old_c, p_name), args in fr_parsed.items():
        nc = fr_enum_map[old_c]
        np_name = fr_pose_map[p_name]
        lines.append(f"        Table[(int)PetCharacter.{nc}, (int)CharacterPose.{np_name}] = new PoseRigMeta({args});")
        if p_name == "MouseIdle":
            lines.append(f"        Table[(int)PetCharacter.{nc}, (int)CharacterPose.Idle] = new PoseRigMeta({args});")
            lines.append(f"        Table[(int)PetCharacter.{nc}, (int)CharacterPose.Right] = new PoseRigMeta({args});")

    # Harry Potter (Harry=6, Hermione=7, Draco=8)
    hp_enum_map = {"harry": "Harry", "hermione": "Hermione", "draco": "Draco"}
    hp_pose_map = {"mouse_idle": "MouseIdle", "mouse_tap": "MouseTap", "kb_left": "Left", "special": "Special"}
    for (cname, pname), (has_eyes, le, re_box, px, py) in hp_meta.items():
        ce = hp_enum_map[cname]
        pe = hp_pose_map[pname]
        if has_eyes:
            arg_str = (
                f"true, new EyeBox({le[0]:.1f}, {le[1]:.1f}, {le[2]:.1f}, {le[3]:.1f}), "
                f"new EyeBox({re_box[0]:.1f}, {re_box[1]:.1f}, {re_box[2]:.1f}, {re_box[3]:.1f}), {px:.1f}, {py:.1f}"
            )
        else:
            arg_str = f"false, default, default, {px:.1f}, {py:.1f}"
        lines.append(f"        Table[(int)PetCharacter.{ce}, (int)CharacterPose.{pe}] = new PoseRigMeta({arg_str});")
        if pname == "mouse_idle":
            lines.append(f"        Table[(int)PetCharacter.{ce}, (int)CharacterPose.Idle] = new PoseRigMeta({arg_str});")
            lines.append(f"        Table[(int)PetCharacter.{ce}, (int)CharacterPose.Right] = new PoseRigMeta({arg_str});")

    lines += [
        "    }",
        "",
        "    public static PoseRigMeta Get(PetCharacter id, CharacterPose pose)",
        "        => Table[(int)id, (int)pose];",
        "}",
        "",
    ]

    with open(os.path.join(cs_dir, "PetSpriteMetadata.cs"), "w", encoding="utf-8") as f:
        f.write("\n".join(lines))
    print("Wrote unified Rendering/PetSpriteMetadata.cs")


if __name__ == "__main__":
    main()
