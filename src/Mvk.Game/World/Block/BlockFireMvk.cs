#nullable enable
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Mvk.Core.Json;
using Mvk.Core.Maths;
using Mvk.Core.Util;
using Mvk.Engine.Audio;
using Mvk.Engine.Util;
using Mvk.Engine.World;
using Mvk.Engine.World.Block;
using Mvk.Engine.World.Chunk;
using Mvk.Game.Entity.Particle;

namespace Mvk.Game.World.Block
{
    /// <summary>
    /// [ПОВЕДЕНИЕ] Огонь из оригинала Vge (BlockFire, коммиты fb2d3b6, 194427a, 3873585, f195303, e59f636, ec6e22f).
    /// Держится на твёрдом непрозрачном блоке снизу, на горючем снизу или у горючих стен (тогда языки пламени
    /// по их сторонам). Каждые 1,5–2 с стареет на 0–2 (до 15 — гаснет), поджигает воздух в области 3×6×3 рядом
    /// с блоками по их шансу IgniteOddsSunbathing и сжигает соседей по шансу BurnOdds; глина обжигается в терракоту,
    /// дёрн выгорает в землю, растение на дёрне сгорает огнём. Всё решает сервер, звук и частицы — клиент.
    /// Met: биты 0..4 — стороны (1 север, 2 запад, 4 юг, 8 восток, 16 верх), 6..9 — возраст.
    /// </summary>
    public class BlockFireMvk : BlockBase
    {
        /// <summary>
        /// Маска графических met (стороны)
        /// </summary>
        private const int _MaskPole = 0x1F;
        /// <summary>
        /// Маска met графики (биты 0..5), остальное — логика
        /// </summary>
        private const int _MaskMetG = 0x3F;

        /// <summary>
        /// Индекс семпла огня, -1 ещё не найден
        /// </summary>
        private int _sampleFire = -1;

        public BlockFireMvk(MaterialBase material) : base(material)
        {
            AxisAlignedBB[][] axes = new AxisAlignedBB[][]
            {
                new AxisAlignedBB[] { new AxisAlignedBB(0, 0, 0, 16, 4, 16) },
                new AxisAlignedBB[] { new AxisAlignedBB(0, 0, 0, 2, 16, 16) },
                new AxisAlignedBB[] { new AxisAlignedBB(0, 0, 14, 16, 16, 16) },
                new AxisAlignedBB[] { new AxisAlignedBB(14, 0, 0, 16, 16, 16) },
                new AxisAlignedBB[] { new AxisAlignedBB(0, 0, 0, 16, 16, 2) },
                new AxisAlignedBB[] { new AxisAlignedBB(0, 14, 0, 16, 16, 16) }
            };

            _fullCube = new AxisAlignedBB[32][];
            List<AxisAlignedBB> cache = new List<AxisAlignedBB>();
            _fullCube[0] = axes[0];
            for (int i = 1; i < 32; i++)
            {
                cache.Clear();
                if ((i & 1) != 0) cache.AddRange(axes[2]); // North
                if ((i & 2) != 0) cache.AddRange(axes[3]); // West
                if ((i & 4) != 0) cache.AddRange(axes[4]); // South
                if ((i & 8) != 0) cache.AddRange(axes[1]); // East
                if ((i & 16) != 0) cache.AddRange(axes[5]); // Up
                _fullCube[i] = cache.ToArray();
            }
            _InitFullCubeDivide16();
        }

        #region Форма

        /// <summary>
        /// Массив сторон прямоугольных форм для рендера
        /// </summary>
        public override QuadSide[] GetQuads(int met, int xb, int zb) => _quads[met & _MaskPole];

        /// <summary>
        /// Локальные рамки коллизии для метаданных
        /// </summary>
        public override AxisAlignedBB[] _GetCollisionBoxesLocal(int met) => _fullCube[met & _MaskPole];

        /// <summary>
        /// Локальные линии рамки для метаданных
        /// </summary>
        public override Vector3[] _GetOutlineLocal(int met) => _hitbox[met & _MaskPole];

