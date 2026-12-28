#nullable enable
using System;

namespace Mvk.Engine.Network.Packets.Server
{
    /// <summary>
    /// [ПОВЕДЕНИЕ] Пакет опыта атрибутов игрока (сила, ловкость, интеллект), только своему клиенту.
    /// Index -1: все атрибуты по порядку, иначе один атрибут Index
    /// </summary>
    public struct PacketS0APlayerAttributes : IPacket
    {
        public byte Id => 0x0A;

        /// <summary>
        /// Номер атрибута или -1 — все
        /// </summary>
        public int Index { get; private set; }
        /// <summary>
        /// Накопленный опыт
        /// </summary>
        public int[] Totals { get; private set; }

        public PacketS0APlayerAttributes(int[] totals)
        {
            Index = -1;
            Totals = totals;
        }

        public PacketS0APlayerAttributes(int index, int total)
        {
            Index = index;
            Totals = new int[] { total };
        }

        public void ReadPacket(ReadPacket stream)
        {
            Index = stream.SByte();
            int count = stream.Byte();
            Totals = count == 0 ? Array.Empty<int>() : new int[count];
            for (int i = 0; i < count; i++) Totals[i] = stream.Int();
        }

        public void WritePacket(WritePacket stream)
        {
            stream.SByte((sbyte)Index);
            stream.Byte((byte)Totals.Length);
            for (int i = 0; i < Totals.Length; i++) stream.Int(Totals[i]);
        }
    }
}
