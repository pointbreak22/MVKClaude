#nullable enable
using System.Runtime.CompilerServices;
using Mvk.Core.Maths;

namespace Mvk.Engine.Entity.Attributes
{
    /// <summary>
    /// Прокачка одного атрибута (перенос AttributeProgress Vge после dfbd814): копим очки, уровень 0..100 дробный.
    /// 5 вех по 20 уровней, внутри вехи цена уровня постоянная = 400 · speed · k² (k — номер вехи 1..5).
    /// При speed 2.5: 1 000 за уровень до 20, 4 000 до 40, 9 000 до 60, 16 000 до 80, 25 000 до 100
    /// (всего 1 100 000). Хранится только Total, уровень всегда вычисляется из него.
    /// </summary>
    public sealed class AttributeProgress
    {
        /// <summary>
        /// Наибольший уровень
        /// </summary>
        public const int MaxLevel = 100;
        /// <summary>
        /// Уровней в одной вехе
        /// </summary>
        private const int _stageLevels = 20;

        /// <summary>
        /// Опыт для наибольшего уровня
        /// </summary>
        public readonly int MaxTotal;

        /// <summary>
        /// Накопленный опыт — единственное, что сохраняется и передаётся по сети
        /// </summary>
        public int Total { get; private set; }
        /// <summary>
        /// Уровень с дробной частью 0..100. Пересчитывается при изменении, чтение бесплатное
        /// </summary>
        public float Level { get; private set; }
        /// <summary>
        /// Целый уровень 0..100
        /// </summary>
        public int LevelInt => (int)Level;
        /// <summary>
        /// Шаг уровня по 10 (0..10): от него считаются усиления
        /// </summary>
        public int Step => LevelInt / 10;
        /// <summary>
        /// Номер вехи 0..5: сколько полных вех по 20 уровней пройдено
        /// </summary>
        public int Stage => LevelInt / _stageLevels;
        /// <summary>
        /// Достигнут ли максимум
        /// </summary>
        public bool IsMax => Total >= MaxTotal;

        /// <summary>
        /// Опыт на начало каждой вехи
        /// </summary>
        private readonly int[] _stageStart = new int[5];
        /// <summary>
        /// Цена одного уровня внутри вехи
        /// </summary>
        private readonly int[] _stageCost = new int[5];

        public AttributeProgress(float speed)
        {
            int total = 0;
            for (int i = 0; i < 5; i++)
            {
                int k = i + 1;
                _stageStart[i] = total;
                _stageCost[i] = Mth.Round(400f * speed * k * k);
                total += _stageLevels * _stageCost[i];
            }
            MaxTotal = total;
        }

        #region Изменение

        /// <summary>
        /// Добавить опыт; что сменилось (уровень, веха каждые 5 уровней)
        /// </summary>
        public ResultAtProgress Add(int points)
        {
            if (points <= 0 || Total >= MaxTotal) return ResultAtProgress.None;

            int levelOld = LevelInt;
            // Без переполнения int при больших наградах
            Total = points >= MaxTotal - Total ? MaxTotal : Total + points;
            Level = _LevelForTotal(Total);

            int levelNew = LevelInt;
            if (Crossed(levelOld, levelNew, 5)) return ResultAtProgress.Stage;
            if (levelNew != levelOld) return ResultAtProgress.Level;
            return ResultAtProgress.None;
        }

        /// <summary>
        /// Задать опыт напрямую (загрузка сохранения, пакет с сервера)
        /// </summary>
        public void SetTotal(int total)
        {
            Total = Mth.Min(Mth.Max(total, 0), MaxTotal);
            Level = _LevelForTotal(Total);
        }

        /// <summary>
        /// Задать уровень напрямую (команда, отладка)
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetLevel(float level) => SetTotal(_TotalForLevel(level));

        #endregion

        #region Отображение

        /// <summary>
        /// Заполнение до следующего целого уровня 0..1.
        /// Внутри вехи цена уровня постоянная, поэтому это просто дробная часть Level
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float Progress() => IsMax ? 1f : Level - LevelInt;

        /// <summary>
        /// Опыт текущего уровня: сколько набрано и сколько нужно до следующего
        /// </summary>
        public void LevelPoints(out int done, out int need)
        {
            if (IsMax)
            {
                done = need = 0;
                return;
            }
            int level = LevelInt;
            int from = _TotalForLevel(level);
            need = _TotalForLevel(level + 1) - from;
            done = Total - from;
        }

        #endregion

        #region Формулы

        /// <summary>
        /// Был ли переход кратно заданному шагу
        /// </summary>
        public static bool Crossed(int levelOld, int levelNew, int step)
            => levelNew / step != levelOld / step;

        /// <summary>
        /// Сколько всего опыта нужно для уровня 0..100 (можно дробного)
        /// </summary>
        private int _TotalForLevel(float level)
        {
            if (level >= MaxLevel) return MaxTotal;
            if (level <= 0f) return 0;
            int k = (int)(level / _stageLevels);
            return _stageStart[k] + (int)((level - k * _stageLevels) * _stageCost[k]);
        }

        /// <summary>
        /// Уровень 0..100 (дробный) по накопленному опыту
        /// </summary>
        private float _LevelForTotal(int total)
        {
            if (total >= MaxTotal) return MaxLevel;
            if (total <= 0) return 0f;
            int k = _stageStart.Length - 1;
            while (total < _stageStart[k]) k--;
            return k * _stageLevels + (total - _stageStart[k]) / (float)_stageCost[k];
        }

        #endregion

        public override string ToString() => Level.ToString("0.00") + " (" + Total + ")";
    }

    /// <summary>
    /// Что сменилось при добавлении опыта
    /// </summary>
    public enum ResultAtProgress
    {
        /// <summary>
        /// Нет значимого события
        /// </summary>
        None,
        /// <summary>
        /// Сменился уровень
        /// </summary>
        Level,
        /// <summary>
        /// Сменилась веха (каждые 5 уровней)
        /// </summary>
        Stage
    }
}
