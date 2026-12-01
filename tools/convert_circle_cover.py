"""
Muse Dash 1:1 Circular Cover Converter
SkiaSharp 기반 muse dash cover tool과 동일한 중앙 정사각형 크롭 및 안티앨리어싱 원형 마스크 적용
"""

import argparse
import os
import shutil
import sys
import tempfile
from PIL import Image, ImageDraw, UnidentifiedImageError


def convert_cover_to_circle(folder_path: str) -> bool:
    cover_path = os.path.join(folder_path, "cover.png")
    orig_backup = os.path.join(folder_path, "cover_orig.png")

    if not os.path.exists(cover_path):
        print(f"cover.png not found in {folder_path}", file=sys.stderr)
        return False

    source_path = orig_backup if os.path.exists(orig_backup) else cover_path
    try:
        with Image.open(source_path) as opened:
            src_img = opened.convert("RGBA")
    except (OSError, UnidentifiedImageError) as exc:
        print(f"[{os.path.basename(folder_path)}] Failed to open {source_path}: {exc}", file=sys.stderr)
        return False

    if not os.path.exists(orig_backup):
        shutil.copy2(cover_path, orig_backup)
        print(f"Backed up original cover to {orig_backup}")

    w, h = src_img.size
    size = min(w, h)
    if size <= 0:
        print(f"[{os.path.basename(folder_path)}] Invalid image dimensions: {w}x{h}", file=sys.stderr)
        return False

    left = (w - size) // 2
    top = (h - size) // 2
    cropped = src_img.crop((left, top, left + size, top + size))

    scale = 4
    mask_size = size * scale
    mask = Image.new("L", (mask_size, mask_size), 0)
    draw = ImageDraw.Draw(mask)
    # Pillow ellipse bbox 끝점은 inclusive 이므로 mask_size - 1 로 1px 잘림을 방지한다.
    draw.ellipse((0, 0, mask_size - 1, mask_size - 1), fill=255)
    mask = mask.resize((size, size), Image.Resampling.LANCZOS)

    result = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    result.paste(cropped, (0, 0), mask=mask)

    fd, temp_path = tempfile.mkstemp(prefix=".cover_", suffix=".png", dir=folder_path)
    os.close(fd)
    try:
        result.save(temp_path, format="PNG")
        os.replace(temp_path, cover_path)
    except Exception:
        if os.path.exists(temp_path):
            os.remove(temp_path)
        raise

    print(f"[{os.path.basename(folder_path)}] 1:1 Circle Cover Generated ({size}x{size} RGBA)")
    return True


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(
        description="Muse Dash 1:1 원형 커버(cover.png) 생성 도구 (cover_orig.png 백업 유지)"
    )
    parser.add_argument(
        "folders",
        nargs="+",
        help="cover.png 가 들어 있는 곡 폴더 경로(하나 이상)",
    )
    args = parser.parse_args(argv)

    ok = True
    for folder in args.folders:
        if not os.path.isdir(folder):
            print(f"Folder not found: {folder}", file=sys.stderr)
            ok = False
            continue
        if not convert_cover_to_circle(folder):
            ok = False
    return 0 if ok else 1


if __name__ == "__main__":
    raise SystemExit(main())
