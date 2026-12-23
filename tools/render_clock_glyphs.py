from __future__ import annotations

import base64
import json
import os
import re
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1]
OUTPUT = ROOT / "loading-ui" / "clock-ko-glyphs.json"
DEFAULT_FONT_CANDIDATES = [
    Path(os.environ.get("LOCALAPPDATA", "")) / "Microsoft" / "Windows" / "Fonts" / "Pretendard-SemiBold.ttf",
    Path(os.environ.get("LOCALAPPDATA", "")) / "Microsoft" / "Windows" / "Fonts" / "Pretendard-Medium.ttf",
    Path(r"C:\Windows\Fonts\malgunbd.ttf"),
    ROOT / "va11-recipes" / "fonts" / "Galmuri9.ttf",
]
FONT_SIZE = 24
ASCENT = 31
DESCENT = 8
EXTRA_SYLLABLES = (
    "시계알람타이머외관설정시간분초오전후남은울림리는각색상클릭적용"
    "확인완료끄기초기화원래대로없음닫기일월화수목금토번체간체중국어"
)


def find_font() -> Path:
    for p in DEFAULT_FONT_CANDIDATES:
        if p.is_file():
            return p
    raise FileNotFoundError("No suitable Korean TTF font found.")


def collect_chars() -> str:
    chars: set[str] = set()
    mg = json.loads((ROOT / "managed-ko-runtime.json").read_text(encoding="utf-8"))
    clk = mg["targets"]["user.realtimeclock"]
    for route in clk["routes"]:
        for val in route["entries"].values():
            for ch in val:
                if "\uac00" <= ch <= "\ud7a3":
                    chars.add(ch)
    overlay_cs = (ROOT / "src" / "ProbablyStolenKo.Localization" / "ClockDisplayOverlay.cs").read_text(encoding="utf-8")
    for lit in re.findall(r'"([^"]*)"', overlay_cs):
        for ch in lit:
            if "\uac00" <= ch <= "\ud7a3":
                chars.add(ch)
    for ch in EXTRA_SYLLABLES:
        if "\uac00" <= ch <= "\ud7a3":
            chars.add(ch)
    return "".join(sorted(chars))


def render_glyphs(font_path: Path, chars: str, font_size: int = FONT_SIZE, y_offset: int = 0) -> tuple[list[int], bytes]:
    font = ImageFont.truetype(str(font_path), font_size)
    info: list[int] = []
    bits = bytearray()

    for ch in chars:
        bbox = font.getbbox(ch, anchor="ls")
        adv64 = int(round(font.getlength(ch) * 64))
        left, top, right, bottom = bbox
        width = max(0, right - left)
        height = max(0, bottom - top)
        if width == 0 or height == 0:
            info.extend([adv64, 0, 0, 0, 0])
            continue
        img = Image.new("L", (width, height), 0)
        draw = ImageDraw.Draw(img)
        draw.text((-left, -top), ch, font=font, fill=255, anchor="ls")
        px = img.load()
        stride = (width + 1) // 2
        row_buf = bytearray(stride * height)
        for y in range(height):
            row_off = y * stride
            for x in range(width):
                a4 = min(15, (px[x, y] + 8) // 17)
                if a4:
                    bi = row_off + (x >> 1)
                    if (x & 1) == 0:
                        row_buf[bi] |= (a4 << 4)
                    else:
                        row_buf[bi] |= a4
        info.extend([adv64, int(left), int(top + y_offset), int(width), int(height)])
        bits.extend(row_buf)
    return info, bytes(bits)


def main() -> None:
    font_path = find_font()
    chars = collect_chars()
    # Pretendard baseline at size 24 sits slightly lower than glyphs.bin CJK (-26);
    # keep y_offset=0 first and tune if visual preview shows misalignment.
    info, bits = render_glyphs(font_path, chars, FONT_SIZE, y_offset=0)
    payload = {
        "schema": "probably-translated.clock-glyphs/v1",
        "ascent": ASCENT,
        "descent": DESCENT,
        "chars": chars,
        "info": info,
        "bits": base64.b64encode(bits).decode("ascii"),
    }
    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    OUTPUT.write_bytes((json.dumps(payload, ensure_ascii=False, separators=(",", ":")) + "\n").encode("utf-8"))
    print(f"CLOCK_GLYPHS_OK font={font_path.name} size={FONT_SIZE} chars={len(chars)} bits={len(bits)} json_bytes={OUTPUT.stat().st_size}")


if __name__ == "__main__":
    main()
