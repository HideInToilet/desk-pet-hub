import os
import re
import sys
import zipfile
import numpy as np
from PIL import Image, ImageDraw

sys.path.insert(0, r"C:\Users\liylei\.gemini\antigravity\scratch\chibi-friends-pet\tools")
sys.path.insert(0, r"C:\Users\liylei\.gemini\antigravity\scratch\desk-pet-hub\tools")
import process_chibi_sprites as pcs
import build_hub_assets as bha

HUB_ROOT = r"C:\Users\liylei\.gemini\antigravity\scratch\desk-pet-hub"
SPRITES_DIR = os.path.join(HUB_ROOT, "Assets", "Sprites")
META_CS = os.path.join(HUB_ROOT, "Rendering", "PetSpriteMetadata.cs")
OUT_ROOT = os.path.join(HUB_ROOT, "exports", "闭眼素材_可自行修改")
ZIP_PATH = os.path.join(HUB_ROOT, "exports", "闭眼素材_可自行修改.zip")

DIR_SLEEP = os.path.join(OUT_ROOT, "01_当前休眠闭眼图_透明底")
DIR_OPEN = os.path.join(OUT_ROOT, "02_完整睁眼底图_透明底")
DIR_WHITE = os.path.join(OUT_ROOT, "03_纯白底版_适合AI修图")
DIR_REF = os.path.join(OUT_ROOT, "04_原图闭眼风格参考")
for d in (DIR_SLEEP, DIR_OPEN, DIR_WHITE, DIR_REF):
    os.makedirs(d, exist_ok=True)


def parse_eyes():
    txt = open(META_CS, encoding="utf-8").read()
    mapping = {
        "tj_jerry": ("Jerry", "Idle", "tj_jerry_idle.png"),
        "tj_tom": ("Tom", "Idle", "tj_tom_idle.png"),
        "tj_spike": ("Spike", "MouseIdle", "tj_spike_mouse_idle.png"),
        "fr_lyx": ("Lyx", "MouseIdle", "fr_lyx_mouse_idle.png"),
        "fr_gyn": ("Gyn", "MouseIdle", "fr_gyn_mouse_idle.png"),
        "fr_msy": ("Msy", "MouseIdle", "fr_msy_mouse_idle.png"),
        "hp_harry": ("Harry", "MouseIdle", "hp_harry_mouse_idle.png"),
        "hp_hermione": ("Hermione", "MouseIdle", "hp_hermione_mouse_idle.png"),
        "hp_draco": ("Draco", "MouseIdle", "hp_draco_mouse_idle.png"),
    }
    res = {}
    for key, (ch, pose, fname) in mapping.items():
        pat = (
            rf"PetCharacter\.{ch},\s*\(int\)CharacterPose\.{pose}\].*?"
            rf"new EyeBox\(([\d.]+),\s*([\d.]+),\s*([\d.]+),\s*([\d.]+)\),\s*"
            rf"new EyeBox\(([\d.]+),\s*([\d.]+),\s*([\d.]+),\s*([\d.]+)\)"
        )
        m = re.search(pat, txt)
        assert m, f"Missing metadata for {key}"
        vals = list(map(float, m.groups()))
        res[key] = (fname, tuple(vals[:4]), tuple(vals[4:]))
    return res


SKIN_CFG = {
    # key: (rgb, use_patch, need_top, need_bot, need_side, opaque_stop, is_cartoon, is_girl)
    "tj_jerry": ((179, 82, 31), False, 0, 0, 0, 0.85, True, False),
    "tj_tom": ((83, 111, 146), True, 1.0, 1.5, 2.2, 0.90, True, False),
    "tj_spike": ((157, 140, 125), False, 0, 0, 0, 0.85, True, False),
    "fr_lyx": ((253, 226, 203), True, 10.5, 6.5, 8.0, 0.82, False, True),
    "fr_gyn": ((251, 224, 201), True, 18.0, 7.0, 16.5, 0.82, False, True),
    "fr_msy": ((254, 214, 192), True, 9.0, 5.5, 9.5, 0.86, False, True),
    "hp_harry": ((253, 225, 204), True, 9.0, 4.5, 6.0, 0.86, False, False),
    "hp_hermione": ((254, 227, 208), True, 8.0, 5.5, 5.5, 0.87, False, True),
    "hp_draco": ((254, 230, 215), True, 17.5, 5.5, 15.0, 0.82, False, False),
}


