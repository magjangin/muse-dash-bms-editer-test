"""
Muse Dash Downmix Master Pipeline
건반 BMS (식스타 게이트 등) -> 뮤즈 대시 2레인 BMS (hwa2.bms) 오가닉 다운믹스 엔진
- 기계적 1:1 지그재그 억제 & 프레이즈 클러스터링 기반 2~3연타 손맛(Same-lane ~58%) 보장
- 타격 비트 내 복선(톱니바퀴 회피 장애물) 완전 배제
- 마디 및 프레이즈 단위 방향 삼각형(Normal / Up / Down) 일관성 유지
- 12~16마디 이상 롱스팬(Long-span) 악절 단위 몬스터 에셋 군단 지속성 유지
- 클라이맥스/아웃트로 구간 다른 씬(예: 2번 씬) 몬스터 전환 연출 지원
"""

import argparse
from bisect import bisect_right
from collections import defaultdict
from fractions import Fraction
import math
import os
import re
import sys


PLAY_CHANNELS = ("16", "11", "12", "13", "14", "15", "18")
PLAY_CHANNEL_SET = frozenset(PLAY_CHANNELS)
MAX_SLOTS_PER_LINE = 1920
DATA_LINE_RE = re.compile(r"^#(\d{3,})([0-9A-Za-z]{2}):(.*)$")
WAV_LINE_RE = re.compile(r"^#WAV(?!CMD\b)([0-9A-Za-z]{2,3})\s+", re.IGNORECASE)

# Rich Scene 6 Speed 2 Palette
SCENE_6 = {
    "S1_G": ["0QD", "0QF", "0QH"],
    "S1_A": ["0QE", "0QG", "0QI"],
    "S2_G": ["0QJ", "0QL", "0QN"],
    "S2_A": ["0QK", "0QM", "0QO"],
    "S3_G": ["0QP", "0QR", "0QT"],
    "S3_A": ["0QQ", "0QS", "0QU"],
    "B1_G": "0QV", "B1_A": "0QW",
    "B2_G": "0QX", "B2_A": "0QY",
    "HAMMER_G": "0QZ", "HAMMER_A": "0R0",
    "RIDER_G": "0R1", "RIDER_A": "0R2",
    "GHOST_G": "0R3", "GHOST_A": "0R4",
    "GEAR_G": "0PZ", "GEAR_A": "0Q0",
    "HOLD_S_G": "0PW", "HOLD_E_G": "0PV",
    "HOLD_S_A": "0PY", "HOLD_E_A": "0PX",
    "BOSS_APP": "082", "BOSS_DIS": "083",
    "BOSS_A1_S": "084", "BOSS_A1_E": "085",
    "BOSS_A2_S": "086", "BOSS_A2_E": "087",
    "BOSS_P1_G": "0Q1", "BOSS_P1_A": "0Q3",
    "BOSS_P2_G": "0Q5", "BOSS_P2_A": "0Q7",
}

# Rich Scene 4 Speed 2 Palette
SCENE_4 = {
    "S1_G": ["0N9", "0NB", "0ND"],
    "S1_A": ["0NA", "0NC", "0NE"],
    "S2_G": ["0NF", "0NH", "0NJ"],
    "S2_A": ["0NG", "0NI", "0NK"],
    "S3_G": ["0NL", "0NN", "0NP"],
    "S3_A": ["0NM", "0NO", "0NQ"],
    "B1_G": "0NR", "B1_A": "0NS",
    "B2_G": "0NT", "B2_A": "0NU",
    "HAMMER_G": "0NV", "HAMMER_A": "0NW",
    "RIDER_G": "0NX", "RIDER_A": "0NY",
    "GHOST_G": "0NZ", "GHOST_A": "0O0",
    "GEAR_G": "0MV", "GEAR_A": "0MW",
    "HOLD_S_G": "0MS", "HOLD_E_G": "0MR",
    "HOLD_S_A": "0MU", "HOLD_E_A": "0MT",
    "BOSS_APP": "04W", "BOSS_DIS": "04X",
    "BOSS_A1_S": "04Y", "BOSS_A1_E": "04Z",
    "BOSS_A2_S": "050", "BOSS_A2_E": "051",
    "BOSS_P1_G": "0MX", "BOSS_P1_A": "0MZ",
    "BOSS_P2_G": "0N1", "BOSS_P2_A": "0N3",
}

