"""[ПОВЕДЕНИЕ] Выносливость и ловкость из коммитов оригинала по 86b97442 («Логика Выносливости готова», «Бонусы от
характеристик для выноса»), переложенные на свою выносливость порта (PlayerVitals):
- PlayerBase.GetStaminaMax(): наибольшая выносливость растёт с ловкостью (+6 за 10 уровней, у оригинала +30 к 500);
- PlayerClientOwner: без выносливости в выживании нельзя и прыгнуть (оригинал сбрасывает прыжок и бег на клиенте);
- команда /at (new/Command/CommandAttribute.cs): задать уровень атрибута, в том числе новой харизмы.
Идёт после navigator_attributes.py (атрибуты игрока)."""
from portlib import load, save, rep

rel = r"Entity\Player\PlayerBase.cs"
t = load(rel)
t = rep(t, """        /// [ПОВЕДЕНИЕ] Задать выносливость (сервер)
        /// </summary>
        public void SetStamina(float stamina) => MetaData.UpdateObject(2, Math.Clamp(stamina, 0, StaminaMax));""",
        """        /// [ПОВЕДЕНИЕ] Задать выносливость (сервер)
        /// </summary>
        public void SetStamina(float stamina) => MetaData.UpdateObject(2, Math.Clamp(stamina, 0, GetStaminaMax()));

        /// <summary>
        /// [ПОВЕДЕНИЕ] Наибольшая выносливость с прибавкой от ловкости
        /// </summary>
        public float GetStaminaMax() => StaminaMax + Attributes.GetAgilityStaminaBonus();""", rel, 1)
save(rel, t)

rel = r"Entity\Player\PlayerClientOwner.cs"
t = load(rel)
t = rep(t, """            if (IsSprinting() && !CreativeMode && GetStamina() <= 0) Movement.SetSprinting(false);""",
        """            if (!CreativeMode && GetStamina() <= 0)
            {
                if (IsSprinting()) Movement.SetSprinting(false);
                // [ПОВЕДЕНИЕ] Без выносливости и прыжок (как в оригинале)
                if (Movement.Jump) Movement.SetJump(false);
            }""", rel, 1)
save(rel, t)
rel = r"Command\ManagerCommand.cs"
t = load(rel)
t = rep(t, """            Registration(new CommandWeather(server));
""", """            Registration(new CommandWeather(server));
            Registration(new CommandAttribute(server));
""", rel, 1)
save(rel, t)
print("attributes_stamina ok")
