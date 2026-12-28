#nullable enable
namespace Mvk.Engine.Navigator
{
    /// <summary>
    /// [ПОВЕДЕНИЕ] Точка навигатора (перенос NavigatorPoint Vge после dfbd814)
    /// </summary>
    public sealed class NavigatorPoint
    {
        public int X { get; private set; }
        public int Z { get; private set; }
        public readonly NavigatorType Type;
        public readonly byte TypeIndex;
        public string Name { get; private set; } = "";
        public bool IsEmpty { get; private set; } = true;

        public NavigatorPoint(int typeIndex)
        {
            Type = (NavigatorType)typeIndex;
            TypeIndex = (byte)typeIndex;
        }

        public void Remove() => IsEmpty = true;

        public void SetPoint(int x, int z, string name = "")
        {
            X = x;
            Z = z;
            Name = name;
            IsEmpty = false;
        }

        public override string ToString() => IsEmpty ? "Empty" : Type + " " + X + " " + Z;
    }
}