# Rich Scene 2 Speed 2 Palette
SCENE_2 = {
    "S1_G": ["0K5", "0K7", "0K9"],
    "S1_A": ["0K6", "0K8", "0KA"],
    "S2_G": ["0KB", "0KD", "0KF"],
    "S2_A": ["0KC", "0KE", "0KG"],
    "S3_G": ["0KH", "0KJ", "0KL"],
    "S3_A": ["0KI", "0KK", "0KM"],
    "B1_G": "0KN", "B1_A": "0KO",
    "B2_G": "0KP", "B2_A": "0KQ",
    "HAMMER_G": "0KR", "HAMMER_A": "0KS",
    "RIDER_G": "0KT", "RIDER_A": "0KU",
    "GHOST_G": "0KV", "GHOST_A": "0KW",
    "HOLD_S_G": "0JO", "HOLD_E_G": "0JN",
    "HOLD_S_A": "0JQ", "HOLD_E_A": "0JP",
    "BOSS_APP": "082", "BOSS_DIS": "083",
    "BOSS_A1_S": "084", "BOSS_A1_E": "085",
    "BOSS_A2_S": "086", "BOSS_A2_E": "087",
    "BOSS_P1_G": "0Q1", "BOSS_P1_A": "0Q3",
    "BOSS_P2_G": "0Q5", "BOSS_P2_A": "0Q7",
}

PALETTES = {
    2: SCENE_2,
    4: SCENE_4,
    6: SCENE_6,
}


def read_bms_lines(path: str) -> list[str]:
    with open(path, "rb") as f:
        raw = f.read()

    for enc in ("utf-8-sig", "utf-8", "cp949", "cp932"):
        try:
            return raw.decode(enc).splitlines(keepends=True)
        except UnicodeDecodeError:
            continue

    return raw.decode("utf-8", errors="replace").splitlines(keepends=True)


def load_wav_lines(template_path: str) -> list[str]:
    lines = read_bms_lines(template_path)
    return [line.rstrip("\r\n") for line in lines if WAV_LINE_RE.match(line.lstrip())]


def _split_channel_notes_by_resolution(
    chan_notes: list[tuple[float, str]],
) -> list[tuple[int, list[tuple[int, str]]]]:
    buckets: list[tuple[int, list[tuple[float, str]]]] = []

    for f, tok in chan_notes:
        frac = Fraction(f - math.floor(f)).limit_denominator(MAX_SLOTS_PER_LINE)
        denom = max(1, frac.denominator)
        if frac.numerator >= denom:
            denom = MAX_SLOTS_PER_LINE

        placed = False
        for i, (res, bucket_notes) in enumerate(buckets):
            merged = math.lcm(res, denom)
            if merged <= MAX_SLOTS_PER_LINE:
                bucket_notes.append((f, tok))
                buckets[i] = (merged, bucket_notes)
                placed = True
                break

        if not placed:
            buckets.append((denom, [(f, tok)]))

    result: list[tuple[int, list[tuple[int, str]]]] = []
    for res, bucket_notes in buckets:
        layers: list[list[str]] = []
        for f, tok in bucket_notes:
            idx = min(res - 1, max(0, int(round((f - math.floor(f)) * res))))
            target_layer = None
            for layer in layers:
                if layer[idx] == "000":
                    target_layer = layer
                    break
            if target_layer is None:
                target_layer = ["000"] * res
                layers.append(target_layer)
            target_layer[idx] = tok

        for layer in layers:
            result.append((res, [(idx, tok) for idx, tok in enumerate(layer) if tok != "000"]))

    return result


