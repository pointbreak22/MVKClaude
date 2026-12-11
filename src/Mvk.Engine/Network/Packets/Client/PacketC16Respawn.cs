#nullable enable
namespace Mvk.Engine.Network.Packets.Client
{
    /// <summary>
    /// [ПОВЕДЕНИЕ] Возрождение игрока после смерти (кнопка экрана «Вы погибли»), из оригинала Vge d35bc91
    /// </summary>
    public struct PacketC16Respawn : IPacket
    {
        public byte Id => 0x16;

        public void ReadPacket(ReadPacket stream) { }

        public void WritePacket(WritePacket stream) { }
    }
}
