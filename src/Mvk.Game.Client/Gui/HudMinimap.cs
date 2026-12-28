#nullable enable
using System;
using Mvk.Core.Maths;
using Mvk.Core.Util;
using Mvk.Engine.Games;
using Mvk.Engine.Navigator;
using Mvk.Engine.Renderer.Mesh;
using Mvk.Engine.World.Block;
using Mvk.Engine.World.Chunk;
using Mvk.Game.Client.Renderer;
using Mvk.Rendering;

namespace Mvk.Game.Client.Gui
{
    /// <summary>
    /// [ПОВЕДЕНИЕ] Миникарта навигатора (MinimapRender и ChunkRender.Map оригинала после dfbd814): справа вверху,
    /// пока навигатор в руке. Мировая текстура 256×256 блоков с повтором, по ячейке 16×16 на чанк.
    /// Отличия от оригинала: без своего шейдера (карта, значки и рамка — квадраты шейдера GUI), тайлы
    /// строятся в буфере процессора, а в видеокарту уходит одна загрузка на несколько тайлов (а не по одной
    /// на тайл); цвет блока без MapColor берётся из среднего цвета его верхней грани в атласе с цветом
    /// биома травы, а не фиолетовый; стекло не закрывает то, что под ним; заряд показан полоской внизу карты.
    /// </summary>
    public sealed class HudMinimap : IDisposable
    {
        /// <summary>Ячеек под чанки по одной оси</summary>
        private const int _slots = 16;
        private const int _slotMask = _slots - 1;
        /// <summary>Радиус карты в блоках</summary>
        private const float _radius = 112f;
        /// <summary>Тайлов, которые можно построить за кадр</summary>
        private const int _buildPerFrame = 24;
        /// <summary>Не чаще, чем раз в столько миллисекунд, грузить текстуру</summary>
        private const long _uploadPeriod = 200;
        /// <summary>Признак: блок на карте не виден</summary>
        private const int _invisible = -1;

        private readonly GameBase _game;
        private readonly RenderMvk _render;
        private readonly MeshGuiColor _meshMap;
        private readonly MeshGuiColor _meshIcons;
        /// <summary>Карта RGBA 256×256</summary>
        private readonly byte[] _pixels = new byte[256 * 256 * 4];
        private readonly ITexture _texture;
        /// <summary>Карта без связи: шум незагруженных чанков</summary>
        private readonly ITexture _textureNoConnect;
        /// <summary>Шум тайла незагруженного чанка, RGBA</summary>
        private readonly byte[] _tileEmpty = new byte[256 * 4];

        /// <summary>Какой чанк лежит в ячейке, его версия карты и версия северного соседа; 0 — пусто, 1 — шум, 2 — тайл</summary>
        private readonly ulong[] _slotChunk = new ulong[_slots * _slots];
        private readonly int[] _slotVersion = new int[_slots * _slots];
        private readonly int[] _slotNorth = new int[_slots * _slots];
        private readonly byte[] _slotState = new byte[_slots * _slots];

        /// <summary>Цвет блока на карте 0xRRGGBB по id, -1 — не виден</summary>
        private int[] _palette = Array.Empty<int>();
        /// <summary>Цвет биома для блока: 0 — нет, 1 — трава, 3 — вода</summary>
        private byte[] _paletteTint = Array.Empty<byte>();

        /// <summary>Высоты и цвета столбцов при построении тайла</summary>
        private readonly short[] _heights = new short[256];
        private readonly short[] _heightsNorth = new short[16];
        private readonly int[] _colors = new int[256];
        private readonly byte[] _depths = new byte[256];

        /// <summary>Вершины: карта, полоска заряда (4 квадрата); значки до 8 точек, стрелка, значок состояния, рамка</summary>
        private readonly float[] _bufferMap = new float[5 * 4 * MeshGuiColor.VertexSize];
        private readonly float[] _bufferIcons = new float[12 * 4 * MeshGuiColor.VertexSize];

        private bool _dirty;
        private long _uploadTime;

