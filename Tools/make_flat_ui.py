"""
헌터스워 UI 스프라이트 — 단순한 버전 생성기.
금테·보석·월계수·광택을 빼고 '단색 면 + 굵은 먹색 외곽선 + 아래 턱 한 줄'만 쓴다.
기존 PNG 와 같은 크기·같은 9슬라이스 경계로 덮어써서 .meta / 코드는 손대지 않는다.

실행:  python Tools/make_flat_ui.py
"""
import os
from PIL import Image, ImageDraw

OUT = os.path.join(os.path.dirname(__file__), "..", "Assets", "_Game", "Art", "UI")
SS = 4  # 4배로 그려서 줄이기 (계단 현상 방지)

# ── 팔레트 (가을숲) ──
INK = (38, 26, 18)            # 외곽선 · 그림자
ORANGE = (236, 136, 52)       # 주 버튼
ORANGE_LIP = (176, 86, 30)
BARK = (74, 56, 42)           # 보조 버튼
BARK_LIP = (48, 35, 26)
PANEL = (44, 34, 27)          # 창 · 카드 바탕
PANEL_EDGE = (110, 84, 60)
CREAM = (246, 234, 210)
LEAF = (122, 160, 72)         # 완료 표시
BERRY = (196, 64, 48)         # 보스


def canvas(w, h):
    img = Image.new("RGBA", (w * SS, h * SS), (0, 0, 0, 0))
    return img, ImageDraw.Draw(img)


def save(img, name, w, h):
    img.resize((w, h), Image.LANCZOS).save(os.path.join(OUT, name + ".png"))
    print("saved", name, w, h)


def S(*v):
    return [int(x * SS) for x in v]


def a(c, alpha=255):
    return c + (alpha,)