def build_downmix(
    sixtar_path: str,
    out_path: str,
    title: str,
    artist: str,
    bpm: float,
    palette_fn,
    boss_plan: tuple[int, ...],
    verse_ranges: list[tuple[int, int]],
    theme_fn,
    wav_lines: list[str] | None = None,
    template_path: str | None = None,
):
    if wav_lines is None:
        if template_path is None:
            raise ValueError("wav_lines 또는 template_path 중 하나는 반드시 지정해야 합니다.")
        wav_lines = load_wav_lines(template_path)

    lines = read_bms_lines(sixtar_path)

    uses_3digit = False
    for raw_line in lines:
        m_wav = WAV_LINE_RE.match(raw_line.lstrip())
        if m_wav and len(m_wav.group(1)) >= 3:
            uses_3digit = True
            break

    chunk_size = 3 if uses_3digit else 2
    empty_tok = "0" * chunk_size
    meas_events = defaultdict(lambda: defaultdict(list))
    max_meas = 0

    for raw_line in lines:
        line = raw_line.strip()
        m_chan = DATA_LINE_RE.match(line)
        if not m_chan:
            continue
        m = int(m_chan.group(1))
        c = m_chan.group(2).upper()
        d = m_chan.group(3).strip().upper()
        if m > max_meas:
            max_meas = m
        total_chunks = len(d) // chunk_size
        if total_chunks == 0:
            continue
        for i in range(total_chunks):
            tok = d[i * chunk_size : (i + 1) * chunk_size]
            if tok != empty_tok:
                meas_events[m][i / total_chunks].append((c, tok))

    # 1. Holds handling (플레이 채널만 추출하고 0길이·끝 덮어쓰기를 방지)
    channel_holds = defaultdict(list)
    active_starts = {}
    for m in sorted(meas_events.keys()):
        for f in sorted(meas_events[m].keys()):
            for c, tok in meas_events[m][f]:
                if c not in PLAY_CHANNEL_SET:
                    continue
                if tok in ("02", "002"):
                    active_starts[c] = (m, f)
                elif tok in ("03", "003") and c in active_starts:
                    s_m, s_f = active_starts.pop(c)
                    if (m + f) > (s_m + s_f) + 1e-6:
                        channel_holds[c].append((s_m, s_f, m, f))

    all_holds = []
    for c, hlist in channel_holds.items():
        for s_m, s_f, e_m, e_f in hlist:
            all_holds.append((s_m, s_f, e_m, e_f, c))
    all_holds.sort(key=lambda x: (x[0], x[1]))

    assigned_holds = []
    g_busy_until = -1.0
    a_busy_until = -1.0
    g_hold_count = 0
    a_hold_count = 0

    for s_m, s_f, e_m, e_f, _c in all_holds:
        s_pos = s_m + s_f
        e_pos = e_m + e_f
        # 직전 홀드 끝과 정확히 같은 위치에 시작하면 HOLD_E 를 덮어써 패리티가 깨지므로 엄격 부등식(> + eps) 유지
        g_free = s_pos > g_busy_until + 1e-6
        a_free = s_pos > a_busy_until + 1e-6

        if g_free and a_free:
            target = "13" if g_hold_count <= a_hold_count else "14"
        elif g_free:
            target = "13"
        elif a_free:
            target = "14"
        else:
            continue

        assigned_holds.append((s_m, s_f, e_m, e_f, target))
        if target == "13":
            g_busy_until = e_pos
            g_hold_count += 1
        else:
            a_busy_until = e_pos
            a_hold_count += 1

    # 레인별 이진 탐색용 구간 인덱스 구축 (O(log H))
    lane_hold_starts = {"13": [], "14": []}
    lane_hold_ends = {"13": [], "14": []}
    for s_m, s_f, e_m, e_f, t in assigned_holds:
        lane_hold_starts[t].append(s_m + s_f)
        lane_hold_ends[t].append(e_m + e_f)

    def is_lane_holding(lane: str, m: int, f: float) -> str:
        starts = lane_hold_starts[lane]
        if not starts:
            return "free"
        ends = lane_hold_ends[lane]
        pos = m + f
        idx = bisect_right(starts, pos + 1e-5) - 1
        if idx >= 0:
            s_pos = starts[idx]
            e_pos = ends[idx]
            if abs(pos - s_pos) < 1e-5:
                return "start"
            if abs(pos - e_pos) < 1e-5:
                return "end"
            if s_pos < pos < e_pos:
                return "inside"
        return "free"

    md_timeline = defaultdict(lambda: defaultdict(dict))

    # Place holds
    for s_m, s_f, e_m, e_f, t in assigned_holds:
        pal = palette_fn(s_m)
        if t == "13":
            md_timeline[s_m][s_f]["13"] = pal["HOLD_S_G"]
            md_timeline[e_m][e_f]["13"] = pal["HOLD_E_G"]
        else:
            md_timeline[s_m][s_f]["14"] = pal["HOLD_S_A"]
            md_timeline[e_m][e_f]["14"] = pal["HOLD_E_A"]

    # 2. Boss Plan
    boss_app, act1_s, proj1_s, proj1_e, act1_e, act2_s, proj2_s, proj2_e, act2_e, boss_dis = boss_plan
    max_meas = max(max_meas, *boss_plan)
    b_pal = palette_fn(boss_app)
    md_timeline[boss_app][0.0]["15"] = b_pal["BOSS_APP"]
    md_timeline[act1_s][0.0]["18"] = b_pal["BOSS_A1_S"]
    md_timeline[act1_e][0.0]["18"] = b_pal["BOSS_A1_E"]
    md_timeline[act2_s][0.0]["18"] = b_pal["BOSS_A2_S"]
    md_timeline[act2_e][0.0]["18"] = b_pal["BOSS_A2_E"]
    md_timeline[boss_dis][0.0]["15"] = b_pal["BOSS_DIS"]

    # 3. Dynamic Rhythmic Thinning & Phrase-based Lane Clustering
    ground_count = g_hold_count * 2
    air_count = a_hold_count * 2
    sim_count = 0
    last_lane = "13"
    last_tap_pos = -999.0
    lane_run = 0
    b_toggle = 0

    def pick_diverse_object(lane: str, m: int, f: float, is_proj: bool, is_proj1: bool) -> str:
        nonlocal b_toggle
        pal = palette_fn(m)
        if is_proj:
            if lane == "13":
                return pal["BOSS_P1_G"] if is_proj1 else pal["BOSS_P2_G"]
            return pal["BOSS_P1_A"] if is_proj1 else pal["BOSS_P2_A"]

        is_downbeat = any(abs(f - b) < 1e-4 for b in (0.0, 0.5))
        theme = theme_fn(m)
        if is_downbeat and (m % 3 == 0 or (m % 4 == 2 and f == 0.0)):
            if theme == 0:
                return pal["B1_G"] if lane == "13" else pal["B1_A"]
            if theme == 1:
                return pal["B2_G"] if lane == "13" else pal["B2_A"]
            b_toggle += 1
            if b_toggle % 2 == 1:
                return pal["B1_G"] if lane == "13" else pal["B1_A"]
            return pal["B2_G"] if lane == "13" else pal["B2_A"]

        if (m % 4 == 3 and abs(f - 0.75) < 1e-4) or (m % 5 == 2 and abs(f - 0.5) < 1e-4):
            return pal["HAMMER_G"] if lane == "13" else pal["HAMMER_A"]

        if (m % 4 == 1 and abs(f - 0.0) < 1e-4) or (m % 6 == 4 and abs(f - 0.25) < 1e-4):
            return pal["RIDER_G"] if lane == "13" else pal["RIDER_A"]

        if (m % 4 == 0 and abs(f - 0.25) < 1e-4) or (m % 5 == 3 and abs(f - 0.75) < 1e-4):
            return pal["GHOST_G"] if lane == "13" else pal["GHOST_A"]

        m_cycle = m % 6
        if m_cycle == 2:
            motion_idx = 1
        elif m_cycle == 5:
            motion_idx = 2
        else:
            motion_idx = 0

        if theme == 0:
            return pal["S1_G"][motion_idx] if lane == "13" else pal["S1_A"][motion_idx]
        if theme == 1:
            return pal["S2_G"][motion_idx] if lane == "13" else pal["S2_A"][motion_idx]
        return pal["S3_G"][motion_idx] if lane == "13" else pal["S3_A"][motion_idx]

    for m in sorted(meas_events.keys()):
        is_verse = any(vs <= m <= ve for vs, ve in verse_ranges)
        is_proj1 = proj1_s <= m <= proj1_e
        is_proj2 = proj2_s <= m <= proj2_e
        is_boss_proj = is_proj1 or is_proj2

        motif_base = "13" if (m % 2 == 0) else "14"
        motif_alt = "14" if motif_base == "13" else "13"

        for f in sorted(meas_events[m].keys()):
            pos = m + f
            dt = pos - last_tap_pos
            evs = meas_events[m][f]
            tap_keys = [e for e in evs if e[0] in PLAY_CHANNEL_SET and e[1] in ("01", "001")]

            if not tap_keys:
                continue

            if is_verse:
                if dt < 0.18:
                    continue
            elif not is_boss_proj:
                if dt < 0.12:
                    continue
            else:
                if dt < 0.09:
                    continue

            g_state = is_lane_holding("13", m, f)
            a_state = is_lane_holding("14", m, f)
            g_can = (g_state == "free") and ("13" not in md_timeline[m][f])
            a_can = (a_state == "free") and ("14" not in md_timeline[m][f])

            if not g_can and not a_can:
                continue

            num_taps = len(tap_keys)
            is_downbeat = any(abs(f - b) < 1e-4 for b in (0.0, 0.5))

            if g_can and not a_can:
                tok = pick_diverse_object("13", m, f, is_boss_proj, is_proj1)
                md_timeline[m][f]["13"] = tok
                ground_count += 1
                lane_run = (lane_run + 1) if last_lane == "13" else 1
                last_lane = "13"
                last_tap_pos = pos
                continue

            if a_can and not g_can:
                tok = pick_diverse_object("14", m, f, is_boss_proj, is_proj1)
                md_timeline[m][f]["14"] = tok
                air_count += 1
                lane_run = (lane_run + 1) if last_lane == "14" else 1
                last_lane = "14"
                last_tap_pos = pos
                continue

            m_pal = palette_fn(m)
            if num_taps >= 2 and is_downbeat and not is_verse and (m % 2 == 0):
                if is_boss_proj:
                    md_timeline[m][f]["13"] = m_pal["BOSS_P1_G"] if is_proj1 else m_pal["BOSS_P2_G"]
                    md_timeline[m][f]["14"] = m_pal["BOSS_P1_A"] if is_proj1 else m_pal["BOSS_P2_A"]
                else:
                    if ground_count <= air_count:
                        md_timeline[m][f]["13"] = m_pal["HAMMER_G"]
                        md_timeline[m][f]["14"] = m_pal["B1_A"] if b_toggle % 2 == 0 else m_pal["B2_A"]
                    else:
                        md_timeline[m][f]["13"] = m_pal["B1_G"] if b_toggle % 2 == 0 else m_pal["B2_G"]
                        md_timeline[m][f]["14"] = m_pal["HAMMER_A"]
                ground_count += 1
                air_count += 1
                sim_count += 1
                lane_run = 0
            else:
                diff = ground_count - air_count
                if diff >= 4:
                    chosen_lane = "14"
                elif diff <= -4:
                    chosen_lane = "13"
                else:
                    preferred = motif_base if f < 0.5 else motif_alt
                    if preferred == last_lane and lane_run >= 3:
                        chosen_lane = "14" if last_lane == "13" else "13"
                    elif preferred != last_lane and lane_run < 2 and (-2 < diff < 2):
                        chosen_lane = last_lane
                    else:
                        chosen_lane = preferred

                lane_run = (lane_run + 1) if chosen_lane == last_lane else 1
                tok = pick_diverse_object(chosen_lane, m, f, is_boss_proj, is_proj1)
                md_timeline[m][f][chosen_lane] = tok
                if chosen_lane == "13":
                    ground_count += 1
                else:
                    air_count += 1
                last_lane = chosen_lane

            last_tap_pos = pos

    out_lines = [
        "*---------------------- HEADER FIELD",
        "",
        "#PLAYER 1",
        "#GENRE pop",
        f"#TITLE {title}",
        f"#ARTIST {artist}",
        f"#BPM {bpm:g}",
        "#PLAYLEVEL 7",
        "#RANK 3",
        "",
        "#LNTYPE 1",
        "",
        *wav_lines,
        "",
        "*---------------------- EXPANSION FIELD",
        "#BMSEDITER_OFFSET 0",
        "",
        "*---------------------- MAIN DATA FIELD",
        "",
    ]

    for m in range(max_meas + 1):
        for chan in ("13", "14", "15", "18"):
            chan_notes = [
                (f, md_timeline[m][f][chan])
                for f in sorted(md_timeline[m].keys())
                if chan in md_timeline[m][f]
            ]
            if not chan_notes:
                continue

            for res, entries in _split_channel_notes_by_resolution(chan_notes):
                slots = ["000"] * res
                for idx, tok in entries:
                    slots[idx] = tok
                out_lines.append(f"#{m:03d}{chan}:{''.join(slots)}")
        out_lines.append("")

    out_dir = os.path.dirname(os.path.abspath(out_path))
    if out_dir:
        os.makedirs(out_dir, exist_ok=True)
    with open(out_path, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(out_lines))

    total = ground_count + air_count
    ratio_13 = (ground_count / total * 100) if total else 0.0
    sim_ratio = (sim_count * 2 / total * 100) if total else 0.0
    print(f"[{title}] Downmix Master Complete!")
    print(
        f"   Total Notes: {total} (G: {ground_count} [{ratio_13:.1f}%], A: {air_count} [{100 - ratio_13:.1f}%]) | Sim: {sim_count} ({sim_ratio:.1f}%)"
    )


