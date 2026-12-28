#nullable enable
using System;
using Mvk.Engine.Navigator;

namespace Mvk.Engine.Network.Packets.Server
{
    /// <summary>
    /// [ПОВЕДЕНИЕ] Пакет точек навигатора игрока (перенос PacketS2CNavigatorManager Vge после dfbd814)
    /// </summary>
    public struct PacketS2CNavigatorManager : IPacket
    {
        public byte Id => 0x2C;

        /// <summary>
        /// Точка для передачи
        /// </summary>
        public readonly record struct Point(byte Index, int X, int Z, string Name);

        public EnumAction Action { get; private set; }
        /// <summary>
        /// Номер удаляемой точки
        /// </summary>
        public byte Index { get; private set; }
        public Point[] Points { get; private set; }

        /// <summary>
        /// Все непустые точки (остальные клиент очищает)
        /// </summary>
        public PacketS2CNavigatorManager(NavigatorPoint[] points)
        {
            Action = EnumAction.All;
            Index = 0;
            int count = 0;
            foreach (NavigatorPoint p in points) if (!p.IsEmpty) count++;
            Points = new Point[count];
            count = 0;
            foreach (NavigatorPoint p in points)
            {
                if (!p.IsEmpty) Points[count++] = new Point(p.TypeIndex, p.X, p.Z, p.Name);
            }
        }

        /// <summary>
        /// Одна точка
        /// </summary>
        public PacketS2CNavigatorManager(NavigatorPoint point)
        {
            Action = EnumAction.One;
            Index = point.TypeIndex;
            Points = new Point[] { new Point(point.TypeIndex, point.X, point.Z, point.Name) };
        }

        /// <summary>
        /// Удалить точку
        /// </summary>
        public PacketS2CNavigatorManager(byte index)
        {
            Action = EnumAction.Remove;
            Index = index;
            Points = Array.Empty<Point>();
        }

        public void ReadPacket(ReadPacket stream)
        {
            Action = (EnumAction)stream.Byte();
            if (Action == EnumAction.Remove)
            {
                Index = stream.Byte();
                Points = Array.Empty<Point>();
                return;
            }
            int count = stream.Byte();
            Points = new Point[count];
            for (int i = 0; i < count; i++)
            {
                Points[i] = new Point(stream.Byte(), stream.Int(), stream.Int(), stream.String());
            }
        }

        public void WritePacket(WritePacket stream)
        {
            stream.Byte((byte)Action);
            if (Action == EnumAction.Remove)
            {
                stream.Byte(Index);
                return;
            }
            stream.Byte((byte)Points.Length);
            foreach (Point p in Points)
            {
                stream.Byte(p.Index);
                stream.Int(p.X);
                stream.Int(p.Z);
                stream.String(p.Name);
            }
        }

        public enum EnumAction
        {
            /// <summary>
            /// Все точки
            /// </summary>
            All = 0,
            /// <summary>
            /// Одна точка
            /// </summary>
            One = 1,
            /// <summary>
            /// Удалить точку
            /// </summary>
            Remove = 2
        }
    }
}
