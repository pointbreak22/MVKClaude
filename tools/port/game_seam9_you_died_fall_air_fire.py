"""[ПОВЕДЕНИЕ] Огонь из оригинала Vge (пункт 3 переноса; коммиты fb2d3b6, 194427a, 3873585, f195303, b02b031,
e59f636, b862bd2, ec6e22f, cd8aa04, 1fe1d54, b49b2ce, спички из 4a7abd5), часть игры:
- материал «Fire» (обжигает, гасится с FireFizz) регистрируется последним, блок огня BlockFireMvk на нём
  (место в списке блоков прежнее), блок «Terracotta» (обожжённая глина) — последним;
- спички (ItemFlint с шансом 1) и предмет-блок терракоты регистрируются последними;
- горение сущностей в DamageLiving: в клетке с материалом FireHazard (огонь, лава) урон .5 раз в 5 тактов,
  первые два касания без урона, сущность загорается на 8 с и её отталкивает от огня; горящая получает .5 раз
  в секунду, в жидкости гаснет. Флаг «горит» уходит клиенту, там языки пламени (EntityLiving._UpdateFire)."""
import os
from portlib import load, save, rep, ROOT
GAME = os.path.join(ROOT, r"src\Mvk.Game")

rel = r"World\Block\MaterialsMvk.cs"
t = load(rel, GAME)
t = rep(t, """        public readonly MaterialBase Rope;
""", """        public readonly MaterialBase Rope;
        /// <summary>
        /// [ПОВЕДЕНИЕ] Материал огонь (Vge 3873585)
        /// </summary>
        public readonly MaterialBase Fire;
""", rel, 1)
t = rep(t, """            Rope = reg.RegState(new MaterialMvk(EnumMaterial.Rope));
""", """            Rope = reg.RegState(new MaterialMvk(EnumMaterial.Rope));
            Fire = reg.RegState(new MaterialMvk(EnumMaterial.Fire));
""", rel, 1)
save(rel, t, GAME)

rel = r"World\Block\BlocksRegMvk.cs"
t = load(rel, GAME)
t = rep(t, """        public static BlockFireMvk Fire { get; private set; }""", """        public static BlockFireMvk Fire { get; private set; }
        /// <summary>
        /// [ПОВЕДЕНИЕ] Терракота: глина, обожжённая огнём (Vge 194427a)
        /// </summary>
        public static BlockBase Terracotta { get; private set; }""", rel, 1)
t = rep(t, """            BlocksReg.RegisterBlockClass("Fire", Fire = new BlockFireMvk(materials.Plant));
""", """            BlocksReg.RegisterBlockClass("Fire", Fire = new BlockFireMvk(materials.Fire));
            Terracotta = BlocksReg.RegisterBlockClass("Terracotta", materials.Solid);
""", rel, 1)
save(rel, t, GAME)

rel = r"Item\ItemsRegMvk.cs"
t = load(rel, GAME)
t = rep(t, """        public static ItemBase Flint { get; private set; }""", """        public static ItemBase Flint { get; private set; }
        /// <summary>
        /// [ПОВЕДЕНИЕ] Спички (Vge 4a7abd5)
        /// </summary>
        public static ItemBase Matches { get; private set; }
        /// <summary>
        /// [ПОВЕДЕНИЕ] Терракота
        /// </summary>
        public static ItemBase Terracotta { get; private set; }""", rel, 1)
t = rep(t, """
            // Объект регистрации и данных креативного инвентаря
            Creative = new ItemsCreative();""", """
            // [ПОВЕДЕНИЕ] Огонь: спички и терракота (последними, чтобы не сдвигать прежние индексы)
            ItemsReg.RegisterItemClass("Matches", Matches = new ItemFlint(1), _ItemsForBlock);
            ItemsReg.RegisterItemClass("Terracotta", Terracotta = new ItemBlock(BlocksRegMvk.Terracotta));

            // Объект регистрации и данных креативного инвентаря
            Creative = new ItemsCreative();""", rel, 1)
save(rel, t, GAME)

rel = r"Item\ItemsCreative.cs"
t = load(rel, GAME)
t = rep(t, """            tabItemsForBlock.Add(new ItemStack(ItemsRegMvk.Flint));""", """            tabItemsForBlock.Add(new ItemStack(ItemsRegMvk.Flint));
            tabItemsForBlock.Add(new ItemStack(ItemsRegMvk.Matches));""", rel, 1)
t = rep(t, """            tabBlocks.Add(new ItemStack(ItemsRegMvk.Brol));""", """            tabBlocks.Add(new ItemStack(ItemsRegMvk.Brol));
            tabBlocks.Add(new ItemStack(ItemsRegMvk.Terracotta));""", rel, 1)
save(rel, t, GAME)

