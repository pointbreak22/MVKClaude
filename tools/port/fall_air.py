"""[ПОВЕДЕНИЕ] Урон от падения и запас воздуха из оригинала Vge (коммиты 6601ccb «Fall», 2f3af2e «Кислород»,
26f740c, 028a101 «IsNoAir»):
- падение: физика фиксирует приземление как раньше (EntityBase.Fall, порядок такта не меняется), EntityLiving
  берёт мягкость блока под ногами (в жидкости 0) и считает урон формулой автора (с ~7 блоков); моб получает урон
  на сервере, игрок-клиент шлёт PacketC0DPlayerFall, сервер наносит урон (PlayerServer.PacketPlayerFall);
- мягкость блока Softness (json, по умолчанию 1);
- воздух: EntityLiving.GetAir/SetAir, у моба поле, у игрока четвёртое поле метаданных (short, после выносливости);
  BlockBase.IsLiquidEye — глаза в жидкости с учётом доп. жидкости, уровня и блока сверху (Vge 028a101)."""
from portlib import load, save, rep

rel = r"Network\PacketsInit.cs"
t = load(rel)
t = rep(t, """                case 0x0C: return new PacketC0CHandControl();""", """                case 0x0C: return new PacketC0CHandControl();
                case 0x0D: return new PacketC0DPlayerFall();""", rel, 1)
save(rel, t)

rel = r"Network\ProcessServerPackets.cs"
t = load(rel)
t = rep(t, """                    case 0x0C: _Handle0CHandControl(sp.Side, (PacketC0CHandControl)sp.Packet); break;""",
        """                    case 0x0C: _Handle0CHandControl(sp.Side, (PacketC0CHandControl)sp.Packet); break;
                    case 0x0D: _server.Players.FindPlayerBySocket(sp.Side!)?.PacketPlayerFall((PacketC0DPlayerFall)sp.Packet); break;""", rel, 1)
save(rel, t)

rel = r"World\Block\Ctb.cs"
t = load(rel)
t = rep(t, """        public const string Translucent = "Translucent";""", """        public const string Translucent = "Translucent";
        /// <summary>
        /// [ПОВЕДЕНИЕ] Мягкость: 1 — жёсткий (по умолчанию), 0 — урона от падения нет (float)
        /// </summary>
        public const string Softness = "Softness";""", rel, 1)
save(rel, t)

rel = r"World\Block\BlockBase.cs"
t = load(rel)
t = rep(t, """        public float Slipperiness { get; private set; } = .6f;""", """        public float Slipperiness { get; private set; } = .6f;
        /// <summary>
        /// [ПОВЕДЕНИЕ] Мягкость: 1 — жёсткий (по умолчанию), 0 — урона от падения нет (Vge 6601ccb)
        /// </summary>
        public float Softness { get; private set; } = 1f;""", rel, 1)
t = rep(t, """                    if (json.IsKey(Ctb.IsDestorySecond)) IsDestorySecond = json.GetBool();""",
        """                    if (json.IsKey(Ctb.IsDestorySecond)) IsDestorySecond = json.GetBool();
                    if (json.IsKey(Ctb.Softness)) Softness = json.GetFloat();""", rel, 1)
t = rep(t, """        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetAddLiquidMet(int met) => (met >> 12) & 0xF;""", """        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetAddLiquidMet(int met) => (met >> 12) & 0xF;

        /// <summary>
        /// [ПОВЕДЕНИЕ] Есть ли жидкость в блоке (своя или дополнительная), Vge 028a101
        /// </summary>
        public bool IsLiquid(BlockState blockState) => Material.Liquid || IsAddLiquid(blockState.Met);

        /// <summary>
        /// [ПОВЕДЕНИЕ] Закрывает ли жидкость этого блока глаза на высоте eyeY (Vge 028a101): цельный блок жидкости —
        /// да; неполный — если глаза ниже уровня или сверху тоже жидкость
        /// </summary>
        public bool IsLiquidEye(BlockState blockState, float eyeY, BlockPos blockPos, WorldBase world)
        {
            int met;
            if (Material.Liquid) met = blockState.Met & 0xF;
            else if (IsAddLiquid(blockState.Met)) met = GetAddLiquidMet(blockState.Met);
            else return false;
            if (met == 0) return true;
            if (eyeY - (int)eyeY < met / 16f) return true;
            blockPos.Y++;
            BlockState up = world.GetBlockState(blockPos);
            return up.GetBlock().IsLiquid(up);
        }""", rel, 1)
save(rel, t)

rel = r"Entity\EntityBase.cs"
t = load(rel)
t = rep(t, """        public virtual void Fall(float distance, float motionY) { }""", """        public virtual void Fall(float distance, float motionY) { }

        /// <summary>
        /// [ПОВЕДЕНИЕ] Урон от падения (Vge 6601ccb)
        /// </summary>
        /// <param name="rate">Скорость падения, отрицательное значение</param>
        /// <param name="distance">Расстояние падения в блоках</param>
        /// <param name="softness">Мягкость под ногами</param>
        protected virtual void _FallDamage(float rate, float distance, float softness) { }""", rel, 1)
save(rel, t)

