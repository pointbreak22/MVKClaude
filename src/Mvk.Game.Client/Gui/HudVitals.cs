#nullable enable
using System;
using Mvk.Engine.Games;
using Mvk.Engine.Renderer.Mesh;
using Mvk.Engine.Entity;
using Mvk.Engine.Entity.Player;

namespace Mvk.Game.Client.Gui
{
    /// <summary>
    /// [ПОВЕДЕНИЕ] Полоски здоровья (красная, слева) и выносливости (жёлто-зелёная, справа) над слотами HUD
    /// в выживании; в творческом и наблюдателе скрыты. Значения приходят с сервера (здоровье и выносливость
    /// в метаданных игрока), показ плавно догоняет их. Над выносливостью — голубая полоска воздуха, пока он не полон
    /// (под водой, Vge 2f3af2e). Вспышка урона (Vge 1e9e6fd) без постобработки: красная пелена на весь экран при
    /// потере здоровья, гаснет за секунду; при здоровье меньше 2 пелена пульсирует. Буферы вершин заведены заранее.
    /// </summary>
    public sealed class HudVitals : IDisposable
    {
        private readonly GameBase _game;
        private readonly MeshGuiColor _mesh;
        private readonly MeshGuiColor _meshFlash;
        /// <summary>
        /// 6 прямоугольников (фон и заливка трёх полосок) по 4 вершины
        /// </summary>
        private readonly float[] _buffer = new float[6 * 4 * MeshGuiColor.VertexSize];
        /// <summary>
        /// Прямоугольник вспышки урона на весь экран
        /// </summary>
        private readonly float[] _bufferFlash = new float[4 * MeshGuiColor.VertexSize];
        private float _health = -1;
        private float _stamina = -1;
        /// <summary>
        /// Последнее здоровье с сервера (для вспышки урона)
        /// </summary>
        private float _healthSeen = -1;
        /// <summary>
        /// Сила вспышки урона 1..0
        /// </summary>
        private float _flash;
        /// <summary>
        /// Время для пульса, мс
        /// </summary>
        private float _time;

        public HudVitals(GameBase game, MeshGuiColor mesh, MeshGuiColor meshFlash)
        {
            _game = game;
            _mesh = mesh;
            _meshFlash = meshFlash;
        }

        /// <summary>
        /// Собрать пелену вспышки урона; false — рисовать нечего.
        /// [ПОВЕДЕНИЕ] С постобработкой вспышка — красная виньетка (Vge 1e9e6fd): сила уходит в ViewState.DamageFlash,
        /// пелена HUD не рисуется (кадр мира уже записан, виньетка запаздывает на кадр)
        /// </summary>
        public bool BuildFlash(float deltaTime)
        {
            PlayerClientOwner player = _game.Player;
            float health = player.GetHealth();
            _game.View.DamageFlash = 0;
            if (player.CreativeMode || player.IsSpectator())
            {
                _healthSeen = health;
                _flash = 0;
                return false;
            }
            if (_healthSeen >= 0 && health < _healthSeen - .01f && health > 0) _flash = 1;
            _healthSeen = health;
            _time += deltaTime;
            _flash = Math.Max(0, _flash - deltaTime / 1000f);
            if (_game.View.PostProcessActive)
            {
                // Как DamageFlash автора: пульс затухающей вспышки, при здоровье меньше 2 — постоянный пульс
                float v = _flash * MathF.Abs(MathF.Cos(_time * .005f));
                if (health > 0 && health < 2) v = Math.Max(v, MathF.Abs(MathF.Cos(_time * .004f)));
                _game.View.DamageFlash = v;
                return false;
            }
            float alpha = _flash * .45f * MathF.Abs(MathF.Cos(_time * .005f));
            if (health > 0 && health < 2) alpha = Math.Max(alpha, .25f * MathF.Abs(MathF.Cos(_time * .004f)));
            if (alpha <= .005f) return false;
            _RectTo(_bufferFlash, 0, 0, 0, _game.View.Width, _game.View.Height, .8f, 0, 0, alpha);
            _meshFlash.Reload(_bufferFlash, _bufferFlash.Length);
            return true;
        }

        public void DrawFlash() => _meshFlash.Draw();

        /// <summary>
        /// Собрать сетку полосок; false — рисовать нечего
        /// </summary>
        public bool Build(float deltaTime)
        {
            PlayerClientOwner player = _game.Player;
            if (player.CreativeMode || player.IsSpectator()) return false;
            float max = Math.Max(1, player.GetHealthMax());
            float health = Math.Clamp(player.GetHealth() / max, 0, 1);
            float stamina = Math.Clamp(player.GetStamina() / PlayerBase.StaminaMax, 0, 1);
            // Плавное догоняние значения
            float k = Math.Clamp(deltaTime / 120f, 0, 1);
            _health = _health < 0 ? health : _health + (health - _health) * k;
            _stamina = _stamina < 0 ? stamina : _stamina + (stamina - _stamina) * k;

            int si = _game.View.Si;
            int wc = _game.View.Width / 2;
            int y2 = _game.View.Height - 60 * si;
            int y1 = y2 - 5 * si;
            int left = wc - 216 * si, right = wc + 216 * si;
            int count = 0;
            count = _Rect(count, left, y1, wc - 4 * si, y2, .1f, .1f, .1f, .6f);
            count = _Rect(count, left, y1, left + (int)((wc - 4 * si - left) * _health), y2, .85f, .12f, .1f, .95f);
            count = _Rect(count, wc + 4 * si, y1, right, y2, .1f, .1f, .1f, .6f);
            count = _Rect(count, wc + 4 * si, y1, wc + 4 * si + (int)((right - wc - 4 * si) * _stamina), y2, .7f, .85f, .2f, .95f);
            // Воздух: над выносливостью, пока не полон
            int air = player.GetAir();
            if (air < DamageBase.AirDefault)
            {
                float a = Math.Clamp(air / (float)DamageBase.AirDefault, 0, 1);
                int ay2 = y1 - 2 * si, ay1 = ay2 - 4 * si;
                count = _Rect(count, wc + 4 * si, ay1, right, ay2, .1f, .1f, .1f, .6f);
                count = _Rect(count, wc + 4 * si, ay1, wc + 4 * si + (int)((right - wc - 4 * si) * a), ay2, .3f, .65f, 1f, .95f);
            }
            _mesh.Reload(_buffer, count);
            return true;
        }

        private int _Rect(int n, int x1, int y1, int x2, int y2, float r, float g, float b, float a)
            => _RectTo(_buffer, n, x1, y1, x2, y2, r, g, b, a);

        private static int _RectTo(float[] buffer, int n, int x1, int y1, int x2, int y2, float r, float g, float b, float a)
        {
            n = _Vertex(buffer, n, x1, y1, r, g, b, a);
            n = _Vertex(buffer, n, x1, y2, r, g, b, a);
            n = _Vertex(buffer, n, x2, y2, r, g, b, a);
            return _Vertex(buffer, n, x2, y1, r, g, b, a);
        }

        private static int _Vertex(float[] buffer, int n, float x, float y, float r, float g, float b, float a)
        {
            buffer[n] = x;
            buffer[n + 1] = y;
            buffer[n + 2] = 0;
            buffer[n + 3] = 0;
            buffer[n + 4] = r;
            buffer[n + 5] = g;
            buffer[n + 6] = b;
            buffer[n + 7] = a;
            return n + MeshGuiColor.VertexSize;
        }

        public void Draw() => _mesh.Draw();

        public void Dispose()
        {
            _mesh.Dispose();
            _meshFlash.Dispose();
        }
    }
}