def qbezier(p0, p1, p2, steps=40):
    pts = []
    for i in range(steps + 1):
        t = i / steps
        mt = 1.0 - t
        x = mt * mt * p0[0] + 2 * mt * t * p1[0] + t * t * p2[0]
        y = mt * mt * p0[1] + 2 * mt * t * p1[1] + t * t * p2[1]
        pts.append((x, y))
    return pts


def draw_feathered_ellipse(canvas: Image.Image, cx, cy, rx, ry, rgb, opaque_stop):
    h, w = canvas.height, canvas.width
    x0 = max(0, int(np.floor(cx - rx - 2)))
    x1 = min(w, int(np.ceil(cx + rx + 2)))
    y0 = max(0, int(np.floor(cy - ry - 2)))
    y1 = min(h, int(np.ceil(cy + ry + 2)))
    yy, xx = np.mgrid[y0:y1, x0:x1]
    dist = np.sqrt(((xx - cx) / max(1e-5, rx)) ** 2 + ((yy - cy) / max(1e-5, ry)) ** 2)
    alpha = np.zeros_like(dist, dtype=np.float32)
    alpha[dist <= opaque_stop] = 1.0
    mid = (opaque_stop + 1.0) * 0.5
    m1 = (dist > opaque_stop) & (dist <= mid)
    alpha[m1] = 1.0 - (1.0 - 165.0 / 255.0) * (dist[m1] - opaque_stop) / max(1e-5, mid - opaque_stop)
    m2 = (dist > mid) & (dist < 1.0)
    alpha[m2] = (165.0 / 255.0) * (1.0 - (dist[m2] - mid) / max(1e-5, 1.0 - mid))

    patch = np.zeros((y1 - y0, x1 - x0, 4), dtype=np.uint8)
    patch[:, :, 0] = rgb[0]
    patch[:, :, 1] = rgb[1]
    patch[:, :, 2] = rgb[2]
    patch[:, :, 3] = np.clip(np.round(alpha * 255.0), 0, 255).astype(np.uint8)
    canvas.alpha_composite(Image.fromarray(patch, "RGBA"), (x0, y0))


