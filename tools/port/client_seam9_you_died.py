"""[ПОВЕДЕНИЕ] Шов клиента: экран «Вы погибли» (ScreenYouDied, client_new) открывает LaunchScreen.YouDied
(из оригинала Vge d35bc91)."""
import os
from portlib import load, save, rep, ROOT
C = os.path.join(ROOT, r"src\Mvk.Engine.Client")

rel = r"Gui\Screens\LaunchScreen.cs"
t = load(rel, C)
t = rep(t, """            => window.ScreenCreate(new ScreenYesNo(window, parent, text), false);
    }""", """            => window.ScreenCreate(new ScreenYesNo(window, parent, text), false);

        /// <summary>
        /// [ПОВЕДЕНИЕ] Создать скрин «Вы погибли»
        /// </summary>
        public virtual void YouDied(string text) => window.ScreenCreate(new ScreenYouDied(window, text));
    }""", rel, 1)
save(rel, t, C)
print("client you died ok")
