#nullable enable
namespace Mvk.Engine.Network.Packets.Server
{
    /// <summary>
    /// [ПОВЕДЕНИЕ] Пакет статуса игрока: погиб или конец игры (из оригинала Vge d35bc91)
    /// </summary>
    public struct PacketS19DeathOrFinish : IPacket
    {
        public byte Id => 0x19;

        /// <summary>
        /// Строка сообщения (причина смерти)
        /// </summary>
        public string Text { get; private set; }
        /// <summary>
        /// Погиб; false — конец игры
        /// </summary>
        public bool Die { get; private set; }

        public PacketS19DeathOrFinish(string text, bool die)
        {
            Text = text;
            Die = die;
        }

        public void ReadPacket(ReadPacket stream)
        {
            Die = stream.Bool();
            Text = stream.String();
        }

        public void WritePacket(WritePacket stream)
        {
            stream.Bool(Die);
            stream.String(Text);
        }
    }
}