        /// <summary>
        /// Модель: шесть вариантов json (низ, четыре стороны, верх) собираются в 32 по битам сторон
        /// </summary>
        protected override void _ShapeDefinition(JsonCompound state, JsonCompound shapes)
        {
            base._ShapeDefinition(state, shapes);

            ForceDrawFace = true;
            int n = _MaskMetG + 1;
            _cullFaces = new bool[n][];
            _maskCullFaces = new ulong[n][][];
            _forceDrawFaces = new bool[n][];
            _forceDrawNotExtremeFaces = new bool[n][];
            for (int j = 0; j < n; j++)
            {
                _cullFaces[j] = new bool[6];
                _maskCullFaces[j] = new ulong[6][];
                for (int i = 0; i < 6; i++) _maskCullFaces[j][i] = new ulong[4];
                _forceDrawFaces[j] = new bool[6];
                _forceDrawNotExtremeFaces[j] = new bool[6];
            }

            QuadSide[][] quads = new QuadSide[32][];
            List<QuadSide> cache = new List<QuadSide>();
            quads[0] = _quads[0];
            for (int i = 1; i < 32; i++)
            {
                cache.Clear();
                if ((i & 1) != 0) cache.AddRange(_quads[2]); // North
                if ((i & 2) != 0) cache.AddRange(_quads[3]); // West
                if ((i & 4) != 0) cache.AddRange(_quads[4]); // South
                if ((i & 8) != 0) cache.AddRange(_quads[1]); // East
                if ((i & 16) != 0) cache.AddRange(_quads[5]); // Up
                quads[i] = cache.ToArray();
            }
            _quads = quads;
        }

        #endregion

        #region Установка

        /// <summary>
        /// Действие блока после его установки: тик через 2,5–3 с, звук и частицы
        /// </summary>
        public override void OnBlockAdded(WorldServer world, ChunkServer chunk, BlockPos blockPos, BlockState state)
        {
            world.SetBlockTick(blockPos, (uint)(world.Rnd.Next(10) + 50));
            _FxSound(world, blockPos);
            _FxParticles(world, blockPos, state, 4);
        }

        /// <summary>
        /// Может ли огонь быть тут: твёрдый или горючий блок снизу, или горючие стены
        /// </summary>
        public override bool CanBlockStay(WorldBase world, ChunkBase chunk, BlockPos blockPos, int met = 0)
        {
            BlockPos down = blockPos.OffsetDown();
            return _SolidTop(world, down) || _CanBurn(world, down) || _SideCombustibility(world, blockPos) != 0;
        }

        /// <summary>
        /// Смена соседнего блока: обновить стороны или погаснуть
        /// </summary>
        public override void NeighborBlockChange(WorldServer world, ChunkServer chunk, BlockPos blockPos, BlockState blockState)
        {
            base.NeighborBlockChange(world, chunk, blockPos, blockState);
            if (CanBlockStay(world, chunk, blockPos))
            {
                int met = MetUpdate(world, blockPos, blockState.Met);
                if (met != blockState.Met) world.SetBlockStateMet(blockPos, met);
            }
            else
            {
                world.SetBlockToAir(blockPos);
            }
        }

        /// <summary>
        /// Met при установке: стороны по горючим соседям
        /// </summary>
        public override BlockState OnBlockPlaced(WorldBase world, BlockPos blockPos, BlockState blockState,
            Pole side, Vector3 facing, float playerYaw)
            => blockState.NewMet(MetUpdate(world, blockPos, 0));

        /// <summary>
        /// Met огня в клетке: на опоре снизу без сторон, иначе стороны горючих соседей (логика met сохраняется)
        /// </summary>
        public int MetUpdate(WorldBase world, BlockPos blockPos, int met)
        {
            BlockPos down = blockPos.OffsetDown();
            met &= ~_MaskMetG;
            if (_SolidTop(world, down) || _CanBurn(world, down)) return met;
            return met | _SideCombustibility(world, blockPos);
        }

        /// <summary>
        /// Поставить огонь в клетку воздуха, если он там держится (сервер); true — поставлен
        /// </summary>
        public bool Ignite(WorldServer world, BlockPos blockPos)
        {
            if (!world.GetBlockState(blockPos).IsAir() || !CanBlockStay(world, null!, blockPos)) return false;
            return world.SetBlockState(blockPos, new BlockState(IndexBlock).NewMet(MetUpdate(world, blockPos, 0)),
                BlockFlag.cNotify);
        }

        /// <summary>
        /// Блок имеет твёрдую непрозрачную поверхность
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool _SolidTop(WorldBase world, BlockPos blockPos)
        {
            BlockBase block = world.GetBlockState(blockPos).GetBlock();
            return block.IsNotTransparent && block.FullBlock;
        }