        public HudMinimap(GameBase game, RenderMvk render)
        {
            _game = game;
            _render = render;
            _meshMap = new MeshGuiColor(render);
            _meshIcons = new MeshGuiColor(render);
            Random rand = new Random(13);
            for (int i = 0; i < 256; i++)
            {
                double c = rand.NextDouble() * rand.NextDouble() * 128 + 64;
                byte v = rand.NextDouble() < .1 ? (byte)0 : (byte)c;
                _tileEmpty[i * 4] = _tileEmpty[i * 4 + 1] = _tileEmpty[i * 4 + 2] = v;
                _tileEmpty[i * 4 + 3] = 255;
            }
            for (int cz = 0; cz < _slots; cz++)
            {
                for (int cx = 0; cx < _slots; cx++) _PutTile(cx, cz, _tileEmpty);
            }
            IGraphicsDevice device = render.Context.Device;
            _texture = device.CreateTexture(TextureDescription.Texture2D(256, 256, SamplerState.PointRepeat));
            _texture.SetData(_pixels, PixelFormat.Rgba8);
            _textureNoConnect = device.CreateTexture(TextureDescription.Texture2D(256, 256, SamplerState.PointRepeat));
            _textureNoConnect.SetData(_pixels, PixelFormat.Rgba8);
        }

        #region Палитра

        /// <summary>
        /// Цвета блоков: MapColor из JSON, иначе средний цвет верхней грани в атласе, иначе цвет частиц
        /// </summary>
        private void _BuildPalette()
        {
            BlockBase[] blocks = Ce.Blocks.BlockObjects;
            _palette = new int[blocks.Length];
            _paletteTint = new byte[blocks.Length];
            for (int id = 0; id < blocks.Length; id++)
            {
                BlockBase block = blocks[id];
                if (block == null || block.IsAir || block.Material.Glass)
                {
                    _palette[id] = _invisible;
                    continue;
                }
                if (block.MapColor != 0)
                {
                    _palette[id] = block.MapColor;
                    continue;
                }
                int color = _AtlasColor(block, out byte tint);
                if (color == _invisible && block.ParticleColors != null && block.ParticleColors.Length > 0)
                {
                    Vector3 p = block.ParticleColors[0];
                    color = (int)(p.X * 255) << 16 | (int)(p.Y * 255) << 8 | (int)(p.Z * 255);
                    tint = 0;
                }
                _palette[id] = color;
                _paletteTint[id] = tint;
            }
        }

        /// <summary>
        /// Средний цвет непрозрачных пикселей верхней грани блока в атласе (атлас хранит B, G, R, A)
        /// </summary>
        private static int _AtlasColor(BlockBase block, out byte tint)
        {
            tint = 0;
            QuadSide[]? quads;
            try { quads = block.GetQuads(0, 0, 0); }
            catch (Exception) { return _invisible; }
            if (quads == null || quads.Length == 0) return _invisible;
            QuadSide quad = quads[0];
            for (int i = 0; i < quads.Length; i++)
            {
                if (quads[i] != null && quads[i].Side == (int)Pole.Up) { quad = quads[i]; break; }
            }
            if (quad == null) return _invisible;
            byte[] atlas = BlocksReg.BlockItemAtlas.Buffer;
            int size = BlocksReg.BlockItemAtlas.Size;
            if (atlas.Length < size * size * 4 || size == 0) return _invisible;
            float u1 = 1, v1 = 1, u2 = 0, v2 = 0;
            for (int i = 0; i < 4; i++)
            {
                u1 = MathF.Min(u1, quad.Vertex[i].U); u2 = MathF.Max(u2, quad.Vertex[i].U);
                v1 = MathF.Min(v1, quad.Vertex[i].V); v2 = MathF.Max(v2, quad.Vertex[i].V);
            }
            int x1 = Math.Clamp((int)(u1 * size), 0, size - 1), x2 = Math.Clamp((int)MathF.Ceiling(u2 * size), x1 + 1, size);
            int y1 = Math.Clamp((int)(v1 * size), 0, size - 1), y2 = Math.Clamp((int)MathF.Ceiling(v2 * size), y1 + 1, size);
            long r = 0, g = 0, b = 0, n = 0;
            for (int y = y1; y < y2; y++)
            {
                for (int x = x1; x < x2; x++)
                {
                    int i = (y * size + x) * 4;
                    if (atlas[i + 3] < 128) continue;
                    b += atlas[i]; g += atlas[i + 1]; r += atlas[i + 2]; n++;
                }
            }
            if (n == 0) return _invisible;
            if (quad.TypeColor == 1 || quad.TypeColor == 3) tint = quad.TypeColor;
            return (int)(r / n) << 16 | (int)(g / n) << 8 | (int)(b / n);
        }

        #endregion

        #region Тайлы

