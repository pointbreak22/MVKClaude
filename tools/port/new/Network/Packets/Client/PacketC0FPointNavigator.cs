#nullable enable
namespace Mvk.Engine.Network.Packets.Client
{
    /// <summary>
    /// [ПОВЕДЕНИЕ] Игрок ставит или убирает свою точку навигатора (перенос PacketC0FPointNavigator Vge после dfbd814)
    /// </summary>
    public struct PacketC0FPointNavigator : IPacket
    {
        public byte Id => 0x0F;

        public byte Index { get; private set; }
        public int X { get; private set; }
        public int Z { get; private set; }
        public string Name { get; private set; }
        public bool IsRemove { get; private set; }

        public PacketC0FPointNavigator(byte index)
        {
            Index = index;
            IsRemove = true;
            X = Z = 0;
            Name = "";
        }

        public PacketC0FPointNavigator(byte index, int x, int z, string name)
        {
            Index = index;
            IsRemove = false;
            X = x;
            Z = z;
            Name = name;
        }

        public void ReadPacket(ReadPacket stream)
        {
            Index = stream.Byte();
            IsRemove = stream.Bool();
            if (IsRemove)
            {
                X = Z = 0;
                Name = "";
                return;
            }
            X = stream.Int();
            Z = stream.Int();
            Name = stream.String();
        }

        public void WritePacket(WritePacket stream)
        {
            stream.Byte(Index);
            stream.Bool(IsRemove);
            if (IsRemove) return;
            stream.Int(X);
            stream.Int(Z);
            stream.String(Name);
        }
    }
}