        /// <summary>
        /// Блок, который может гореть
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool _CanBurn(WorldBase world, BlockPos blockPos)
            => world.GetBlockState(blockPos).GetBlock().Combustibility;

        /// <summary>
        /// Биты сторон с горючими соседями
        /// </summary>
        private static int _SideCombustibility(WorldBase world, BlockPos blockPos)
        {
            int pole = 0;
            if (_CanBurn(world, blockPos.OffsetSouth())) pole |= 1;
            if (_CanBurn(world, blockPos.OffsetEast())) pole |= 2;
            if (_CanBurn(world, blockPos.OffsetNorth())) pole |= 4;
            if (_CanBurn(world, blockPos.OffsetWest())) pole |= 8;
            if (_CanBurn(world, blockPos.OffsetUp())) pole |= 16;
            return pole;
        }

        #endregion

        #region Эффекты

        /// <summary>
        /// Случайный эффект частицы и звука на блоке, только клиент
        /// </summary>
        public override void RandomDisplayTick(WorldClient world, BlockPos blockPos, BlockState blockState)
        {
            if (world.Rnd.Next(24) == 0) _FxSound(world, blockPos);
            _FxParticles(world, blockPos, blockState, 4);
        }

        /// <summary>
        /// Обязательный эффект частицы и звука на блоке (вне зависимости от дистанции), только клиент
        /// </summary>
        public override void RequiredRandomDisplayTick(WorldClient world, BlockPos blockPos, BlockState blockState)
        {
            if (world.Rnd.Next(3) == 0)
            {
                if (world.Rnd.Next(24) == 0) _FxSound(world, blockPos);
                _FxParticles(world, blockPos, blockState, 2);
            }
        }

        private void _FxSound(WorldBase world, BlockPos blockPos)
        {
            if (_sampleFire < 0) _sampleFire = AudioIndexs.GetKey("Fire");
            world.PlaySoundDistance(_sampleFire, blockPos.ToVector3Center(),
                1f + world.Rnd.NextFloat(), world.Rnd.NextFloat() * .7f + .3f);
        }

        private static void _FxParticles(WorldBase world, BlockPos blockPos, BlockState blockState, int volume)
        {
            int pole = blockState.Met & _MaskPole;
            if (pole == 0)
            {
                // На земле
                world.SpawnParticle(EntitiesFXRegMvk.FlameSmokeId, 4 * volume,
                    blockPos.ToVector3Center(), new Vector3(1, 0, 1), 1, 0);
            }
            else
            {
                // Сверху шире
                float w = (pole & 16) != 0 ? 2 : 1;
                world.SpawnParticle(EntitiesFXRegMvk.FlameSmokeId, 2 * volume,
                    blockPos.ToVector3Center(), new Vector3(w, 0, w), 1, 0);
            }
        }

        #endregion

        #region Сервер

        /// <summary>
        /// Такт огня: сжечь соседей, поджечь воздух рядом, состариться
        /// </summary>
        public override void UpdateTick(WorldServer world, ChunkServer chunk, BlockPos blockPos, BlockState blockState, Rand random)
        {
            int age = (blockState.Met >> 6) & 0x3F;
            if (age >= 15)
            {
                world.SetBlockToAir(blockPos, BlockFlag.cNotify);
                return;
            }

            // Сгорели соседи
            _Burned(world, age, blockPos.OffsetUp(), random);
            _Burned(world, age, blockPos.OffsetDown(), random);
            _Burned(world, age, blockPos.OffsetSouth(), random);
            _Burned(world, age, blockPos.OffsetEast(), random);
            _Burned(world, age, blockPos.OffsetNorth(), random);
            _Burned(world, age, blockPos.OffsetWest(), random);
            // Соседи сгорели и огонь мог погаснуть без опоры
            if (world.GetBlockState(blockPos).Id != IndexBlock) return;

            // Поджечь воздух рядом (на 4 вверх, вниз на 1), по наибольшему шансу соседей клетки
            BlockPos pos;
            int ignite;
            for (int y = blockPos.Y - 1; y <= blockPos.Y + 4; y++)
            {
                for (int x = blockPos.X - 1; x <= blockPos.X + 1; x++)
                {
                    for (int z = blockPos.Z - 1; z <= blockPos.Z + 1; z++)
                    {
                        pos = new BlockPos(x, y, z);
                        if (!world.GetBlockState(pos).IsAir()) continue;
                        ignite = _IgniteOdds(world, pos);
                        if (ignite > 0 && (ignite >= 100 || random.Next(1000) < ignite))
                        {
                            age /= 2;
                            if (world.SetBlockState(pos, new BlockState(IndexBlock).NewMet(MetUpdate(world, pos, 0)),
                                BlockFlag.cNotify))
                            {
                                world.SetBlockTick(pos, (uint)(random.Next(10) + 30 - (ignite / 4)));
                            }
                        }
                    }
                }
            }

            // Жизнь огня
            age += random.Next(3);
            if (age > 15) age = 15;
            int met = (world.GetBlockState(blockPos).Met & ~(0x3F << 6)) | (age << 6);
            world.SetBlockStateMet(blockPos, met);
            world.SetBlockTick(blockPos, (uint)(random.Next(10) + 30));
        }

