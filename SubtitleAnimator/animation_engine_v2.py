from pathlib import Path
import argparse
import json
import re
import pysubs2

ROOT = Path(__file__).resolve().parent

PRESETS = [
    "highlight",
    "bounce",
    "karaoke",
    "single",
    "fade",
]


def color(value):
    value = value.lstrip("#")
    if not re.fullmatch(r"[0-9a-fA-F]{6}", value):
        raise ValueError("Use a six-digit hex color")
    return pysubs2.Color(
        int(value[0:2], 16),
        int(value[2:4], 16),
        int(value[4:6], 16),
    )


def ass_color(value):
    c = color(value)
    return f"&H{c.b:02X}{c.g:02X}{c.r:02X}&"


def clean(text):
    return text.replace("{", "").replace("}", "").replace("\\", "")


def transcribe(audio):
    from faster_whisper import WhisperModel

    print("Loading offline Whisper...", flush=True)

    model = WhisperModel(
        "base.en",
        device="cpu",
        compute_type="int8",
        cpu_threads=2,
        num_workers=1,
        download_root=str(ROOT / "models"),
        local_files_only=False,
    )

    segments, _ = model.transcribe(
        str(audio),
        language="en",
        word_timestamps=True,
        beam_size=5,
    )

    words = []

    for segment in segments:
        for w in segment.words or []:
            if w.word.strip() and w.end > w.start:
                words.append({
                    "start": w.start,
                    "end": w.end,
                    "text": clean(w.word.strip()),
                })

    return words


def make_groups(words, size):
    groups = []
    group = []

    for w in words:
        if group and (
            len(group) >= size
            or w["start"] - group[-1]["end"] > 0.45
            or len(" ".join(x["text"] for x in group + [w])) > 23
        ):
            groups.append(group)
            group = []

        group.append(w)

        if w["text"].endswith((".", "?", "!")):
            groups.append(group)
            group = []

    if group:
        groups.append(group)

    return groups


def generate(words, args):
    subs = pysubs2.SSAFile()

    subs.info.update({
        "PlayResX": str(args.width),
        "PlayResY": str(args.height),
        "WrapStyle": "2",
        "ScaledBorderAndShadow": "yes",
    })

    subs.styles["Default"] = pysubs2.SSAStyle(
        fontname=args.font,
        fontsize=args.size,
        bold=True,
        primarycolor=color(args.text_color),
        outlinecolor=color(args.outline_color),
        outline=args.outline,
        shadow=args.shadow,
        alignment=args.position,
        marginv=args.margin,
        marginl=60,
        marginr=60,
    )

    normal = ass_color(args.text_color)
    active = ass_color(args.active_color)

    def word_text(w):
        text = clean(w["text"])
        return text if args.original_case else text.upper()

    def add(start, end, text):
        if end > start:
            subs.events.append(
                pysubs2.SSAEvent(
                    start=start,
                    end=end,
                    text=text,
                )
            )

    groups = make_groups(
        words,
        1 if args.preset == "single" else args.group,
    )

    for group in groups:

        if args.preset == "fade":
            start = round(group[0]["start"] * 1000)
            end = round(group[-1]["end"] * 1000)
            fade = min(100, (end - start) // 3)

            text = (
                r"{\fad(" + str(fade) + "," + str(fade) + ")}"
                + " ".join(word_text(w) for w in group)
            )

            add(start, end, text)
            continue

        for i, w in enumerate(group):
            start = round(w["start"] * 1000)
            end = round(w["end"] * 1000)

            if i + 1 < len(group):
                end = min(
                    end,
                    round(group[i + 1]["start"] * 1000),
                )

            if end <= start:
                continue

            duration = end - start
            pop = min(70, duration // 3)
            settle = min(160, duration)

            parts = []

            for j, x in enumerate(group):
                text = word_text(x)

                if j == i:
                    if args.preset == "highlight":
                        text = (
                            r"{\1c" + active + "}"
                            + text
                            + r"{\r}"
                        )

                    elif args.preset in ("bounce", "single"):
                        text = (
                            r"{\1c" + active
                            + r"\fscx100\fscy100"
                            + rf"\t(0,{pop},\fscx118\fscy118)"
                            + rf"\t({pop},{settle},\fscx100\fscy100)"
                            + "}"
                            + text
                            + r"{\r}"
                        )

                    elif args.preset == "karaoke":
                        text = (
                            r"{\1c&H000000&\3c"
                            + active
                            + r"\bord9\shad0}"
                            + text
                            + r"{\r}"
                        )

                else:
                    text = r"{\1c" + normal + "}" + text

                parts.append(text)

            add(start, end, " ".join(parts))

            if i + 1 < len(group):
                next_start = round(
                    group[i + 1]["start"] * 1000
                )

                if next_start > end:
                    add(
                        end,
                        next_start,
                        " ".join(word_text(x) for x in group),
                    )

    args.output.parent.mkdir(parents=True, exist_ok=True)
    subs.save(str(args.output), format_="ass")

    print(
        f"Created {len(subs.events)} caption events",
        flush=True,
    )
    print(f"Preset: {args.preset}", flush=True)
    print(f"Output: {args.output}", flush=True)


def main():
    p = argparse.ArgumentParser()

    p.add_argument("audio", nargs="?", type=Path)
    p.add_argument("--cached", action="store_true")
    p.add_argument("--words", type=Path, default=ROOT / "words.json")
    p.add_argument("--output", type=Path, default=ROOT / "animated_v2.ass")
    p.add_argument("--preset", choices=PRESETS, default="highlight")
    p.add_argument("--font", default="Arial")
    p.add_argument("--size", type=int, default=76)
    p.add_argument("--text-color", default="FFFFFF")
    p.add_argument("--active-color", default="FFDD00")
    p.add_argument("--outline-color", default="000000")
    p.add_argument("--outline", type=float, default=5)
    p.add_argument("--shadow", type=float, default=1)
    p.add_argument("--position", type=int, choices=range(1, 10), default=2)
    p.add_argument("--margin", type=int, default=300)
    p.add_argument("--group", type=int, choices=range(1, 9), default=4)
    p.add_argument("--width", type=int, default=1080)
    p.add_argument("--height", type=int, default=1920)
    p.add_argument("--original-case", action="store_true")

    args = p.parse_args()

    if args.cached:
        if not args.words.is_file():
            p.error("Cached word timestamps not found")

        print("Using cached word timestamps...", flush=True)
        words = json.loads(
            args.words.read_text(encoding="utf-8-sig")
        )

    else:
        if not args.audio or not args.audio.is_file():
            p.error("Provide an audio file or use --cached")

        words = transcribe(args.audio)

        args.words.parent.mkdir(parents=True, exist_ok=True)
        args.words.write_text(
            json.dumps(words, indent=2),
            encoding="utf-8",
        )

    if not words:
        raise RuntimeError("No spoken words detected")

    generate(words, args)


if __name__ == "__main__":
    main()