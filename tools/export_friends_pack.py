import os
import sys
import zipfile
from PIL import Image, ImageDraw

sys.path.insert(0, r"C:\Users\liylei\.gemini\antigravity\scratch\chibi-friends-pet\tools")
import process_chibi_sprites as pcs

BRAIN = r"C:\Users\liylei\.gemini\antigravity\brain\b89b1484-aa35-41fc-a612-34edfde99fb7"
OUT_DIR = r"C:\Users\liylei\.gemini\antigravity\scratch\desk-pet-hub\exports\lyx_gyn_msy_Q版图片"
ZIP_PATH = r"C:\Users\liylei\.gemini\antigravity\scratch\desk-pet-hub\exports\lyx_gyn_msy_Q版图片包.zip"
os.makedirs(OUT_DIR, exist_ok=True)

GIRLS = [
    ("girl1", "lyx", "比耶"),
    ("girl2", "gyn", "比耶"),
    ("girl3", "msy", "眨眼嘟嘴"),
]
POSE_MAP = [
    ("mouse_idle", 0, 0, "1_日常"),
    ("mouse_tap", 1, 0, "2_双手"),
    ("kb_left", 0, 1, "3_打招呼"),
    ("special", 1, 1, None),
]


def main():
    cleaned = {}
    for gid, name, spec_label in GIRLS:
        sheet = Image.open(pcs.SHEETS[gid]).convert("RGB")
        sx, sy = pcs.find_clean_split(sheet)
        w, h = sheet.size
        cleaned[name] = {}
        for pose, cx, cy, label in POSE_MAP:
            x0 = 0 if cx == 0 else sx + 2
            x1 = sx - 2 if cx == 0 else w
            y0 = 0 if cy == 0 else sy + 2
            y1 = sy - 2 if cy == 0 else h
            quad = sheet.crop((x0, y0, x1, y1))
            rgba = pcs.flood_remove_white_bg(quad, gid, pose)
            bbox = rgba.getbbox()
            if bbox:
                pad = 16
                x0b = max(0, bbox[0] - pad)
                y0b = max(0, bbox[1] - pad)
                x1b = min(rgba.width, bbox[2] + pad)
                y1b = min(rgba.height, bbox[3] + pad)
                rgba = rgba.crop((x0b, y0b, x1b, y1b))

            canvas = Image.new("RGBA", (640, 640), (0, 0, 0, 0))
            scale = min(592 / rgba.width, 592 / rgba.height)
            nw, nh = int(round(rgba.width * scale)), int(round(rgba.height * scale))
            resized = rgba.resize((nw, nh), Image.LANCZOS)
            canvas.paste(resized, ((640 - nw) // 2, (640 - nh) // 2), resized)

            pose_tag = label if label else f"4_{spec_label}"
            fname = f"{name}_{pose_tag}_透明底.png"
            canvas.save(os.path.join(OUT_DIR, fname))
            cleaned[name][pose] = canvas

        for pose, suffix in [
            ("mouse_idle", "日常"),
            ("special", "比耶头像" if name != "msy" else "嘟嘴头像"),
        ]:
            bg = Image.new("RGBA", (600, 600), (255, 249, 242, 255))
            draw = ImageDraw.Draw(bg)
            draw.ellipse((24, 24, 576, 576), fill=(255, 240, 228, 255))
            sp = cleaned[name][pose].resize((540, 540), Image.LANCZOS)
            bg.alpha_composite(sp, (30, 38))
            bg.convert("RGB").save(os.path.join(OUT_DIR, f"头像_{name}_{suffix}.png"))

    for pose, title in [
        ("mouse_idle", "三人合照_日常版.png"),
        ("special", "三人合照_比耶嘟嘴版.png"),
    ]:
        card = Image.new("RGBA", (1560, 640), (255, 249, 242, 255))
        draw = ImageDraw.Draw(card)
        for cx in (290, 780, 1270):
            draw.ellipse((cx - 210, 110, cx + 210, 530), fill=(255, 238, 224, 255))
        for i, name in enumerate(["lyx", "gyn", "msy"]):
            sp = cleaned[name][pose].resize((520, 520), Image.LANCZOS)
            x = [30, 520, 1010][i]
            card.alpha_composite(sp, (x, 56))
        out_p = os.path.join(OUT_DIR, title)
        card.convert("RGB").save(out_p)
        card.convert("RGB").save(os.path.join(BRAIN, "export_" + title))

    if os.path.exists(ZIP_PATH):
        os.remove(ZIP_PATH)
    with zipfile.ZipFile(ZIP_PATH, "w", zipfile.ZIP_DEFLATED) as zf:
        for fn in sorted(os.listdir(OUT_DIR)):
            if fn.endswith(".png"):
                zf.write(os.path.join(OUT_DIR, fn), arcname=os.path.join("lyx_gyn_msy_Q版图片", fn))

    print(f"Exported {len(os.listdir(OUT_DIR))} files; zip={os.path.getsize(ZIP_PATH)} bytes")


if __name__ == "__main__":
    main()
