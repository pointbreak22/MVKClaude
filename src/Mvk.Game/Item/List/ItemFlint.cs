#nullable enable
using Mvk.Core.Maths;
using Mvk.Core.Util;
using Mvk.Engine.Audio;
using Mvk.Engine.Entity.Player;
using Mvk.Engine.Item;
using Mvk.Engine.World;
using Mvk.Engine.World.Block;
using Mvk.Game.World.Block;

namespace Mvk.Game.Item.List
{
    /// <summary>
    /// [ПОВЕДЕНИЕ] Огниво (по идее ItemFlintAndSteel старого проекта автора Mvk): клик по блоку высекает искру —
    /// с шансом 1 из IgniteChance на стороне блока загорается огонь (BlockFireMvk), иначе только искра и звук;
    /// огниво изнашивается. Другой рукой с огнивом можно поджечь динамит (как факелом). Всё решает сервер.
    /// [ПОВЕДЕНИЕ] Огонь ставится только там, где держится (BlockFireMvk.CanBlockStay, Vge e59f636), со звуком FireIgnite;
    /// этим же классом сделаны спички автора (ItemIncendiary, Vge 4a7abd5): зажигают каждый раз.
    /// </summary>
    public class ItemFlint : ItemBase
    {
        /// <summary>
        /// Шанс зажечь огонь (1 из N)
        /// </summary>
        public readonly int IgniteChance;

        /// <param name="igniteChance">Шанс зажечь огонь (1 из N): огниво 3, спички 1</param>
        public ItemFlint(int igniteChance = 3) => IgniteChance = igniteChance;

        public override ResultHandAction OnAction(bool begin, ItemStack stack, PlayerClientOwner player)
        {
            if (player.MovingObject.IsBlock()) return new ResultHandAction(10, false);
            return base.OnAction(begin, stack, player);
        }

        public override bool OnItemOnBlockPlacement(ItemStack stack, PlayerBase player, BlockPos blockPos, Pole side,
            Vector3 facing, bool flagReplaceable, float playerYaw)
        {
            if (player.GetWorld() is not WorldServer world || player is not PlayerServer server) return true;
            if (!world.GetBlockState(blockPos).GetBlock().IsReplaceable) blockPos = blockPos.Offset(side);
            Vector3 at = blockPos.ToVector3Center();
            ItemWear.DamageHeld(server, 1);
            if (IgniteChance > 1 && world.Rnd.Next(IgniteChance) != 0)
            {
                // Только искра
                world.PlaySoundDistance(AudioIndexs.GetKey("Click"), at, .8f, 1.8f + world.Rnd.NextFloat() * .3f);
                return true;
            }
            world.PlaySoundDistance(AudioIndexs.GetKey("FireIgnite"), at, 1f, world.Rnd.NextFloat() * .4f + .8f);
            BlocksRegMvk.Fire.Ignite(world, blockPos);
            return true;
        }
    }
}