        /// <summary>
        /// Обновить тайлы вокруг игрока и заряд навигатора; false — навигатора в руке нет
        /// </summary>
        public bool Update()
        {
            NavigatorManager? navigator = _game.Player.Navigator;
            if (navigator == null) return false;
            navigator.CheckNavigator();
            if (!navigator.IsNavigatorInHand) return false;
            // Связь есть, пока над игроком хоть немного неба
            BlockState state = _game.World.GetBlockState(new BlockPos(_game.Player.PosX, _game.Player.PosY + 1.5f, _game.Player.PosZ));
            navigator.SetNoConnect(state.LightSky == 0);
            if (navigator.NoPower || navigator.NoConnect) return true;

            if (_palette.Length == 0) _BuildPalette();
            ChunkProviderClient provider = _game.World.ChunkPrClient;
            int bx = (int)MathF.Floor(_game.Player.PosX);
            int bz = (int)MathF.Floor(_game.Player.PosZ);
            int r = (int)_radius + 1;
            int cx0 = (bx - r) >> 4, cx1 = (bx + r) >> 4;
            int cz0 = (bz - r) >> 4, cz1 = (bz + r) >> 4;
            int built = 0;
            for (int cz = cz0; cz <= cz1 && built < _buildPerFrame; cz++)
            {
                for (int cx = cx0; cx <= cx1 && built < _buildPerFrame; cx++)
                {
                    int slot = (cx & _slotMask) | (cz & _slotMask) * _slots;
                    ulong key = Conv.ChunkXyToIndex(cx, cz);
                    ChunkClient? chunk = provider.GetChunkClient(cx, cz);
                    if (chunk == null || !chunk.IsChunkPresent)
                    {
                        if (_slotChunk[slot] == key && _slotState[slot] == 1) continue;
                        _PutTile(cx, cz, _tileEmpty);
                        _slotChunk[slot] = key;
                        _slotState[slot] = 1;
                        _dirty = true;
                        continue;
                    }
                    ChunkClient? north = provider.GetChunkClient(cx, cz - 1);
                    int northVersion = north != null && north.IsChunkPresent ? north.MapVersion : int.MinValue;
                    if (_slotChunk[slot] == key && _slotState[slot] == 2
                        && _slotVersion[slot] == chunk.MapVersion && _slotNorth[slot] == northVersion) continue;
                    _BuildTile(chunk, north != null && north.IsChunkPresent ? north : null);
                    _slotChunk[slot] = key;
                    _slotState[slot] = 2;
                    _slotVersion[slot] = chunk.MapVersion;
                    _slotNorth[slot] = northVersion;
                    _dirty = true;
                    built++;
                }
            }
            long now = Environment.TickCount64;
            if (_dirty && now - _uploadTime >= _uploadPeriod)
            {
                _texture.SetData(_pixels, PixelFormat.Rgba8);
                _uploadTime = now;
                _dirty = false;
            }
            return true;
        }

        /// <summary>
        /// Построить тайл чанка: верхний видимый блок столбца, затенение по перепаду высоты к северу, глубина жидкости
        /// </summary>
        private void _BuildTile(ChunkClient chunk, ChunkClient? north)
        {
            for (int i = 0; i < 256; i++)
            {
                _heights[i] = (short)_FindTop(chunk, i, out _colors[i], out _depths[i]);
            }
            for (int x = 0; x < 16; x++)
            {
                _heightsNorth[x] = north != null ? (short)_FindTop(north, 240 | x, out _, out _) : _heights[x];
            }
            int ox = (chunk.X & _slotMask) << 4, oz = (chunk.Y & _slotMask) << 4;
            for (int i = 0; i < 256; i++)
            {
                int p = (((oz + (i >> 4)) << 8) + ox + (i & 15)) * 4;
                int y = _heights[i];
                if (y < 0)
                {
                    _pixels[p] = _pixels[p + 1] = _pixels[p + 2] = 0;
                    _pixels[p + 3] = 255;
                    continue;
                }
                float shade;
                if (_depths[i] > 0)
                {
                    shade = 1f - Math.Min((int)_depths[i], 8) * .06f;
                }
                else
                {
                    int yNorth = (i >> 4) > 0 ? _heights[i - 16] : _heightsNorth[i & 15];
                    shade = y > yNorth ? 1f : (y < yNorth ? .71f : .86f);
                }
                int c = _colors[i];
                _pixels[p] = (byte)(((c >> 16) & 0xFF) * shade);
                _pixels[p + 1] = (byte)(((c >> 8) & 0xFF) * shade);
                _pixels[p + 2] = (byte)((c & 0xFF) * shade);
                _pixels[p + 3] = 255;
            }
        }

