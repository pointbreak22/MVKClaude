#nullable enable
using Mvk.Engine.World;

namespace Mvk.Engine.Entity.Physics
{
    /// <summary>
    /// [ПОВЕДЕНИЕ] Физика частиц (Vge b02b031): как баллистика через RayCast, но сущности не мешают
    /// </summary>
    public class PhysicsFX : PhysicsBase
    {
        public PhysicsFX(CollisionBase collision, EntityBase entity)
            : base(collision, entity, 0) { }

        /// <summary>
        /// Обновить данные в такте игры
        /// </summary>
        public override void LivingUpdate()
        {
            // Лимит по максимальному импульсу
            _ImpulseLimit();

            // Проверка коллизии только с блоками
            _CheckMoveCollidingPointNotEntity(true);

            // Если мелочь убираем
            ResetMinimumMotion();

            // Фиксируем перемещение
            IsMotionChange = MotionX != 0 || MotionY != 0 || MotionZ != 0;

            if (IsMotionChange)
            {
                Entity.PosX += MotionX;
                Entity.PosY += MotionY;
                Entity.PosZ += MotionZ;
            }

            // Параметр падение 
            MotionY -= _gravity;

            // Инерция
            MotionX *= Cp.AirDrag;
            MotionY *= Cp.AirDrag;
            MotionZ *= Cp.AirDrag;
        }
    }
}
