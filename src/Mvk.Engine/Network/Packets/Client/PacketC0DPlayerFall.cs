#nullable enable
namespace Mvk.Engine.Network.Packets.Client
{
    /// <summary>
    /// [ПОВЕДЕНИЕ] Падение игрока: клиент считает физику и сообщает серверу о приземлении (Vge 6601ccb,
    /// у автора номер 0x0C, у порта он занят PacketC0CHandControl)
    /// </summary>
    public struct PacketC0DPlayerFall : IPacket
    {
        public byte Id => 0x0D;

        /// <summary>
        /// Скорость падения, отрицательное значение
        /// </summary>
        public float Rate { get; private set; }
        /// <summary>
        /// Расстояние падения в блоках
        /// </summary>
        public float Distance { get; private set; }
        /// <summary>
        /// Мягкость под ногами (0 — урона нет, 1 — жёстко)
        /// </summary>
        public float Softness { get; private set; }

        public PacketC0DPlayerFall(float rate, float distance, float softness)
        {
            Rate = rate;
            Distance = distance;
            Softness = softness;
        }

        public void ReadPacket(ReadPacket stream)
        {
            Rate = stream.Float();
            Distance = stream.Float();
            Softness = stream.Float();
        }

        public void WritePacket(WritePacket stream)
        {
            stream.Float(Rate);
            stream.Float(Distance);
            stream.Float(Softness);
        }
    }
}