def _default_theme(m: int) -> int:
    return (m // 14) % 3


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(
        description="건반 BMS -> 뮤즈 대시 2레인 오가닉 다운믹스 CLI (v0.2.3)"
    )
    parser.add_argument("--input", required=True, help="원본 건반 BMS 파일 경로")
    parser.add_argument("--output", required=True, help="생성할 뮤즈 대시 hwa2.bms 경로")
    parser.add_argument("--template", required=True, help="#WAV 표를 가져올 뮤즈 대시 템플릿 BMS 경로")
    parser.add_argument("--title", required=True, help="#TITLE 값")
    parser.add_argument("--artist", default="화영왕", help="#ARTIST 값 (기본: 화영왕)")
    parser.add_argument("--bpm", type=float, required=True, help="#BPM 값")
    parser.add_argument("--scene", type=int, choices=sorted(PALETTES.keys()), default=6, help="기본 씬 팔레트 (2, 4, 6)")
    parser.add_argument("--climax-measure", type=int, default=None, help="후반 씬 전환 시작 마디")
    parser.add_argument("--climax-scene", type=int, choices=sorted(PALETTES.keys()), default=2, help="후반 씬 팔레트 (2, 4, 6)")
    parser.add_argument(
        "--boss-plan",
        nargs=10,
        type=int,
        metavar=(
            "APP", "A1_S", "P1_S", "P1_E", "A1_E",
            "A2_S", "P2_S", "P2_E", "A2_E", "DIS",
        ),
        default=(50, 53, 54, 62, 66, 69, 70, 78, 83, 85),
        help="보스 등장~퇴장 10개 마디 번호",
    )
    args = parser.parse_args(argv)

    for required_path in (args.input, args.template):
        if not os.path.isfile(required_path):
            print(f"File not found: {required_path}", file=sys.stderr)
            return 1

    base_palette = PALETTES[args.scene]
    climax_palette = PALETTES[args.climax_scene]
    climax_measure = args.climax_measure

    def palette_fn(m: int):
        if climax_measure is not None and m >= climax_measure:
            return climax_palette
        return base_palette

    build_downmix(
        sixtar_path=args.input,
        out_path=args.output,
        title=args.title,
        artist=args.artist,
        bpm=args.bpm,
        palette_fn=palette_fn,
        boss_plan=tuple(args.boss_plan),
        verse_ranges=[(0, max(0, args.boss_plan[0] - 1))],
        theme_fn=_default_theme,
        template_path=args.template,
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