        /// <summary>
        /// Наибольший шанс поджечь клетку от соседей 0..100
        /// </summary>
        private static int _IgniteOdds(WorldServer world, BlockPos pos)
        {
            int odds = world.GetBlockState(pos.OffsetUp()).GetBlock().IgniteOddsSunbathing;
            int i = world.GetBlockState(pos.OffsetDown()).GetBlock().IgniteOddsSunbathing;
            if (i > odds) odds = i;
            i = world.GetBlockState(pos.OffsetSouth()).GetBlock().IgniteOddsSunbathing;
            if (i > odds) odds = i;
            i = world.GetBlockState(pos.OffsetEast()).GetBlock().IgniteOddsSunbathing;
            if (i > odds) odds = i;
            i = world.GetBlockState(pos.OffsetNorth()).GetBlock().IgniteOddsSunbathing;
            if (i > odds) odds = i;
            i = world.GetBlockState(pos.OffsetWest()).GetBlock().IgniteOddsSunbathing;
            if (i > odds) odds = i;
            return odds;
        }

        /// <summary>
        /// Сгорел ли сосед: глина в терракоту, дёрн в землю, горючий — в огонь
        /// </summary>
        /// <param name="age">возраст огня 0..14, чем больше, тем старше</param>
        private void _Burned(WorldServer world, int age, BlockPos blockPos, Rand random)
        {
            BlockBase block = world.GetBlockState(blockPos).GetBlock();
            int index = block.IndexBlock;
            if (index == BlocksRegMvk.Clay.IndexBlock)
            {
                // Глина обжигается в терракоту
                if (age > 10)
                {
                    world.SetBlockState(blockPos, new BlockState(BlocksRegMvk.Terracotta.IndexBlock), BlockFlag.cNotify);
                }
            }
            else if (index == BlocksRegMvk.Turf.IndexBlock || index == BlocksRegMvk.TurfLoam.IndexBlock)
            {
                // Растение на дёрне сгорает огнём
                BlockPos up = blockPos.OffsetUp();
                BlockBase blockUp = world.GetBlockState(up).GetBlock();
                if (blockUp.Material.IndexMaterial == (int)EnumMaterial.Plant)
                {
                    world.SetBlockToAir(up);
                    if (CanBlockStay(world, null!, up)
                        && world.SetBlockState(up, new BlockState(IndexBlock).NewMet(MetUpdate(world, up, 0)), BlockFlag.cParticle))
                    {
                        world.SetBlockTick(up, (uint)(world.Rnd.Next(10) + 30 - (blockUp.IgniteOddsSunbathing / 4)));
                    }
                }
                // Дёрн выгорает в землю
                if (age > 5)
                {
                    world.SetBlockState(blockPos, new BlockState(index == BlocksRegMvk.Turf.IndexBlock
                        ? BlocksRegMvk.Humus.IndexBlock : BlocksRegMvk.Loam.IndexBlock), BlockFlag.cNotify);
                }
            }
            else
            {
                int burn = block.BurnOdds;
                if (burn > 0 && (burn >= 100 || random.Next(1000) < burn))
                {
                    // Сгорел, на его месте огонь, если держится
                    world.SetBlockToAir(blockPos);
                    if (CanBlockStay(world, null!, blockPos)
                        && world.SetBlockState(blockPos, new BlockState(IndexBlock).NewMet(MetUpdate(world, blockPos, 0)),
                            BlockFlag.cNotify))
                    {
                        world.SetBlockTick(blockPos, (uint)(world.Rnd.Next(10) + 30 - (block.IgniteOddsSunbathing / 4)));
                    }
                }
            }
        }

        #endregion
    }
}