def render_sleep_512(key: str, sprite_rgba: Image.Image, leye, reye) -> Image.Image:
    rgb, use_patch, need_top, need_bot, need_side, opaque_stop, is_cartoon, is_girl = SKIN_CFG[key]

    # Step 1: behind-sprite solid lid fill (matching DrawOneEye when sleeping)
    bg = Image.new("RGBA", (512, 512), (0, 0, 0, 0))
    bdraw = ImageDraw.Draw(bg)
    pad_x = 3.5 if is_cartoon else 5.5
    pad_y = 3.5 if is_cartoon else 6.0
    for (cx, cy, rx, ry) in (leye, reye):
        ex = rx + pad_x + 2.0
        ey = ry + pad_y + 2.0
        bdraw.ellipse((cx - ex, cy - ey, cx + ex, cy + ey), fill=(*rgb, 255))

    comp = bg.copy()
    comp.alpha_composite(sprite_rgba)

    # Step 2: over-sprite feathered skin/fur patch
    if use_patch:
        for (cx, cy, rx, ry) in (leye, reye):
            pcy = cy - (need_top - need_bot) * 0.5
            pry = (ry + (need_top + need_bot) * 0.5) / opaque_stop
            prx = (rx + need_side) / opaque_stop
            draw_feathered_ellipse(comp, cx, pcy, prx, pry, rgb, opaque_stop)

    # Step 3: 4x supersampled anti-aliased sleeping crescent ("︶")
    ss = 4
    over = Image.new("RGBA", (512 * ss, 512 * ss), (0, 0, 0, 0))
    odraw = ImageDraw.Draw(over)
    # Match scale ratio from logical ~198px to 512px (~2.55x)
    pen_scale = 2.55 * ss

    for idx, (cx, cy, rx, ry) in enumerate((leye, reye)):
        is_left = idx == 0
        if is_cartoon:
            half_w = rx * (0.90 if key == "tj_tom" else 0.84)
            curve_y = cy + ry * (0.18 if key == "tj_jerry" else 0.10)
            dip = max(5.2, ry * (0.16 if key == "tj_jerry" else 0.24))
            pts = qbezier(
                ((cx - half_w) * ss, (curve_y - dip * 0.35) * ss),
                (cx * ss, (curve_y + dip) * ss),
                ((cx + half_w) * ss, (curve_y - dip * 0.35) * ss),
                steps=48,
            )
            w_px = int(round(2.05 * pen_scale))
            odraw.line(pts, fill=(42, 26, 20, 255), width=w_px, joint="curve")
            r_cap = w_px * 0.5
            for px, py in (pts[0], pts[-1]):
                odraw.ellipse((px - r_cap, py - r_cap, px + r_cap, py + r_cap), fill=(42, 26, 20, 255))
        else:
            half_w = rx * (0.76 if key == "hp_harry" else 0.84)
            base_y = cy + ry * 0.12
            dip = max(6.2, ry * 0.26)
            tip_y = base_y - dip * 0.36
            mid_thick = max(5.0, min(7.2, rx * 0.25))
            lower = qbezier(
                ((cx - half_w) * ss, tip_y * ss),
                (cx * ss, (base_y + dip + mid_thick * 0.55) * ss),
                ((cx + half_w) * ss, tip_y * ss),
                steps=48,
            )
            upper = qbezier(
                ((cx + half_w) * ss, tip_y * ss),
                (cx * ss, (base_y + dip - mid_thick * 0.55) * ss),
                ((cx - half_w) * ss, tip_y * ss),
                steps=48,
            )
            col = (54, 32, 24, 255)
            odraw.polygon(lower + upper, fill=col)
            # Soft rounded tips & subtle stroke
            tip_w = int(round(1.15 * pen_scale))
            odraw.line(lower, fill=col, width=tip_w, joint="curve")
            odraw.line(upper, fill=col, width=tip_w, joint="curve")
            r_tip = tip_w * 0.5
            for px, py in (lower[0], lower[-1]):
                odraw.ellipse((px - r_tip, py - r_tip, px + r_tip, py + r_tip), fill=col)
            if is_girl:
                d = -1.0 if is_left else 1.0
                ox = (cx + d * (half_w - 1.2)) * ss
                oy = (tip_y + 0.8) * ss
                ex = ox + d * 5.2 * ss
                ey = oy + 3.2 * ss
                odraw.line([(ox, oy), (ex, ey)], fill=col, width=tip_w)
                odraw.ellipse((ex - r_tip, ey - r_tip, ex + r_tip, ey + r_tip), fill=col)

    over_small = over.resize((512, 512), Image.Resampling.LANCZOS)
    comp.alpha_composite(over_small)
    return comp


