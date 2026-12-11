"""[ПОВЕДЕНИЕ] Огонь из оригинала Vge (коммиты fb2d3b6, 194427a, 3873585, b02b031, b862bd2, b49b2ce; пункт 3 переноса),
часть движка:
- свойства блока из json: горючесть Combustibility, шансы IgniteOddsSunbathing и BurnOdds, скользкость Slipperiness,
  устойчивость к взрывам Resistance (поля были, ключи json не читались), IgnoreOwn — рисовать стороны между блоками
  одного типа (огонь рядом с огнём);
- материал FireHazard — обжигает сущность (огонь, лава);
- физика частиц PhysicsFX: как баллистика, но сквозь сущности (дым и пламя у горящей сущности не гаснут сразу),
  флаг частицы _noClip;
- частицы горения сущности на клиенте: EntityLiving._UpdateFire раз в 6 тактов при флаге «горит» (метаданные,
  ставит сервер), частица задаётся игрой (FireParticleId)."""
from portlib import load, save, rep

rel = r"World\Block\Ctb.cs"
t = load(rel)
t = rep(t, """        public const string Translucent = "Translucent";""", """        public const string Translucent = "Translucent";
        /// <summary>
        /// [ПОВЕДЕНИЕ] Игнорировать собственный тип, стороны между такими блоками рисуются (огонь). (bool)
        /// </summary>
        public const string IgnoreOwn = "IgnoreOwn";
        /// <summary>
        /// [ПОВЕДЕНИЕ] Устойчивость блоков к взрывам. (float)
        /// </summary>
        public const string Resistance = "Resistance";
        /// <summary>
        /// [ПОВЕДЕНИЕ] Скользкость: 0.6 обычная, 0.8 слизь, 0.98 лёд. (float)
        /// </summary>
        public const string Slipperiness = "Slipperiness";
        /// <summary>
        /// [ПОВЕДЕНИЕ] Горючесть материала: огонь держится рядом. (bool)
        /// </summary>
        public const string Combustibility = "Combustibility";
        /// <summary>
        /// [ПОВЕДЕНИЕ] Шансы загорания соседнего воздуха 0-100 %, 100 сразу. (byte)
        /// </summary>
        public const string IgniteOddsSunbathing = "IgniteOddsSunbathing";
        /// <summary>
        /// [ПОВЕДЕНИЕ] Шансы сгореть 0-100 %, 100 сразу. (byte)
        /// </summary>
        public const string BurnOdds = "BurnOdds";""", rel, 1)
save(rel, t)

rel = r"World\Block\BlockBase.cs"
t = load(rel)
t = rep(t, """        public bool Translucent = false;""", """        public bool Translucent = false;
        /// <summary>
        /// [ПОВЕДЕНИЕ] Игнорировать собственный тип: стороны между такими блоками рисуются (огонь), Vge fb2d3b6
        /// </summary>
        public bool IgnoreOwn = false;""", rel, 1)
t = rep(t, """                    if (json.IsKey(Ctb.Passable)) Passable = json.GetBool();""",
        """                    if (json.IsKey(Ctb.Passable)) Passable = json.GetBool();
                    if (json.IsKey(Ctb.IgnoreOwn)) IgnoreOwn = json.GetBool();
                    if (json.IsKey(Ctb.Resistance)) Resistance = json.GetFloat();
                    if (json.IsKey(Ctb.Slipperiness)) Slipperiness = json.GetFloat();
                    if (json.IsKey(Ctb.Combustibility)) Combustibility = json.GetBool();
                    if (json.IsKey(Ctb.IgniteOddsSunbathing)) IgniteOddsSunbathing = (byte)json.GetInt();
                    if (json.IsKey(Ctb.BurnOdds)) BurnOdds = (byte)json.GetInt();""", rel, 1)
save(rel, t)

rel = r"World\Block\Ctm.cs"
t = load(rel)
t = rep(t, """        public const string Ignites = "Ignites";""", """        public const string Ignites = "Ignites";
        /// <summary>
        /// [ПОВЕДЕНИЕ] Обжигает сущность, которая в нём (огонь, лава). (bool)
        /// </summary>
        public const string FireHazard = "FireHazard";""", rel, 1)
save(rel, t)

rel = r"World\Block\MaterialBase.cs"
t = load(rel)
t = rep(t, """        public bool Ignites { get; private set; }""", """        public bool Ignites { get; private set; }
        /// <summary>
        /// [ПОВЕДЕНИЕ] Обжигает сущность, которая в нём (огонь, лава), Vge 3873585
        /// </summary>
        public bool FireHazard { get; private set; }""", rel, 1)
t = rep(t, """                if (json.IsKey(Ctm.Ignites)) Ignites = json.GetBool();""",
        """                if (json.IsKey(Ctm.Ignites)) Ignites = json.GetBool();
                if (json.IsKey(Ctm.FireHazard)) FireHazard = json.GetBool();""", rel, 1)
