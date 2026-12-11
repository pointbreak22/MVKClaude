"""[ПОВЕДЕНИЕ] Клип смерти игрока «Dead» из оригинала Vge (коммит d35bc91 «YouDied»): игрок падает навзничь
и остаётся лежать (loop hold), пока открыт экран «Вы погибли». Клип взят из Humanoid.bbmodel автора без
изменений (dead_clip.json, кости совпадают по uuid) и вставляется после Idle; в Player.json добавляется запись
клипа с триггером Dead. Повторный запуск ничего не меняет.
Запуск из корня репозитория: py tools/Assets/dead_clip.py"""
import json, os

MODEL = r"assets/Mvk2Entities/Models/Humanoid.bbmodel"
PLAYER = r"assets/Mvk2Entities/Player.json"
CLIP = os.path.join(os.path.dirname(__file__), "dead_clip.json")

d = json.load(open(MODEL, encoding="utf-8"))
anims = d["animations"]
if not any(a["name"] == "Dead" for a in anims):
    clip = json.load(open(CLIP, encoding="utf-8"))
    i = next(k for k, a in enumerate(anims) if a["name"] == "Idle")
    anims.insert(i + 1, clip)
    open(MODEL, "w", encoding="utf-8", newline="\n").write(json.dumps(d, ensure_ascii=False, separators=(",", ":")))

t = open(PLAYER, encoding="utf-8", newline="").read()
if '"Dead"' not in t:
    nl = "\r\n" if "\r\n" in t else "\n"
    t = t.replace("\r\n", "\n")
    anchor = """            Animation: "Walk",
            AnimationSpeed: 2.15,
            TriggeredBy: ["Move", "Sprint"]
        },
"""
    assert anchor in t
    t = t.replace(anchor, anchor + """        {
            # Смерть: лежит, пока открыт экран «Вы погибли»
            Animation: "Dead",
            AnimationSpeed: 1.0,
            TriggeredBy: ["Dead"]
        },
""", 1)
    open(PLAYER, "w", encoding="utf-8", newline="").write(t.replace("\n", nl))
print("dead clip ok")
