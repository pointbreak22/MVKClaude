"""[ПОВЕДЕНИЕ] Урон от падения и утопление (Vge 2f3af2e «Кислород», 028a101 «IsNoAir», 6601ccb «Fall»,
b41e147 «Immune Creative»), сервер:
- DamageLiving: запас воздуха убывает на такт, пока глаза в жидкости (BlockBase.IsLiquidEye); после -20 — урон 1
  раз в секунду и пузыри; на воздухе восстанавливается вдвое быстрее; игрок в творческом и наблюдатель неуязвимы;
- PlayerServerMvk: первое приземление после входа в мир или возрождения не ранит (игрок появляется на высоте 100
  над точкой спавна и падает к земле).
Урон падения и утопления идёт обычным путём OnAttack (hitY -2: броня не изнашивается, защита одежды не действует —
она только от ударов, снарядов и взрывов). Имя файла — после game_seam9_you_died по алфавиту."""
import os
from portlib import load, save, rep, ROOT
GAME = os.path.join(ROOT, r"src\Mvk.Game")

rel = r"Entity\Damage\DamageLiving.cs"
t = load(rel, GAME)
t = rep(t, """        public override void Update()
        {
""", """        public override void Update()
        {
            // [ПОВЕДЕНИЕ] Запас воздуха и утопление
            _UpdateAir();
""", rel, 1)
t = rep(t, """        public DamageLiving(EntityLiving entity)""", """        /// <summary>
        /// [ПОВЕДЕНИЕ] Игрок в творческом и наблюдатель неуязвимы (Vge b41e147)
        /// </summary>
        protected override bool _IsImmuneToAll()
            => _entity is Mvk.Engine.Entity.Player.PlayerServer player && (player.CreativeMode || player.IsSpectator());

        /// <summary>
        /// [ПОВЕДЕНИЕ] Запас воздуха (Vge 2f3af2e, 028a101): глаза в жидкости — убывает на такт, после -20 урон 1
        /// (раз в секунду) и пузыри; на воздухе восстанавливается на 2 за такт
        /// </summary>
        private void _UpdateAir()
        {
            WorldServer world = _worldServer;
            if (world == null || _entity.GetHealth() <= 0 || _IsImmuneToAll() || _IsImmuneToLackOfAir()) return;
            float eye = _entity.PosY + _entity.GetEyeHeight();
            Mvk.Engine.World.Block.BlockPos pos = new Mvk.Engine.World.Block.BlockPos(_entity.PosX, eye, _entity.PosZ);
            Mvk.Engine.World.Block.BlockState state = world.GetBlockState(pos);
            int air = _entity.GetAir();
            if (state.GetBlock().IsLiquidEye(state, eye, pos, world))
            {
                air--;
                if (air <= -20)
                {
                    _entity.SetAir(0);
                    OnAttack((byte)EnumDamageSource.Drown, -2, 1f);
                    // Пузыри у головы
                    world.SpawnParticle(EntitiesFXReg.PartColorId, 20,
                        _entity.GetPositionCenterVec() + new Vector3(0, _entity.Size.GetHeight() / 2f, 0),
                        new Vector3(_entity.Size.GetWidth() * 2, .5f, _entity.Size.GetWidth() * 2), 10, 0x222288);
                }
                else _entity.SetAir(air);
            }
            else if (air < AirDefault)
            {
                _entity.SetAir(Math.Min(air + 2, AirDefault));
            }
        }

        public DamageLiving(EntityLiving entity)""", rel, 1)
save(rel, t, GAME)

rel = r"Entity\List\PlayerServerMvk.cs"
t = load(rel, GAME)
t = rep(t, """        public override void Respawn() => Vitals.Respawn(this);""", """        public override void Respawn() => Vitals.Respawn(this);

        /// <summary>
        /// [ПОВЕДЕНИЕ] Урон от падения, кроме первого приземления после входа в мир или возрождения
        /// </summary>
        protected override void _FallDamage(float rate, float distance, float softness)
        {
            if (!Vitals.IgnoreFall()) base._FallDamage(rate, distance, softness);
        }""", rel, 1)
save(rel, t, GAME)
print("game_seam9_you_died_fall_air ok")