save(rel, t)

rel = r"Entity\Physics\PhysicsBase.cs"
t = load(rel)
t = rep(t, """        /// <summary>
        /// Проверка перемещения со столкновением для быстрых сущностей точек, балистики
        /// </summary>""", """        /// <summary>
        /// [ПОВЕДЕНИЕ] Проверка перемещения со столкновением для частиц: только блоки, сущности не мешают (Vge b02b031)
        /// </summary>
        /// <param name="collidable">false - учитываем все блоки, без атрибуты NoCollision</param>
        protected void _CheckMoveCollidingPointNotEntity(bool collidable)
        {
            if (!Entity.NoClip)
            {
                Vector3 dir = new Vector3(MotionX, MotionY, MotionZ);
                Collision.RayCastBlock(Entity.PosX, Entity.PosY, Entity.PosZ,
                    dir.Normalize(), Glm.Distance(dir), collidable);

                if (Collision.MovingObject.IsCollision())
                {
                    Entity.OnImpact(Collision.World, Collision.MovingObject);
                    if (Collision.MovingObject.IsBlock()
                        && Collision.MovingObject.BlockPosition.Y == (int)Entity.PosY)
                    {
                        if (CaughtInBlock < CountTickCaughtMax)
                        {
                            CaughtInBlock++;
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Проверка перемещения со столкновением для быстрых сущностей точек, балистики
        /// </summary>""", rel, 1)
save(rel, t)

rel = r"Entity\Particle\EntityFX.cs"
t = load(rel)
t = rep(t, """        protected Rand _rand = null!;
""", """        protected Rand _rand = null!;
        /// <summary>
        /// [ПОВЕДЕНИЕ] Может проходить сквозь стены (после третьего такта), Vge fb2d3b6
        /// </summary>
        protected bool _noClip = false;
""", rel, 1)
t = rep(t, """            Physics = new PhysicsBallistics(world.Collision, this, true);""",
        """            Physics = new PhysicsFX(world.Collision, this);""", rel, 1)
t = rep(t, """                if (_age == 3)
                {
                    NoClip = false;
                }""", """                if (_age == 3)
                {
                    NoClip = _noClip;
                }""", rel, 1)
save(rel, t)

rel = r"Entity\EntityLiving.cs"
t = load(rel)
t = rep(t, """        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetInFire(bool fire) => SetFlag(0, fire);
""", """        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetInFire(bool fire) => SetFlag(0, fire);

        /// <summary>
        /// [ПОВЕДЕНИЕ] Частица горения сущности (задаёт игра), -1 нет
        /// </summary>
        public static int FireParticleId = -1;
        /// <summary>
        /// Счётчик тактов огня для частиц
        /// </summary>
        private int _fireParticles;

        /// <summary>
        /// [ПОВЕДЕНИЕ] Частицы горения на клиенте каждые 6 тактов, пока сущность горит (Vge b862bd2)
        /// </summary>
        protected void _UpdateFire(WorldClient world)
        {
            if (InFire() && ++_fireParticles > 5)
            {
                _fireParticles = 0;
                _SpawnParticlesFire(world);
            }
        }

        /// <summary>
        /// [ПОВЕДЕНИЕ] Эффект горения: языки пламени с дымом по объёму сущности
        /// </summary>
        protected virtual void _SpawnParticlesFire(WorldClient world)
        {
            if (FireParticleId < 0) return;
            float w = Size.GetWidth() * 2f, h = Size.GetHeight();
            int count = (int)(w * w * h);
            if (count < 2) count = 2;
            world.SpawnParticle((ushort)FireParticleId, count, GetPositionCenterVec(), new Vector3(w, h, w), 1, 0);
        }
""", rel, 1)
save(rel, t)

rel = r"Entity\Player\PlayerClient.cs"
t = load(rel)
t = rep(t, """            // Обновить звуки шагов
            if (!IsSpectator()) _UpdateSoundSteps(world);
        }""", """            // Обновить звуки шагов
            if (!IsSpectator()) _UpdateSoundSteps(world);

            // [ПОВЕДЕНИЕ] Частицы горения
            _UpdateFire(world);
        }""", rel, 1)
save(rel, t)

rel = r"Entity\Player\PlayerClientOwner.cs"
t = load(rel)
t = rep(t, """            Render.UpdateClient(world, deltaTime);

            // Обновить звуки шагов
            if (!IsSpectator()) _UpdateSoundSteps(world);
        }""", """            Render.UpdateClient(world, deltaTime);

            // Обновить звуки шагов
            if (!IsSpectator()) _UpdateSoundSteps(world);

            // [ПОВЕДЕНИЕ] Частицы горения
            _UpdateFire(world);
        }""", rel, 1)
save(rel, t)
print("fire ok")