def render_tj_open_512(key: str, sprite_rgba: Image.Image, leye, reye) -> Image.Image:
    """Fills Tom & Jerry's punched eye windows with crisp classic open eyes for 1:1 editing base."""
    ss = 4
    bg = Image.new("RGBA", (512 * ss, 512 * ss), (0, 0, 0, 0))
    d = ImageDraw.Draw(bg)
    sclera = (218, 226, 62, 255) if key == "tj_tom" else (255, 255, 255, 255)
    for (cx, cy, rx, ry) in (leye, reye):
        ex = (rx + 4.0) * ss
        ey = (ry + 4.0) * ss
        d.ellipse((cx * ss - ex, cy * ss - ey, cx * ss + ex, cy * ss + ey), fill=sclera)
        if key == "tj_tom":
            irx, iry = min(rx * 0.62, 6.2) * ss, min(ry * 0.78, 8.2) * ss
            d.ellipse((cx * ss - irx, cy * ss - iry, cx * ss + irx, cy * ss + iry), fill=(84, 158, 52, 255), outline=(56, 36, 28, 255), width=3)
            prx, pry = max(1.6 * ss, irx * 0.38), max(3.5 * ss, iry * 0.76)
            d.ellipse((cx * ss - prx, cy * ss - pry, cx * ss + prx, cy * ss + pry), fill=(40, 26, 20, 255))
            d.ellipse(((cx - 1.8) * ss - 1.6 * ss, (cy - 2.4) * ss - 1.6 * ss, (cx - 1.8) * ss + 1.6 * ss, (cy - 2.4) * ss + 1.6 * ss), fill=(255, 255, 255, 255))
        elif key == "tj_jerry":
            prx, pry = min(rx * 0.46, 6.2) * ss, min(ry * 0.38, 10.6) * ss
            d.ellipse((cx * ss - prx, cy * ss - pry, cx * ss + prx, cy * ss + pry), fill=(40, 26, 20, 255))
            d.ellipse(((cx - 2.0) * ss - 2.1 * ss, (cy - 3.6) * ss - 2.8 * ss, (cx - 2.0) * ss + 2.1 * ss, (cy - 3.6) * ss + 2.8 * ss), fill=(255, 255, 255, 255))
        else:
            prx, pry = min(rx * 0.48, 4.6) * ss, min(ry * 0.48, 5.2) * ss
            d.ellipse((cx * ss - prx, cy * ss - pry, cx * ss + prx, cy * ss + pry), fill=(40, 26, 20, 255))
            d.ellipse(((cx - 1.4) * ss - 1.4 * ss, (cy - 1.7) * ss - 1.4 * ss, (cx - 1.4) * ss + 1.4 * ss, (cy - 1.7) * ss + 1.4 * ss), fill=(255, 255, 255, 255))
    out = bg.resize((512, 512), Image.Resampling.LANCZOS)
    out.alpha_composite(sprite_rgba)
    return out


def build_unpunched_chibi(key: str) -> Image.Image:
    if key.startswith("fr_"):
        gid_map = {"fr_lyx": "girl1", "fr_gyn": "girl2", "fr_msy": "girl3"}
        gid = gid_map[key]
        sheet = Image.open(pcs.SHEETS[gid]).convert("RGB")
        sx, sy = pcs.find_clean_split(sheet)
        quad = sheet.crop((0, 0, sx - 2, sy - 2))
        rgba = pcs.flood_remove_white_bg(quad, gid, "mouse_idle")
        return pcs.normalize_sprite(rgba, target_char_h=408.0)
    else:
        cname = key.split("_", 1)[1]
        sheet = Image.open(bha.HP_SHEETS[cname]).convert("RGB")
        sx, sy = bha.find_clean_split(sheet)
        quad = sheet.crop((0, 0, sx - 2, sy - 2))
        rgba = bha.flood_remove_white_bg(quad, cname, is_special=False)
        return bha.normalize_sprite(rgba, target_char_h=408.0)


def save_on_white(rgba: Image.Image, path: str):
    w = Image.new("RGBA", rgba.size, (255, 255, 255, 255))
    w.alpha_composite(rgba)
    w.convert("RGB").save(path)