rel = r"Entity\Damage\DamageLiving.cs"
t = load(rel, GAME)
t = rep(t, """            // [ПОВЕДЕНИЕ] Запас воздуха и утопление
            _UpdateAir();
""", """            // [ПОВЕДЕНИЕ] Запас воздуха и утопление
            _UpdateAir();
            // [ПОВЕДЕНИЕ] Огонь и горение
            _UpdateFire();
""", rel, 1)
t = rep(t, """        public DamageLiving(EntityLiving entity)
        {""", """        /// <summary>
        /// Пауза между уронами в огне, тактов
        /// </summary>
        private const int _InvulnerableFire = 5;
        /// <summary>
        /// Сколько первых касаний огня без урона
        /// </summary>
        private const int _InvulnerableBeginDefault = 2;
        /// <summary>
        /// Сколько ещё касаний огня без урона
        /// </summary>
        private int _invulnerableBegin;
        /// <summary>
        /// Пауза до следующего урона в огне
        /// </summary>
        private int _invulnerable;
        /// <summary>
        /// Сколько тактов ещё горит сущность
        /// </summary>
        private int _fireTakt;
        /// <summary>
        /// Индекс звука шипения при тушении, -1 ещё не найден
        /// </summary>
        private static int _sampleFizz = -1;

        /// <summary>
        /// [ПОВЕДЕНИЕ] Огонь (Vge 3873585, b49b2ce): урон в клетках с FireHazard, горение, тушение в жидкости
        /// </summary>
        private void _UpdateFire()
        {
            WorldServer world = _worldServer;
            if (world == null) return;
            if (_entity.GetHealth() <= 0)
            {
                if (_fireTakt > 0 || _entity.InFire())
                {
                    _fireTakt = 0;
                    _entity.SetInFire(false);
                }
                return;
            }
            if (_invulnerable > 0) _invulnerable--;

            // Горение: раз в секунду урон, флаг «горит» для клиента
            if (_fireTakt > 0)
            {
                _fireTakt--;
                if (_fireTakt % 20 == 0)
                {
                    _entity.SetInFire(_fireTakt > 0);
                    OnAttack((byte)EnumDamageSource.OnFire, -1, .5f);
                }
            }

            // Клетки, которые занимает сущность: огонь и жидкость
            float w = _entity.Size.GetWidth(), h = _entity.Size.GetHeight();
            int x0 = Mth.Floor(_entity.PosX - w), x1 = Mth.Floor(_entity.PosX + w - .001f);
            int y0 = Mth.Floor(_entity.PosY), y1 = Mth.Floor(_entity.PosY + h - .001f);
            int z0 = Mth.Floor(_entity.PosZ - w), z1 = Mth.Floor(_entity.PosZ + w - .001f);
            bool found = false, liquid = false;
            int fx = 0, fy = 0, fz = 0;
            Mvk.Engine.World.Block.BlockPos pos;
            Mvk.Engine.World.Block.BlockState state;
            Mvk.Engine.World.Block.BlockBase block;
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    for (int z = z0; z <= z1; z++)
                    {
                        pos = new Mvk.Engine.World.Block.BlockPos(x, y, z);
                        state = world.GetBlockState(pos);
                        block = state.GetBlock();
                        if (block.Material.FireHazard)
                        {
                            if (!found || y < fy)
                            {
                                fx = x; fy = y; fz = z;
                                found = true;
                            }
                        }
                        else if (block.IsLiquid(state)) liquid = true;
                    }
                }
            }

            if (!found)
            {
                // Вне огня снова две «бесплатные» секунды касания
                _invulnerableBegin = _InvulnerableBeginDefault;
                if (liquid && _entity.InFire())
                {
                    // В воде гаснет
                    _entity.SetInFire(false);
                    _fireTakt = 0;
                    if (_sampleFizz < 0) _sampleFizz = Mvk.Engine.Audio.AudioIndexs.GetKey("FireFizz");
                    world.PlaySoundDistance(_sampleFizz, _entity.GetPositionCenterVec(), 1f, 1f);
                }
                return;
            }

            if (_IsImmuneToAll() || _IsImmuneToFire() || _invulnerable > 0) return;
            _invulnerable = _InvulnerableFire;

            if (_invulnerableBegin > 0) _invulnerableBegin--;
            else
            {
                float hitY = Math.Max(fy, _entity.PosY) - _entity.PosY;
                if (OnAttack((byte)EnumDamageSource.InFire, hitY, .5f)) _SetFire(160);
            }

            // Отталкивает от огня
            float dx = _entity.PosX - (fx + .5f);
            float dz = _entity.PosZ - (fz + .5f);
            float len = MathF.Sqrt(dx * dx + dz * dz);
            if (len > .01f) _entity.SetPhysicsImpulse(dx / len * .2f, 0, dz / len * .2f);
            else
            {
                // Точно в центре блока — назад от взгляда
                Vector3 ray = Glm.Ray(_entity.RotationYaw, 0);
                _entity.SetPhysicsImpulse(ray.X * -.2f, 0, ray.Z * -.2f);
            }
        }

        /// <summary>
        /// Задать сколько тактов будет гореть сущность, сохраняя фазу ежесекундного урона
        /// </summary>
        private void _SetFire(int takt)
        {
            if (_fireTakt < takt)
            {
                int phase = _fireTakt % 20;
                int f = takt - takt % 20 + phase;
                _fireTakt = f < takt ? f + 20 : f;
            }
        }

        public DamageLiving(EntityLiving entity)
        {""", rel, 1)
save(rel, t, GAME)

# Частицы горения у кур
rel = r"Entity\List\EntityChicken.cs"
t = load(rel, GAME)
t = rep(t, """            _RotationBody();
            Render.UpdateClient(world, deltaTime);
        }""", """            _RotationBody();
            Render.UpdateClient(world, deltaTime);
            // [ПОВЕДЕНИЕ] Частицы горения
            _UpdateFire(world);
        }""", rel, 1)
save(rel, t, GAME)
print("game fire ok")