        /// <summary>
        /// Верхний видимый на карте блок столбца; цвет с оттенком биома; -1 — столбец пуст
        /// </summary>
        private int _FindTop(ChunkClient chunk, int zx, out int color, out byte depth)
        {
            int max = chunk.Settings.NumberBlocks - 1;
            int yh = Math.Min((int)chunk.Light.HeightMap[zx], max);
            for (int y = yh; y >= 0; y--)
            {
                BlockState state = chunk.GetBlockStateNotCheckLight(zx, y);
                BlockBase block = state.GetBlock();
                int c = state.Id < _palette.Length ? _palette[state.Id] : _invisible;
                if (c == _invisible && block.IsAddLiquid(state.Met))
                {
                    // Невидимый блок с жидкостью внутри: показать жидкость
                    block = block.GetAddLiquid(state.Met);
                    c = block.IndexBlock < _palette.Length ? _palette[block.IndexBlock] : _invisible;
                }
                if (c == _invisible) continue;
                byte tint = block.IndexBlock < _paletteTint.Length ? _paletteTint[block.IndexBlock] : (byte)0;
                if (tint != 0) c = _Tint(c, chunk, zx, tint);
                color = c;
                depth = 0;
                if (block.Liquid || block.Material.Liquid)
                {
                    depth = 1;
                    for (int yd = y - 1; yd >= 0 && depth < 12; yd--)
                    {
                        BlockState below = chunk.GetBlockStateNotCheckLight(zx, yd);
                        BlockBase b = below.GetBlock();
                        if (!b.Liquid && !b.Material.Liquid && !b.IsAddLiquid(below.Met)) break;
                        depth++;
                    }
                }
                return y;
            }
            color = 0;
            depth = 0;
            return -1;
        }

        /// <summary>
        /// Умножить цвет на цвет биома столбца
        /// </summary>
        private int _Tint(int c, ChunkClient chunk, int zx, byte tint)
        {
            byte biome = chunk.Biome[zx];
            Vector3 k = tint == 1 ? _game.ModClient.Colors.Grass(biome) : _game.ModClient.Colors.Water(biome);
            int r = Math.Min(255, (int)(((c >> 16) & 0xFF) * k.X));
            int g = Math.Min(255, (int)(((c >> 8) & 0xFF) * k.Y));
            int b = Math.Min(255, (int)((c & 0xFF) * k.Z));
            return r << 16 | g << 8 | b;
        }

        /// <summary>
        /// Положить тайл 16×16 RGBA в ячейку чанка
        /// </summary>
        private void _PutTile(int cx, int cz, byte[] tile)
        {
            int ox = (cx & _slotMask) << 4, oz = (cz & _slotMask) << 4;
            for (int z = 0; z < 16; z++)
            {
                Buffer.BlockCopy(tile, z * 64, _pixels, (((oz + z) << 8) + ox) * 4, 64);
            }
        }

        #endregion

        #region Рисование

        /// <summary>
        /// Нарисовать карту справа вверху. Вызывать после Update, вернувшего true
        /// </summary>
        public void Draw()
        {
            NavigatorManager navigator = _game.Player.Navigator!;
            int si = _game.View.Si;
            float size = 256 * si;
            float left = _game.View.Width - size, top = 0;
            // Окно карты без рамки: по 16 пикселей рамки с каждой стороны
            float inner = 224 * si;
            float ix = left + 16 * si, iy = top + 16 * si;
            float half = inner / 2f;
            float cx = ix + half, cy = iy + half;

            int n = 0;
            if (navigator.NoPower)
            {
                n = _Quad(_bufferMap, n, ix, iy, ix + inner, iy + inner, 0, 0, 0, 0, .2f, .2f, .2f, 1);
                _meshMap.Reload(_bufferMap, n);
                _render.ShaderBindGuiColor();
                _render.FontMain?.BindTexture();
                _meshMap.Draw();
            }
            else
            {
                float px = _game.Player.PosFrameX / 256f, pz = _game.Player.PosFrameZ / 256f;
                float d = _radius / 256f;
                n = _Quad(_bufferMap, n, ix, iy, ix + inner, iy + inner, px - d, pz - d, px + d, pz + d, 1, 1, 1, 1);
                _meshMap.Reload(_bufferMap, n);
                _render.ShaderBindGuiColor();
                _render.BindTexture(navigator.NoConnect ? _textureNoConnect : _texture);
                _meshMap.Draw();
                // Полоска заряда внизу карты
                n = 0;
                float y1 = iy + inner - 6 * si, y2 = iy + inner - 3 * si;
                float x1 = ix + 8 * si, x2 = ix + inner - 8 * si;
                float k = Math.Clamp(navigator.Power / (float)NavigatorManager.MaxPower, 0, 1);
                n = _Quad(_bufferMap, n, x1, y1, x2, y2, 0, 0, 0, 0, .1f, .1f, .1f, .8f);
                n = _Quad(_bufferMap, n, x1, y1, x1 + (x2 - x1) * k, y2, 0, 0, 0, 0,
                    k > .25f ? .3f : .9f, k > .25f ? .8f : .3f, .3f, .95f);
                _meshMap.Reload(_bufferMap, n);
                _render.FontMain?.BindTexture();
                _meshMap.Draw();
            }

            // Значки, стрелка и рамка из атласа Minimap.png 512×256
            n = 0;
            float icon = 8 * si;
            if (navigator.NoPower)
            {
                n = _Icon2(n, 0, cx, cy, 16 * si);
            }
            else if (navigator.NoConnect)
            {
                n = _Icon2(n, 1, cx, cy, 16 * si);
            }
            else
            {
                float posX = _game.Player.PosFrameX, posZ = _game.Player.PosFrameZ;
                for (int i = 0; i < navigator.Points.Length; i++)
                {
                    NavigatorPoint point = navigator.Points[i];
                    if (point.IsEmpty) continue;
                    float mx = (point.X + .5f - posX) / _radius;
                    float my = (point.Z + .5f - posZ) / -_radius;
                    float m = MathF.Max(MathF.Abs(mx), MathF.Abs(my));
                    if (m > .94f)
                    {
                        mx = mx / m * .94f;
                        my = my / m * .94f;
                    }
                    n = _Icon(n, (int)point.Type + 1, cx + mx * half, cy - my * half, icon, 0, 1);
                }
                float yaw = _game.Player.RotationFrameYaw;
                n = _Icon(n, 0, cx, cy, icon, MathF.Sin(yaw), MathF.Cos(yaw));
            }
            // Рамка: левая половина атласа на весь виджет
            n = _Quad(_bufferIcons, n, left, top, left + size, top + size, 0, 0, .5f, 1, 1, 1, 1, 1);
            _meshIcons.Reload(_bufferIcons, n);
            _render.BindTextureMinimap();
            _meshIcons.Draw();
        }