def main():
    eyes = parse_eyes()
    order = [
        ("fr_lyx", "lyx"),
        ("fr_gyn", "gyn"),
        ("fr_msy", "msy"),
        ("hp_harry", "哈利"),
        ("hp_hermione", "赫敏"),
        ("hp_draco", "德拉科"),
        ("tj_jerry", "杰瑞"),
        ("tj_tom", "汤姆"),
        ("tj_spike", "史派克"),
    ]

    sleep_imgs = []
    for key, cn in order:
        fname, leye, reye = eyes[key]
        sprite = Image.open(os.path.join(SPRITES_DIR, fname)).convert("RGBA")

        # 1. Current sleeping 512x512 transparent PNG
        sleep_img = render_sleep_512(key, sprite, leye, reye)
        sleep_img.save(os.path.join(DIR_SLEEP, f"{key}_{cn}_闭眼.png"))
        save_on_white(sleep_img, os.path.join(DIR_WHITE, f"{key}_{cn}_闭眼_白底.png"))
        sleep_imgs.append((f"{key}_{cn}", sleep_img))

        # 2. Complete un-punched open-eye 512x512 transparent PNG (1:1 aligned!)
        if key.startswith("tj_"):
            open_img = render_tj_open_512(key, sprite, leye, reye)
        else:
            open_img = build_unpunched_chibi(key)
        open_img.save(os.path.join(DIR_OPEN, f"{key}_{cn}_睁眼完整底图.png"))
        save_on_white(open_img, os.path.join(DIR_WHITE, f"{key}_{cn}_睁眼_白底.png"))

    # 4. Bonus existing hand-drawn closed-eye references (lyx / gyn / msy special sprites)
    for src, dst in [
        ("fr_lyx_special.png", "lyx_彩蛋闭眼笑_参考.png"),
        ("fr_gyn_special.png", "gyn_彩蛋闭眼笑_参考.png"),
        ("fr_msy_special.png", "msy_彩蛋单眼眨眼_参考.png"),
    ]:
        Image.open(os.path.join(SPRITES_DIR, src)).convert("RGBA").save(os.path.join(DIR_REF, dst))

    # Write helpful readme
    readme = """百变桌宠 — 休眠闭眼素材包（512×512 标准对齐版）
================================================

文件夹说明：
1. 01_当前休眠闭眼图_透明底/
   - 全部 9 位角色当前的休眠闭眼透明底 PNG（512×512）。
   - 如果只想在当前闭眼基础上微调线条、眼睫毛、鼻涕泡等，直接改这里即可。

2. 02_完整睁眼底图_透明底/
   - 全部 9 位角色的完整未抠洞睁眼透明底原图（512×512，与程序内腰线 y=438 完全 1:1 对齐）。
   - 如果打算用 PS / Procreate / AI 重画闭眼表情，推荐从这套无遮挡原图出发，效果最干净！

3. 03_纯白底版_适合AI修图/
   - 上述两套图的纯白底 (#FFFFFF) 版本（512×512），避免部分修图/AI工具把透明底识别成黑色。

4. 04_原图闭眼风格参考/
   - lyx、gyn、msy 原画里自带的闭眼笑/眨眼动作，可供参考笔触粗细和画风。

改图小贴士（为了改完能 1:1 完美装回程序）：
- 尽量保持画布尺寸为 512×512，并且不要移动人物身体的位置或大小（只改眼睛/表情即可）。
- 改完发回给我（透明底 PNG 或纯白底 PNG 都可以），我就能立刻把它接入程序作为正式休眠闭眼立绘！
"""
    with open(os.path.join(OUT_ROOT, "说明.txt"), "w", encoding="utf-8") as f:
        f.write(readme)

    # Save quick 3x3 audit sheet in art_raw to visually inspect before delivering
    audit = Image.new("RGBA", (3 * 280, 3 * 280), (26, 38, 54, 255))
    for i, (label, img) in enumerate(sleep_imgs):
        r, c = divmod(i, 3)
        audit.alpha_composite(img.resize((260, 260), Image.Resampling.LANCZOS), (c * 280 + 10, r * 280 + 10))
    audit.save(os.path.join(HUB_ROOT, "art_raw", "sleep_assets_audit.png"))

    # Zip everything cleanly
    if os.path.exists(ZIP_PATH):
        os.remove(ZIP_PATH)
    with zipfile.ZipFile(ZIP_PATH, "w", zipfile.ZIP_DEFLATED) as zf:
        for root, _, files in os.walk(OUT_ROOT):
            for fn in sorted(files):
                full = os.path.join(root, fn)
                rel = os.path.relpath(full, os.path.dirname(OUT_ROOT))
                zf.write(full, arcname=rel)

    print("Done! Zip size:", os.path.getsize(ZIP_PATH), "bytes")


if __name__ == "__main__":
    main()
