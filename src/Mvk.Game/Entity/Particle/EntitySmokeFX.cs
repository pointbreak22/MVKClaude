using Mvk.Engine.Entity.Particle;
using Mvk.Core.Maths;

namespace Mvk.Game.Entity.Particle
{
    /// <summary>
    /// Сущность частички, дым. [ПОВЕДЕНИЕ] Кадры из нового атласа Particles.png (Vge fb2d3b6), цвет от серого до белого
    /// </summary>
    public class EntitySmokeFX : EntityFX
    {
        public EntitySmokeFX() : base(EnumParticleDraw.Sprite)
            => _gravity = -.004f;

        /// <summary>
        /// Инизциализация размера жизни и прочего, индивидуально для типа сущности частички
        /// </summary>
        protected override void _Init(int parameter)
        {
            base._Init(parameter);
            _maxAge = 200 + _rand.Next(90);
        }

        /// <summary>
        /// Запуск сущности после всех инициализаций, как правило только на сервере
        /// </summary>
        public override void InitRun(Vector3 pos, Vector3 motion)
        {
            PosPrevX = PosX = pos.X;
            PosPrevY = PosY = pos.Y;
            PosPrevZ = PosZ = pos.Z;

            motion.X += (_rand.Next(200) - 100) * .004f;
            motion.Y += (_rand.Next(200) - 100) * .004f;
            motion.Z += (_rand.Next(200) - 100) * .004f;
            float r = (_rand.NextFloat() + _rand.NextFloat() + 1f) * .06f;
            motion = motion / Glm.Distance(motion) * r;
            motion.Y += 1f;

            motion.X = motion.X * .1f;
            motion.Z = motion.Z * .1f;
            motion.Y = motion.Y * .025f;

            Physics.MotionX = motion.X;
            Physics.MotionY = motion.Y;
            Physics.MotionZ = motion.Z;

            Scale = 1f + _rand.NextFloat() * 2f;
            float c = _rand.NextFloat() * 2f;
            if (c > 1f) c = 1f;
            Color = new Vector4(c, c, c, 1);
            Uv = new Vector4(.125f, 0, .15625f, .03125f);
        }

        protected override void _Update()
        {
            float v = _age * 12 / _maxAge * .03125f + .125f;
            Uv = new Vector4(v, 0, v + .03125f, .03125f);
        }
    }
}
