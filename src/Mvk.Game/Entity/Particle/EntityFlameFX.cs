using Mvk.Engine.Entity.Particle;
using Mvk.Core.Maths;

namespace Mvk.Game.Entity.Particle
{
    /// <summary>
    /// [ПОВЕДЕНИЕ] Сущность частички, пламя (Vge fb2d3b6)
    /// </summary>
    public class EntityFlameFX : EntityFX
    {
        /// <summary>
        /// Начальный масштаб частицы
        /// </summary>
        private float _flameScale;

        public EntityFlameFX() : base(EnumParticleDraw.Sprite)
            => _gravity = 0;

        /// <summary>
        /// Инизциализация размера жизни и прочего, индивидуально для типа сущности частички
        /// </summary>
        protected override void _Init(int parameter)
        {
            base._Init(parameter);
            _maxAge = 20 + _rand.Next(60);
            _noClip = true;
        }

        /// <summary>
        /// Запуск сущности после всех инициализаций
        /// </summary>
        public override void InitRun(Vector3 pos, Vector3 motion)
        {
            PosPrevX = PosX = pos.X;
            PosPrevY = PosY = pos.Y;
            PosPrevZ = PosZ = pos.Z;
            _flameScale = Scale = .8f + _rand.NextFloat() * .4f;
            Color = new Vector4(1);
            Uv = new Vector4(0, .03125f, .03125f, .0625f);
        }

        /// <summary>
        /// Игровой такт
        /// </summary>
        public override void Update()
        {
            if (_age++ > _maxAge)
            {
                SetDead();
            }
            else
            {
                Scale = _flameScale * (1 + (Glm.Cos(_age * .2f) + 2f) * .16f);
                float v = _age * 16 / _maxAge * .03125f;
                Uv = new Vector4(v, .03125f, v + .03125f, .0625f);
            }
        }
    }
}
