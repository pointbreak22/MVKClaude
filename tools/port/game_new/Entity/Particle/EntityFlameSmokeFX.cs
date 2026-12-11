using Mvk.Engine.Entity.Particle;
using Mvk.Core.Maths;

namespace Mvk.Game.Entity.Particle
{
    /// <summary>
    /// [ПОВЕДЕНИЕ] Сущность частички, языки пламени с дымом (Vge fb2d3b6): жёлтый язык растёт и краснеет,
    /// затем уменьшается и темнеет, а в конце светлеет дымом
    /// </summary>
    public class EntityFlameSmokeFX : EntityFX
    {
        /// <summary>
        /// Начальный размер
        /// </summary>
        private float _sizeBegin;
        /// <summary>
        /// Начальный цвет
        /// </summary>
        private float _colorBegin;

        public EntityFlameSmokeFX() : base(EnumParticleDraw.Sprite)
            => _gravity = -.005f;

        /// <summary>
        /// Инизциализация размера жизни и прочего, индивидуально для типа сущности частички
        /// </summary>
        protected override void _Init(int parameter)
        {
            base._Init(parameter);
            _maxAge = 60 + _rand.Next(90);
        }

        /// <summary>
        /// Запуск сущности после всех инициализаций
        /// </summary>
        public override void InitRun(Vector3 pos, Vector3 motion)
        {
            PosPrevX = PosX = pos.X;
            PosPrevY = PosY = pos.Y;
            PosPrevZ = PosZ = pos.Z;

            float y = motion.Y;
            motion.X += (_rand.Next(200) - 100) * .004f;
            motion.Z += (_rand.Next(200) - 100) * .004f;
            float r = (_rand.NextFloat() + _rand.NextFloat() + 1f) * .036f;
            motion = motion / Glm.Distance(motion) * r;
            motion.Y = Mth.Abs(y) + .02f;
            motion *= .2f;
            Physics.MotionX = motion.X;
            Physics.MotionY = motion.Y;
            Physics.MotionZ = motion.Z;

            _sizeBegin = Scale = (.125f + _rand.NextFloat() * .25f) * 4;
            _colorBegin = _rand.NextFloat() * 2f;
            if (_colorBegin > 1f) _colorBegin = 1f;

            Color = new Vector4(1, 1, 0, 1);
            Uv = new Vector4(0, 0, .03125f, .03125f);
        }

        protected override void _Update()
        {
            float f = _age / (float)_maxAge;
            float v = _age * 16 / _maxAge * .03125f;
            Uv = new Vector4(v, 0, v + .03125f, .03125f);
            f = 1 - f;
            f *= f;
            f = 1 - f;

            if (f < .25f)
            {
                // Жёлтый в красный, размер растёт
                Scale = _sizeBegin * (f * 16f);
                Color = new Vector4(1, 1 - f * 1.5f, 0, 1);
            }
            else if (f < .5f)
            {
                // Красный большой в мелкий чёрный
                Scale = _sizeBegin * (10 * (.65f - f));
                f = (.5f - f) * 4f * _colorBegin;
                Color = new Vector4(f, .5f * f, 0, 1);
            }
            else
            {
                // Чёрный в белый дым
                f = (f - .5f) * 2f * _colorBegin;
                Color = new Vector4(f, f, f, 1);
            }
        }
    }
}
