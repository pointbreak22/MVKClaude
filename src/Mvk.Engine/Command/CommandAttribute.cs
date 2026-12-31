#nullable enable
using Mvk.Engine.Entity.Attributes;
using Mvk.Engine.Entity.Player;
using Mvk.Engine.Games;
using Mvk.Engine.Realms;

namespace Mvk.Engine.Command
{
    /// <summary>
    /// Команда задать уровень атрибута игроку: /at strength|agility|intelligence|charisma (или s|a|i|c) 0..100
    /// (перенос CommandAttribute Vge из коммитов по 86b97442)
    /// </summary>
    public class CommandAttribute : CommandBase
    {
        public CommandAttribute(GameServer server) : base(server)
            => Name = "at";

        /// <summary>
        /// Возвращает true, если отправителю данной команды разрешено использовать эту команду
        /// </summary>
        public override string UseCommand(CommandSender sender)
        {
            PlayerServer player = sender.GetPlayer();
            if (player == null)
            {
                return ChatStyle.Red + L.S("CommandsAtNotPlayer");
            }
            string[] commandParams = sender.GetCommandParams();
            if (commandParams.Length != 2)
            {
                return ChatStyle.Red + L.S("CommandsAtErrorParmas");
            }
            if (!int.TryParse(commandParams[1], out int level) || level < 0 || level > AttributeProgress.MaxLevel)
            {
                return ChatStyle.Red + L.S("CommandsAtErrorParmaLevel");
            }
            EnumAttribute attribute;
            string key;
            switch (commandParams[0].ToLower())
            {
                case "strength": case "s": attribute = EnumAttribute.Strength; key = "CommandsAtStrength{0}{1}"; break;
                case "agility": case "a": attribute = EnumAttribute.Agility; key = "CommandsAtAgility{0}{1}"; break;
                case "intelligence": case "i":
                    attribute = EnumAttribute.Intelligence; key = "CommandsAtIntelligence{0}{1}"; break;
                case "charisma": case "c": attribute = EnumAttribute.Charisma; key = "CommandsAtCharisma{0}{1}"; break;
                default: return ChatStyle.Red + L.S("CommandsAtErrorParmaType");
            }
            player.Attributes.SetLevel(player, attribute, level);
            player.GetWorldServer().Tracker.SendToAllMessage(ChatStyle.Yellow + L.S(key, player.GetName(), level));
            return "";
        }
    }
}
