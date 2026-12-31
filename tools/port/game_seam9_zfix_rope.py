"""[ПОВЕДЕНИЕ] Исправление верёвки из оригинала (коммит 294762fd «Fix BlockRope»): в мете верёвки старшие биты
заняты доп. жидкостью (верёвка в воде), поэтому сторона крепления берётся из младших 4 бит. Без маски верёвка
в воде, привязанная к блоку сбоку, искала соседа не с той стороны и рвалась."""
import os
from portlib import load, save, rep, ROOT
GAME = os.path.join(ROOT, r"src\Mvk.Game")

rel = r"World\Block\List\BlockRope.cs"
t = load(rel, GAME)
t = rep(t, """                    if (block.IndexBlock == IndexBlock) return true;
                    if (met == 0) return block.FullBlock;""", """                    if (block.IndexBlock == IndexBlock) return true;
                    met &= 0xF;
                    if (met == 0) return block.FullBlock;""", rel, 1)
save(rel, t, GAME)
print("game_seam9_zfix_rope ok")
