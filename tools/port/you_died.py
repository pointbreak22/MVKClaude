"""[ПОВЕДЕНИЕ] Смерть и возрождение игрока из оригинала Vge (коммит d35bc91 «YouDied»): сервер при гибели шлёт игроку
PacketS19DeathOrFinish с причиной смерти, клиент открывает экран «Вы погибли» (через IGameClientHost.OpenYouDied),
кнопка «Возродиться» шлёт PacketC16Respawn, сервер возрождает игрока (PlayerServer.Respawn, переопределяет
игра). Клип смерти снова снимается после возрождения (TriggerAnimation.SetDead как у автора)."""
from portlib import load, save, rep

rel = r"Network\PacketsInit.cs"
t = load(rel)
t = rep(t, """                case 0x13: return new PacketS13DestroyEntities();""", """                case 0x13: return new PacketS13DestroyEntities();
                case 0x19: return new PacketS19DeathOrFinish();""", rel, 1)
t = rep(t, """                case 0x15: return new PacketC15PlayerSetting();""", """                case 0x15: return new PacketC15PlayerSetting();
                case 0x16: return new PacketC16Respawn();""", rel, 1)
save(rel, t)

rel = r"Network\ProcessServerPackets.cs"
t = load(rel)
t = rep(t, """                    case 0x15: _Handle15PlayerSetting(sp.Side, (PacketC15PlayerSetting)sp.Packet); break;""",
        """                    case 0x15: _Handle15PlayerSetting(sp.Side, (PacketC15PlayerSetting)sp.Packet); break;
                    case 0x16: _server.Players.FindPlayerBySocket(sp.Side!)?.Respawn(); break;""", rel, 1)
save(rel, t)

rel = r"Network\ProcessClientPackets.cs"
t = load(rel)
t = rep(t, """                case 0x1C: _Handle1CEntityMetadata((PacketS1CEntityMetadata)packet); break;""",
        """                case 0x19: Game.Player.PacketDeathOrFinish((PacketS19DeathOrFinish)packet); break;
                case 0x1C: _Handle1CEntityMetadata((PacketS1CEntityMetadata)packet); break;""", rel, 1)
save(rel, t)

rel = r"Entity\Player\PlayerServer.cs"
t = load(rel)
t = rep(t, """        public enum StaminaAction { Attack, Throw }""", """        public enum StaminaAction { Attack, Throw }

        /// <summary>
        /// [ПОВЕДЕНИЕ] Возрождение игрока по пакету клиента (кнопка экрана «Вы погибли»); точку и параметры задаёт игра
        /// </summary>
        public virtual void Respawn() { }

        /// <summary>
        /// [ПОВЕДЕНИЕ] Игрок погиб (сервер): экран «Вы погибли» у игрока, сообщение всем и в лог
        /// </summary>
        public void OnDeathPlayerServer(string message)
        {
            if (GetHealth() > 0) SetHealth(0);
            SendPacket(new PacketS19DeathOrFinish(message, true));
            _server.Players.SendToAllMessage(Realms.ChatStyle.Red + message);
        }""", rel, 1)
save(rel, t)

rel = r"Entity\Player\PlayerClientOwner.cs"
t = load(rel)
t = rep(t, """        #region Packet
""", """        #region Death

        /// <summary>
        /// [ПОВЕДЕНИЕ] Текст причины смерти или окончания игры
        /// </summary>
        public string TextDeathOrFinish { get; private set; } = "";

        /// <summary>
        /// [ПОВЕДЕНИЕ] Открыть ли экран «Вы погибли»
        /// </summary>
        private bool _flagYouDiedScreen;

        /// <summary>
        /// [ПОВЕДЕНИЕ] Пакет статуса игрока: погиб или конец игры
        /// </summary>
        public void PacketDeathOrFinish(PacketS19DeathOrFinish packet)
        {
            TextDeathOrFinish = packet.Text;
            if (packet.Die)
            {
                SetHealth(0);
                _flagYouDiedScreen = true;
            }
        }

        /// <summary>
        /// [ПОВЕДЕНИЕ] Пора ли открыть экран «Вы погибли» (флаг сбрасывается)
        /// </summary>
        public bool IsYouDiedScreen()
        {
            if (!_flagYouDiedScreen) return false;
            _flagYouDiedScreen = false;
            return true;
        }

        /// <summary>
        /// [ПОВЕДЕНИЕ] Попросить сервер возродить игрока
        /// </summary>
        public void Respawn() => _game.TrancivePacket(new PacketC16Respawn());

        #endregion

        #region Packet
""", rel, 1)
save(rel, t)

rel = r"Games\GameBase.cs"
t = load(rel)
t = rep(t, """                Host.OnTick(deltaTime);
""", """                Host.OnTick(deltaTime);
                // [ПОВЕДЕНИЕ] Экран «Вы погибли»
                if (Player.IsYouDiedScreen()) Host.OpenYouDied(Player.TextDeathOrFinish);
""", rel, 1)
save(rel, t)

rel = r"Entity\TriggerAnimation.cs"
t = load(rel)
t = rep(t, """            if (value && !Dead)
            {
                Dead = true;
                Changed = true;
            }""", """            // [ПОВЕДЕНИЕ] Снимается после возрождения игрока (как в Vge d35bc91)
            if (Dead != value)
            {
                Dead = value;
                Changed = true;
            }""", rel, 1)
save(rel, t)
print("you_died ok")
