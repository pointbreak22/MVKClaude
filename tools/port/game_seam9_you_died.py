"""[ПОВЕДЕНИЕ] Смерть и возрождение игрока (из оригинала Vge d35bc91 «YouDied»): вместо временного авто-возрождения
игрок лежит мёртвым до кнопки «Возродиться» экрана «Вы погибли». DamageLiving убирает из мира после смерти только
мобов (как у автора), гибель игрока уходит в PlayerVitals.OnDeath с причиной; пакет возрождения —
PlayerVitals.Respawn. Имя файла — после game_seam9_hvitals по алфавиту."""
import os
from portlib import load, save, rep, ROOT
GAME = os.path.join(ROOT, r"src\Mvk.Game")

rel = r"Entity\List\PlayerServerMvk.cs"
t = load(rel, GAME)
t = rep(t, """        public override float StaminaFactor(StaminaAction action) => Vitals.Action(this, action);""",
        """        public override float StaminaFactor(StaminaAction action) => Vitals.Action(this, action);

        /// <summary>
        /// [ПОВЕДЕНИЕ] Возрождение по кнопке экрана «Вы погибли»
        /// </summary>
        public override void Respawn() => Vitals.Respawn(this);""", rel, 1)
save(rel, t, GAME)

rel = r"Entity\Damage\DamageLiving.cs"
t = load(rel, GAME)
t = rep(t, """            if (DeathTime != -1 && _entity.GetHealth() <= 0)""",
        """            // [ПОВЕДЕНИЕ] После смерти из мира убираются только мобы, игрок ждёт возрождения (Vge d35bc91)
            if (DeathTime != -1 && _entity.GetHealth() <= 0 && _entity is EntityMob)""", rel, 1)
t = rep(t, """                //entityPlayerServer.OnDeathPlayerServer(worldServer, source, entityAttacks);""",
        """                // [ПОВЕДЕНИЕ] Гибель игрока: экран «Вы погибли» с причиной
                if (_entity is PlayerServerMvk player) player.Vitals.OnDeath(player, source, entityAttack);""", rel, 1)
save(rel, t, GAME)
print("game_seam9_you_died ok")
