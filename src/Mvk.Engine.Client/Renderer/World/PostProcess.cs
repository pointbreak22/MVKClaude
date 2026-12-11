#nullable enable
using System;
using Mvk.Engine.Util;
using Mvk.Rendering;

namespace Mvk.Engine.Renderer.World
{
    /// <summary>
    /// [ПОВЕДЕНИЕ] Постобработка из оригинала Vge (07e8e30, 1e9e6fd, 2a1e5ea): мир рисуется в цель рендера
    /// (цвет и глубина размером с окно), затем один полноэкранный треугольник выводит его в окно с эффектами:
    /// под водой колыхание и туман цвета воды по глубине, красная виньетка от урона и при малом здоровье.
    /// Работает через RHI, одинаково для OpenGL и Vulkan. Выключается опцией PostProcess.
    /// </summary>
    public sealed class PostProcess : IDisposable
    {
        /// <summary>Ближняя плоскость проекции мира (PlayerClientOwner)</summary>
        public const float Near = .01f;
        /// <summary>Дальняя плоскость проекции мира</summary>
        public const float Far = 1450f;

        private readonly IGraphicsDevice _device;
        private readonly IShader _shader;
        private readonly IPipeline _pipeline;
        private readonly UniformHandle _uNearFar, _uTime, _uUnderwater, _uUnderwaterColor, _uVignette, _uVignetteColor;

        private ITexture? _color;
        private ITexture? _depth;
        private IRenderTarget? _target;
        private int _width;
        private int _height;
        /// <summary>Цель рендера не создалась: рисуем сразу в окно</summary>
        private bool _failed;

        public PostProcess(IGraphicsDevice device)
        {
            _device = device;
            _shader = device.CreateShader(new ShaderDescription("PostProcess",
                FileAssets.ReadStringToShader("PostProcess.vsh"), FileAssets.ReadStringToShader("PostProcess.fsh"),
                Array.Empty<string>(), new[] { "u_color", "u_depth" }));
            _uNearFar = _shader.GetUniform("u_near_far");
            _uTime = _shader.GetUniform("u_time");
            _uUnderwater = _shader.GetUniform("u_underwater");
            _uUnderwaterColor = _shader.GetUniform("u_underwater_color");
            _uVignette = _shader.GetUniform("u_vignette");
            _uVignetteColor = _shader.GetUniform("u_vignette_color");
            // Полноэкранный треугольник без вершинного буфера: без глубины, смешивания и отсечения граней
            _pipeline = device.CreatePipeline(new PipelineDescription(_shader) { Raster = RasterState.NoDepth });
        }

        /// <summary>
        /// Начать сцену: цель рендера под размер окна (пересоздаётся при смене размера), очистка цветом тумана.
        /// false — постобработка недоступна, сцена рисуется сразу в окно.
        /// </summary>
        public bool BeginScene(CommandList commands, int width, int height, float r, float g, float b)
        {
            if (width <= 0 || height <= 0 || _failed) return false;
            if (_target == null || width != _width || height != _height)
            {
                _DeleteTarget();
                try
                {
                    _color = _device.CreateTexture(TextureDescription.RenderColor(width, height,
                        new SamplerState(TextureFilter.Linear, TextureFilter.Linear, MipFilter.None, TextureWrap.ClampToEdge)));
                    _depth = _device.CreateTexture(TextureDescription.Depth(width, height, SamplerState.PointClamp));
                    _target = _device.CreateRenderTarget(_color, _depth);
                }
                catch (Exception ex)
                {
                    // Не роняем игру: без постобработки мир рисуется сразу в окно
                    Console.WriteLine("PostProcess: цель рендера не создана: " + ex.Message);
                    _DeleteTarget();
                    _failed = true;
                    return false;
                }
                _width = width;
                _height = height;
            }
            commands.SetRenderTarget(_target);
            commands.SetViewport(0, 0, width, height);
            commands.Clear(r, g, b, 1f);
            return true;
        }

        /// <summary>
        /// Закончить сцену: вернуться в окно и вывести кадр с эффектами
        /// </summary>
        /// <param name="time">время в тактах, для колыхания</param>
        /// <param name="underwater">глаза камеры в жидкости</param>
        /// <param name="damageFlash">сила вспышки урона 0..1</param>
        public void EndScene(CommandList commands, float time, bool underwater, float damageFlash)
        {
            commands.SetRenderTarget(null);
            commands.SetViewport(0, 0, _width, _height);
            commands.SetPipeline(_pipeline);
            commands.SetTexture(0, _color!);
            commands.SetTexture(1, _depth!);
            commands.SetUniform(_uNearFar, Near, Far);
            commands.SetUniform(_uTime, time);
            commands.SetUniform(_uUnderwater, underwater ? 1 : 0);
            commands.SetUniform(_uUnderwaterColor, .1f, .3f, .55f);
            commands.SetUniform(_uVignette, damageFlash * 1.2f);
            commands.SetUniform(_uVignetteColor, .6f, 0f, 0f);
            commands.Draw(3);
        }

        private void _DeleteTarget()
        {
            _target?.Dispose();
            _target = null;
            _color?.Dispose();
            _color = null;
            _depth?.Dispose();
            _depth = null;
            _width = _height = 0;
        }

        public void Dispose()
        {
            _DeleteTarget();
            _pipeline.Dispose();
            _shader.Dispose();
        }
    }
}