def button(name, w, h, fill, lip, outline=10, lip_h=16, r=None):
    """평평한 버튼: 먹색 외곽선 + 아래쪽 턱(눌리는 느낌) 한 줄. 광택 없음."""
    img, d = canvas(w, h)
    r = r if r is not None else min(h // 2 - 8, 64)
    m = 4
    d.rounded_rectangle(S(m, m, w - m, h - m), radius=r * SS, fill=a(INK))
    o = outline
    d.rounded_rectangle(S(m + o, m + o, w - m - o, h - m - o), radius=(r - o) * SS, fill=a(lip))
    d.rounded_rectangle(S(m + o, m + o, w - m - o, h - m - o - lip_h), radius=(r - o) * SS, fill=a(fill))
    save(img, name, w, h)


def pill(name, w, h):
    img, d = canvas(w, h)
    d.rounded_rectangle(S(2, 2, w - 2, h - 2), radius=(h // 2 - 2) * SS, fill=a(INK, 190))
    save(img, name, w, h)


def frame(name, w, h, r, edge=6, alpha=240):
    """창/카드: 짙은 갈색 면 + 얇은 밝은 테 한 줄."""
    img, d = canvas(w, h)
    d.rounded_rectangle(S(2, 2, w - 2, h - 2), radius=r * SS, fill=a(INK))
    d.rounded_rectangle(S(2 + edge, 2 + edge, w - 2 - edge, h - 2 - edge), radius=(r - edge) * SS, fill=a(PANEL_EDGE))
    e2 = edge + 5
    d.rounded_rectangle(S(2 + e2, 2 + e2, w - 2 - e2, h - 2 - e2), radius=(r - e2) * SS, fill=a(PANEL, alpha))
    save(img, name, w, h)


def banner(name, w, h):
    """제목 띠: 끝이 V자로 파인 가죽 띠 하나. 장식 없음."""
    img, d = canvas(w, h)
    cy, bh, notch = h / 2, 150, 46

    def band(inset, col):
        x0, x1 = 40 + inset, w - 40 - inset
        t, b = cy - bh / 2 + inset, cy + bh / 2 - inset
        n = notch - inset * 0.4
        d.polygon([tuple(S(x0, t)), tuple(S(x1, t)), tuple(S(x1 - n, cy)), tuple(S(x1, b)),
                   tuple(S(x0, b)), tuple(S(x0 + n, cy))], fill=a(col))
    band(0, INK)
    band(9, BARK)
    d.rectangle(S(130, cy + bh / 2 - 26, w - 130, cy + bh / 2 - 18), fill=a(ORANGE))  # 아래 주황 줄 하나
    save(img, name, w, h)


def bar_frame(name, w, h):
    img, d = canvas(w, h)
    d.rounded_rectangle(S(4, 4, w - 4, h - 4), radius=(h // 2 - 4) * SS, fill=a(INK, 230))
    save(img, name, w, h)


def bar_fill(name, w, h):
    # 흰색 단색 (코드가 색을 입힘), 아래쪽만 살짝 어둡게
    img, d = canvas(w, h)
    d.rounded_rectangle(S(2, 2, w - 2, h - 2), radius=(h // 2 - 2) * SS, fill=(225, 225, 225, 255))
    d.rounded_rectangle(S(2, 2, w - 2, h - 2 - 18), radius=(h // 2 - 2) * SS, fill=(255, 255, 255, 255))
    save(img, name, w, h)


def disc(name, w, h, fill, lip, draw_mark=None):
    """둥근 아이콘 바탕: 외곽선 + 아래 턱."""
    img, d = canvas(w, h)
    s = min(w, h) - 8
    x0, y0 = (w - s) / 2, (h - s) / 2
    d.ellipse(S(x0, y0, x0 + s, y0 + s), fill=a(INK))
    o = 8
    d.ellipse(S(x0 + o, y0 + o, x0 + s - o, y0 + s - o), fill=a(lip))
    d.ellipse(S(x0 + o, y0 + o, x0 + s - o, y0 + s - o - 10), fill=a(fill))
    if draw_mark:
        draw_mark(d, w / 2, (h - 10) / 2, s)
    save(img, name, w, h)


def mark_check(d, cx, cy, s):
    k = s * 0.22
    d.line([tuple(S(cx - k, cy)), tuple(S(cx - k * 0.25, cy + k * 0.75)), tuple(S(cx + k * 1.1, cy - k * 0.8))],
           fill=a(CREAM), width=int(s * 0.11 * SS), joint="curve")


def mark_pause(d, cx, cy, s):
    bw, bh = s * 0.11, s * 0.36
    for dx in (-s * 0.11, s * 0.11):
        d.rounded_rectangle(S(cx + dx - bw / 2, cy - bh / 2, cx + dx + bw / 2, cy + bh / 2), radius=int(bw / 3 * SS), fill=a(CREAM))


def mark_dot(d, cx, cy, s):
    r = s * 0.16
    d.ellipse(S(cx - r, cy - r, cx + r, cy + r), fill=a(CREAM))


def mark_boss(d, cx, cy, s):
    # 뿔 두 개 + 눈 두 개만 (해골 그림 대신)
    k = s * 0.2
    for sx in (-1, 1):
        d.polygon([tuple(S(cx + sx * k * 0.5, cy - k * 0.3)), tuple(S(cx + sx * k * 1.5, cy - k * 1.6)),
                   tuple(S(cx + sx * k * 1.2, cy - k * 0.1))], fill=a(CREAM))
        e = s * 0.06
        d.ellipse(S(cx + sx * k * 0.55 - e, cy + k * 0.35 - e, cx + sx * k * 0.55 + e, cy + k * 0.35 + e), fill=a(CREAM))


def mark_arrow(d, cx, cy, s):
    # 동전 가운데 화살촉 하나 (사냥꾼 표시)
    k = s * 0.2
    d.polygon([tuple(S(cx, cy - k * 1.2)), tuple(S(cx + k * 0.8, cy + k * 0.2)), tuple(S(cx, cy - k * 0.15)),
               tuple(S(cx - k * 0.8, cy + k * 0.2))], fill=a(ORANGE_LIP))
    d.rectangle(S(cx - k * 0.12, cy - k * 0.2, cx + k * 0.12, cy + k * 1.1), fill=a(ORANGE_LIP))


def ring(name, w, h):
    """스킬 아이콘 받침: 짙은 원 + 얇은 밝은 테."""
    img, d = canvas(w, h)
    s = min(w, h) - 8
    x0, y0 = (w - s) / 2, (h - s) / 2
    d.ellipse(S(x0, y0, x0 + s, y0 + s), fill=a(INK))
    o = 9
    d.ellipse(S(x0 + o, y0 + o, x0 + s - o, y0 + s - o), fill=a(PANEL_EDGE))
    o2 = o + 7
    d.ellipse(S(x0 + o2, y0 + o2, x0 + s - o2, y0 + s - o2), fill=a(PANEL))
    save(img, name, w, h)


def badge(name, w, h):
    """레벨 표시: 둥근 육각 대신 둥근 사각 하나."""
    img, d = canvas(w, h)
    m = 14
    d.rounded_rectangle(S(m, m, w - m, h - m), radius=60 * SS, fill=a(INK))
    o = 10
    d.rounded_rectangle(S(m + o, m + o, w - m - o, h - m - o), radius=50 * SS, fill=a(BARK_LIP))
    d.rounded_rectangle(S(m + o, m + o, w - m - o, h - m - o - 14), radius=50 * SS, fill=a(BARK))
    save(img, name, w, h)


if __name__ == "__main__":
    button("UI_ButtonGold", 640, 204, ORANGE, ORANGE_LIP)
    button("UI_ButtonNavy", 640, 192, BARK, BARK_LIP)
    pill("UI_Pill", 640, 171)
    frame("UI_Panel", 512, 508, r=44)
    frame("UI_Card", 361, 700, r=40)
    banner("UI_Banner", 1024, 348)
    bar_frame("UI_BarFrame", 1024, 145)
    bar_fill("UI_BarFill", 1024, 102)
    disc("UI_Coin", 148, 160, (246, 196, 72), (200, 140, 40), mark_arrow)
    disc("UI_NodeDone", 150, 160, LEAF, (84, 116, 48), mark_check)
    disc("UI_NodeCurrent", 127, 160, ORANGE, ORANGE_LIP, mark_dot)
    disc("UI_NodeBoss", 151, 160, BERRY, (140, 40, 30), mark_boss)
    disc("UI_PauseIcon", 148, 160, BARK, BARK_LIP, mark_pause)
    ring("UI_IconRing", 269, 300)
    badge("UI_LevelBadge", 288, 300)
