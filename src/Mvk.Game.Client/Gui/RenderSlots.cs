// Перенос из Mvk2 (original/src/Mvk2/Gui) без изменения логики; код оригинала без аннотаций nullable
#nullable disable
using Mvk.Game.Client.Renderer;
using System;
using Mvk.Engine.Item;
using Mvk.Engine.Realms;
using Mvk.Engine.Renderer;
using Mvk.Engine.Renderer.Font;
using Mvk.Engine.Renderer.Mesh;
using Mvk.Core.Util;
using Mvk.Engine.Util;

namespace Mvk.Game.Client.Gui
{
    /// <summary>
    /// Рендер слотов
    /// </summary>
    public class RenderSlots : IDisposable
    {
        private readonly RenderMvk _renderMvk;

        /// <summary>
        /// Сетка текста
        /// </summary>
        private readonly MeshGuiColor _meshTxt;
        /// <summary>
        /// Сетка уровня урона
        /// </summary>
        private readonly MeshGuiColor _meshDamage;
        /// <summary>
        /// Сетка доп данных
        /// </summary>
        private readonly MeshGuiColor _meshMet;
        /// <summary>
        /// Объект шрифта
        /// </summary>
        private readonly FontBase _font;
        /// <summary>
        /// Список буфера для построения сеток урона
        /// </summary>
        private static readonly ListFlout _listBufferDamage = new ListFlout();
        /// <summary>
        /// Список буфера для построения сеток метданных
        /// </summary>
        private static readonly ListFlout _listBufferMet = new ListFlout();

        /// <summary>
        /// Имеется ли текст
        /// </summary>
        private bool _isText;
        /// <summary>
        /// Имеется ли урон в предметах
        /// </summary>
        private bool _isDamage;
        /// <summary>
        /// Имеется ли доп предмета
        /// </summary>
        private bool _isMet;

        public RenderSlots(RenderMvk renderMvk)
        {
            _renderMvk = renderMvk;
            _font = _renderMvk.FontMain;
            _meshTxt = new MeshGuiColor(_renderMvk.GetOpenGL());
            _meshDamage = new MeshGuiColor(_renderMvk.GetOpenGL());
            _meshMet = new MeshGuiColor(_renderMvk.GetOpenGL());
        }

        /// <summary>
        /// Перед слотом: у каждого слота своя сетка, в отличие от общей сетки HUD. Буферы полоски износа и меты
        /// чистятся тоже, иначе при перерисовке слота старые полоски копились (исправление из оригинала, 86b97442)
        /// </summary>
        public void Clear()
        {
            _isDamage = false;
            _isMet = false;
            _isText = false;
            _listBufferDamage.Clear();
            _listBufferMet.Clear();
        }

        /// <summary>
        /// Перед рендером для текста
        /// </summary>
        public void BeforeRenderText()
        {
            // Чистим буфер
            _font.Clear(true, true);
            _font.SetColorShadow(Gi.ColorTextBlack);
            // Указываем опции
            _font.SetFontFX(EnumFontFX.Outline);
            _isText = false;
        }

        /// <summary>
        /// Перед рендером
        /// </summary>
        public void BeforeRender()
        {
            BeforeRenderText();
            _isDamage = false;
            _listBufferDamage.Clear();
            _isMet = false;
            _listBufferMet.Clear();
        }

        /// <summary>
        /// После рендера
        /// </summary>
        public void AfterRender()
        {
            if (_isText)
            {
                // Имеется Outline значит рендерим FX
                _font.RenderFX();
                // Вносим сетку
                _font.Reload(_meshTxt);
            }
            if (_isDamage)
            {
                _meshDamage.Reload(_listBufferDamage.GetBufferAll(), _listBufferDamage.Count);
            }
            if (_isMet)
            {
                _meshMet.Reload(_listBufferMet.GetBufferAll(), _listBufferMet.Count);
            }
        }

        /// <summary>
        /// Рендер текста без смещения и без проверки. Для Slot
        /// </summary>
        public void TextRender(ItemStack itemStack)
        {
            // Готовим рендер текста
            _font.RenderString(3 * _renderMvk.View.Si, 3 * _renderMvk.View.Si, ChatStyle.Bolb + itemStack.Amount.ToString());
            _isText = true;
        }

        /// <summary>
        /// Рендер текста со смещением и с проверкой, что он есть. Для Hud
        /// </summary>
        public void TextRenderCheck(ItemStack itemStack, int x, int y)
        {
            if (itemStack.Amount != 1)
            {
                // Готовим рендер текста
                _font.RenderString((x + 3) * _renderMvk.View.Si, (y + 3) * _renderMvk.View.Si, ChatStyle.Bolb + itemStack.Amount.ToString());
                _isText = true;
            }
        }

        public void DamageRender(ItemStack itemStack, int x, int y)
        {
            if (itemStack.Item.MaxDamage != 0 
                && itemStack.ItemDamaged != 0)
            {
                // Ренедер урона
                int line = itemStack.ItemDamaged * 30 / itemStack.Item.MaxDamage;
                //int line = itemStack.Amount * 30 / itemStack.Item.MaxStackSize;
                if (line > 30) line = 30;

                _listBufferDamage.AddRange(RenderFigure.Rectangle(
                    (x + 2) * _renderMvk.View.Si, (y + 30) * _renderMvk.View.Si, (x + 34) * _renderMvk.View.Si, (y + 34) * _renderMvk.View.Si, .16f, .16f, .16f));

                _listBufferDamage.AddRange(RenderFigure.Rectangle(
                    (x + 3) * _renderMvk.View.Si, (y + 31) * _renderMvk.View.Si, (x + 33 - line) * _renderMvk.View.Si, (y + 33) * _renderMvk.View.Si,
                    line < 15 ? line / 15f : 1,
                    line > 15 ? (30 - line) / 15f : 1,
                    .16f));

                _isDamage = true;
            }
        }

        public void MetRender(ItemStack itemStack, int x, int y)
        {
            if (itemStack.Met != 0)
            {
                float[] buffers = itemStack.Item.RenderBufferMetGui(itemStack.Met, x + 2, y + 2, _renderMvk.View.Si);
                if (buffers.Length > 0)
                {
                    _listBufferMet.AddRange(buffers);
                    _isMet = true;
                }
            }
        }

        /// <summary>
        /// Метод для прорисовки кадра
        /// </summary>
        public void Draw(int x, int y)
        {
            if (_isText || _isDamage || _isMet)
            {
                // Рисуем текст
                _renderMvk.ShaderBindGuiColor(x, y);
                if (_isText || _isDamage)
                {
                    _font.BindTexture();
                    if (_isDamage) _meshDamage.Draw();
                    if (_isText) _meshTxt.Draw();
                }
                if (_isMet)
                {
                    _renderMvk.BindTextureItemMet();
                    _meshMet.Draw();
                }
            }
        }

        public void Dispose()
        {
            _meshTxt?.Dispose();
            _meshDamage?.Dispose();
            _meshMet?.Dispose();
        }
    }
}
