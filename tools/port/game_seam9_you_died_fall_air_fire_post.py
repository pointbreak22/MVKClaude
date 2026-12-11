"""[ПОВЕДЕНИЕ] Постобработка (пункт 4 переноса, Vge 2a1e5ea): опция PostProcess сохраняется в options.txt."""
import os
from portlib import load, save, rep, ROOT
GAME = os.path.join(ROOT, r"src\Mvk.Game")

rel = r"Util\OptionsFileMvk.cs"
t = load(rel, GAME)
t = rep(t, """            file.WriteLine("Shadow: " + (Options.Shadow ? "1" : "0"));""",
        """            file.WriteLine("Shadow: " + (Options.Shadow ? "1" : "0"));
            file.WriteLine("PostProcess: " + (Options.PostProcess ? "1" : "0"));""", rel, 1)
save(rel, t, GAME)
print("game post ok")