        /// <summary>
        /// Значок 16×16 из первой строки правой половины атласа, повёрнутый по направлению (fx, fy): y вверх
        /// </summary>
        private int _Icon(int n, int index, float x, float y, float half, float fx, float fy)
        {
            float u1 = .5f + index * .03125f, u2 = u1 + .03125f;
            // Углы значка в его осях (y вверх) переводятся в экран: m = lx * r + ly * f, r = (fy, -fx), экран y вниз
            n = _Vertex(_bufferIcons, n, x + (-half * fy + half * fx), y - (half * fx + half * fy), u1, 0);
            n = _Vertex(_bufferIcons, n, x + (-half * fy - half * fx), y - (half * fx - half * fy), u1, .0625f);
            n = _Vertex(_bufferIcons, n, x + (half * fy - half * fx), y - (-half * fx - half * fy), u2, .0625f);
            return _Vertex(_bufferIcons, n, x + (half * fy + half * fx), y - (-half * fx + half * fy), u2, 0);
        }

        /// <summary>
        /// Значок 32×32 второй строки правой половины атласа (нет заряда, нет связи)
        /// </summary>
        private int _Icon2(int n, int index, float x, float y, float half)
        {
            float u1 = .5f + index * .0625f;
            return _Quad(_bufferIcons, n, x - half, y - half, x + half, y + half, u1, .0625f, u1 + .0625f, .1875f, 1, 1, 1, 1);
        }

        private static int _Quad(float[] buffer, int n, float x1, float y1, float x2, float y2,
            float u1, float v1, float u2, float v2, float r, float g, float b, float a)
        {
            n = _Vertex(buffer, n, x1, y1, u1, v1, r, g, b, a);
            n = _Vertex(buffer, n, x1, y2, u1, v2, r, g, b, a);
            n = _Vertex(buffer, n, x2, y2, u2, v2, r, g, b, a);
            return _Vertex(buffer, n, x2, y1, u2, v1, r, g, b, a);
        }

        private static int _Vertex(float[] buffer, int n, float x, float y, float u, float v,
            float r = 1, float g = 1, float b = 1, float a = 1)
        {
            buffer[n] = x;
            buffer[n + 1] = y;
            buffer[n + 2] = u;
            buffer[n + 3] = v;
            buffer[n + 4] = r;
            buffer[n + 5] = g;
            buffer[n + 6] = b;
            buffer[n + 7] = a;
            return n + MeshGuiColor.VertexSize;
        }

        #endregion

        public void Dispose()
        {
            _meshMap.Dispose();
            _meshIcons.Dispose();
            _texture.Dispose();
            _textureNoConnect.Dispose();
        }
    }
}
