"""[ПОВЕДЕНИЕ] Шов клиента: стороны между прозрачными блоками одного типа рисуются, если у блока IgnoreOwn
(огонь рядом с огнём; Vge fb2d3b6)."""
import os
from portlib import load, save, rep, ROOT
C = os.path.join(ROOT, r"src\Mvk.Engine.Client")

rel = r"Renderer\World\BlockRenderFull.cs"
t = load(rel, C)
t = rep(t, """                        // Соседний блок прозрачный
                        if (Gi.Block.IndexBlock != id)""", """                        // Соседний блок прозрачный
                        if (Gi.Block.IndexBlock != id || _blockCheck.IgnoreOwn)""", rel, 1)
save(rel, t, C)
print("client fire ok")