rel = r"Entity\EntityLiving.cs"
t = load(rel)
t = rep(t, """        public virtual float GetEyeHeight() => SizeLiving.GetEye();""", """        public virtual float GetEyeHeight() => SizeLiving.GetEye();

        #region Fall Air

        /// <summary>
        /// [ПОВЕДЕНИЕ] Приземление: мягкость под ногами (в жидкости 0) и урон от падения (Vge 6601ccb)
        /// </summary>
        public override void Fall(float distance, float motionY)
        {
            WorldBase world = _FallWorld();
            if (world == null) return;
            BlockPos feet = new BlockPos(PosX, PosY, PosZ);
            BlockState state = world.GetBlockState(feet);
            float softness;
            if (state.GetBlock().IsLiquid(state)) softness = 0;
            else softness = world.GetBlockState(new BlockPos(PosX, PosY - .5f, PosZ)).GetBlock().Softness;
            _FallDamage(motionY, distance, softness);
        }

        /// <summary>
        /// [ПОВЕДЕНИЕ] Мир, где проверяется место приземления (у моба — мир сервера, у своего игрока — мир клиента)
        /// </summary>
        protected virtual WorldBase _FallWorld() => GetWorldServer();

        /// <summary>
        /// [ПОВЕДЕНИЕ] Урон от падения по формуле автора: с ~7 блоков (скорость меньше -1,4), 20 блоков — 11 урона
        /// </summary>
        protected override void _FallDamage(float rate, float distance, float softness)
        {
            if (softness <= 0 || rate >= -1.4f || Damage == null) return;
            float damage = -rate;
            damage = 3.1f * (damage * damage - 1.96f);
            damage = Mth.Floor(damage * 2f) / 2f + 1;
            damage *= softness;
            Damage.OnAttack((byte)EnumDamageSource.Fall, -2, damage);
        }

        /// <summary>
        /// [ПОВЕДЕНИЕ] Задать запас воздуха (Vge 2f3af2e)
        /// </summary>
        public virtual void SetAir(int air) { }

        /// <summary>
        /// [ПОВЕДЕНИЕ] Запас воздуха, полный — DamageBase.AirDefault
        /// </summary>
        public virtual int GetAir() => DamageBase.AirDefault;

        #endregion""", rel, 1)
if "using Mvk.Engine.World.Block;" not in t:
    t = t.replace("using Mvk.Engine.World;", "using Mvk.Engine.World;\nusing Mvk.Engine.World.Block;", 1)
save(rel, t)

rel = r"Entity\DamageBase.cs"
t = load(rel)
t = rep(t, """    public abstract class DamageBase
    {""", """    public abstract class DamageBase
    {
        /// <summary>
        /// [ПОВЕДЕНИЕ] Полный запас воздуха в тактах (Vge 2f3af2e)
        /// </summary>
        public const short AirDefault = 300;
""", rel, 1)
save(rel, t)

rel = r"Entity\EntityMob.cs"
t = load(rel)
t = rep(t, """        private byte _flagMovement;""", """        private byte _flagMovement;
        /// <summary>
        /// [ПОВЕДЕНИЕ] Запас воздуха
        /// </summary>
        private int _air = DamageBase.AirDefault;

        /// <summary>
        /// [ПОВЕДЕНИЕ] Задать запас воздуха
        /// </summary>
        public override void SetAir(int air) => _air = air;

        /// <summary>
        /// [ПОВЕДЕНИЕ] Запас воздуха
        /// </summary>
        public override int GetAir() => _air;""", rel, 1)
save(rel, t)

rel = r"Entity\Player\PlayerBase.cs"
t = load(rel)
t = rep(t, """        protected override int _MetaDataCount() => 3;

        protected override void _InitMetaData()
        {
            base._InitMetaData();
            MetaData.Set(2, StaminaMax);
        }""", """        protected override int _MetaDataCount() => 4;

        protected override void _InitMetaData()
        {
            base._InitMetaData();
            MetaData.Set(2, StaminaMax);
            MetaData.Set(3, DamageBase.AirDefault);
        }

        /// <summary>
        /// [ПОВЕДЕНИЕ] Задать запас воздуха (поле метаданных 3, Vge 2f3af2e)
        /// </summary>
        public override void SetAir(int air) => MetaData.UpdateObject(3, (short)air);

        /// <summary>
        /// [ПОВЕДЕНИЕ] Запас воздуха (поле метаданных 3)
        /// </summary>
        public override int GetAir() => MetaData.GetShort(3);""", rel, 1)
save(rel, t)

rel = r"Entity\Player\PlayerServer.cs"
t = load(rel)
t = rep(t, """        public virtual void Respawn() { }""", """        public virtual void Respawn() { }

        /// <summary>
        /// [ПОВЕДЕНИЕ] Пакет падения игрока: урон по скорости и мягкости, присланным клиентом (Vge 6601ccb)
        /// </summary>
        public void PacketPlayerFall(PacketC0DPlayerFall packet)
            => _FallDamage(packet.Rate, packet.Distance, packet.Softness);""", rel, 1)
save(rel, t)

rel = r"Entity\Player\PlayerClientOwner.cs"
t = load(rel)
t = rep(t, """            Console.WriteLine("FallDetection " + distance + " " + motionY);
""", """            // [ПОВЕДЕНИЕ] Мягкость места и пакет падения серверу (Vge 6601ccb)
            base.Fall(distance, motionY);
""", rel, 1)
t = rep(t, """        #region Death
""", """        /// <summary>
        /// [ПОВЕДЕНИЕ] Место приземления проверяется в мире клиента
        /// </summary>
        protected override WorldBase _FallWorld() => _game.World;

        /// <summary>
        /// [ПОВЕДЕНИЕ] Урон от падения считает сервер: отправить ему скорость, расстояние и мягкость
        /// </summary>
        protected override void _FallDamage(float rate, float distance, float softness)
            => _game.TrancivePacket(new PacketC0DPlayerFall(rate, distance, softness));

        #region Death
""", rel, 1)
save(rel, t)
print("fall_air ok")
