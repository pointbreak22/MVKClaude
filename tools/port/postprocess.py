"""[ПОВЕДЕНИЕ] Постобработка из оригинала Vge (07e8e30, 1e9e6fd, 2a1e5ea; пункт 4 переноса), часть движка:
- опция Options.PostProcess (по умолчанию включена, ключ PostProcess в options.txt);
- PlayerClientOwner.InEyeWater: глаза камеры в жидкости (считается вместе с матрицей камеры, как у автора)."""
from portlib import load, save, rep

rel = r"Util\Options.cs"
t = load(rel)
t = rep(t, """        public static bool Shadow = true;""", """        public static bool Shadow = true;
        /// <summary>
        /// [ПОВЕДЕНИЕ] Графика, постобработка: эффекты под водой и при уроне (Vge 07e8e30)
        /// </summary>
        public static bool PostProcess = true;""", rel, 1)
save(rel, t)

rel = r"Util\OptionsFile.cs"
t = load(rel)
t = rep(t, """                case "Shadow": Options.Shadow = value == "1"; return true;""",
        """                case "Shadow": Options.Shadow = value == "1"; return true;
                case "PostProcess": Options.PostProcess = value == "1"; return true;""", rel, 1)
save(rel, t)

rel = r"Entity\Player\PlayerClientOwner.cs"
t = load(rel)
t = rep(t, """        private void _UpdateMatrixCamera()
        {""", """        /// <summary>
        /// [ПОВЕДЕНИЕ] Глаза камеры в жидкости (для постобработки под водой, Vge 07e8e30)
        /// </summary>
        public bool InEyeWater { get; private set; }

        private void _UpdateMatrixCamera()
        {""", rel, 1)
t = rep(t, """                matrix.ConvArray(_game.View.MatrixViewEye);
            }
""", """                matrix.ConvArray(_game.View.MatrixViewEye);
            }

            if (_game.World != null)
            {
                BlockPos blockPos = new BlockPos(PosX + pos.X, PosY + pos.Y, PosZ + pos.Z);
                BlockState blockState = _game.World.GetBlockState(blockPos);
                InEyeWater = blockState.GetBlock().IsLiquidEye(blockState, PosY + pos.Y, blockPos, _game.World);
            }
""", rel, 1)
save(rel, t)
print("postprocess ok")
