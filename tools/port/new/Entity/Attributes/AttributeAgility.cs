#nullable enable
using System;
using Mvk.Engine.Entity.Player;

namespace Mvk.Engine.Entity.Attributes
{
    /// <summary>
    /// [ПОВЕДЕНИЕ] Опыт ловкости за перемещение (перенос AttributeAgility Vge после dfbd814, без лазания и
    /// выносливости: выносливость в порте своя). Только сервер, по пакетам позиции игрока.
    /// Веса за блок пути: плавание 0,25, бег 0,1, крадучись 0,2, ходьба 0,0125, по дну 0,075; прыжок с места
    /// в движении 0,125 (8 прыжков — очко). Падение и телепорт (больше 4 блоков за пакет) не считаются.
    /// </summary>
    public sealed class AttributeAgility
    {
        /// <summary>
        /// Был ли игрок на земле в прошлом пакете (начало прыжка)
        /// </summary>
        private bool _onGroundPrev = true;
        /// <summary>
        /// Накопитель пути, в очках с учётом веса
        /// </summary>
        private float _path;

        /// <summary>
        /// Засчитать перемещение за пакет позиции; dx, dy, dz — смещение в блоках
        /// </summary>
        public void AddMovement(PlayerServer player, float dx, float dy, float dz)
        {
            float xz = MathF.Sqrt(dx * dx + dz * dz);
            if (xz > 4f || dy > 4f || dy < -4f) return;
            if (player.PresenceBlocks.IsInLiquid)
            {
                _path += player.OnGround ? xz * .075f : MathF.Sqrt(xz * xz + dy * dy) * .25f;
            }
            else if (player.OnGround)
            {
                if (player.IsSprinting()) _path += xz * .1f;
                else if (player.IsSneaking()) _path += xz * .2f;
                else _path += xz * .0125f;
            }
            else if (_onGroundPrev && dy > 0 && xz > 0)
            {
                // Оттолкнулись от земли в движении
                _path += .125f;
            }
            _onGroundPrev = player.OnGround;

            if (_path >= 1f)
            {
                int add = (int)_path;
                _path -= add;
                player.Attributes.Add(player, EnumAttribute.Agility, add);
            }
        }
    }
}
