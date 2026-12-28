"""[ПОВЕДЕНИЕ] Миникарта, навигатор и атрибуты игрока из коммитов оригинала после dfbd814 (Minimap, Navigator,
Attributes, Ловкость): новые файлы new/Navigator, new/Entity/Attributes, пакеты S0A, S2C, C0F; здесь швы движка.
- PlayerBase: атрибуты (сила, ловкость, интеллект) и навигатор (создаёт наследник игры, ему нужны номера предметов);
- PlayerServer: опыт силы за удар и блок, ловкости за перемещение, расход навигатора, вход в игру, сохранение;
- PlayerClientOwner: пакеты атрибутов и точек, скорость вперёд от ловкости; HandManager: пауза руки от ловкости;
- BlockBase.MapColor (JSON MapColor, иначе первый цвет частичек), ChunkClient.MapVersion для перестройки тайла карты.
На уровне 0 все множители равны 1: механика игрока прежняя (mechanics.py)."""
from portlib import load, save, rep, add_using

# Пакеты
rel = r"Network\PacketsInit.cs"
t = load(rel)
t = rep(t, "                case 0x08: return new PacketS08PlayerPosLook();", """                case 0x08: return new PacketS08PlayerPosLook();
                case 0x0A: return new PacketS0APlayerAttributes();""", rel, 1)
t = rep(t, "                case 0x2B: return new PacketS2BEnvironment();", """                case 0x2B: return new PacketS2BEnvironment();
                case 0x2C: return new PacketS2CNavigatorManager();""", rel, 1)
t = rep(t, "                case 0x0E: return new PacketC0EClickWindow();", """                case 0x0E: return new PacketC0EClickWindow();
                case 0x0F: return new PacketC0FPointNavigator();""", rel, 1)
save(rel, t)

rel = r"Network\ProcessClientPackets.cs"
t = load(rel)
t = rep(t, "                case 0x08: _Handle08PlayerPosLook((PacketS08PlayerPosLook)packet); break;",
        """                case 0x08: _Handle08PlayerPosLook((PacketS08PlayerPosLook)packet); break;
                case 0x0A: Game.Player.PacketPlayerAttributes((PacketS0APlayerAttributes)packet); break;""", rel, 1)
t = rep(t, "                case 0x2B: _Handle2BEnvironment((PacketS2BEnvironment)packet); break;",
        """                case 0x2B: _Handle2BEnvironment((PacketS2BEnvironment)packet); break;
                case 0x2C: Game.Player.PacketNavigatorManager((PacketS2CNavigatorManager)packet); break;""", rel, 1)
save(rel, t)

rel = r"Network\ProcessServerPackets.cs"
t = load(rel)
t = rep(t, "                    case 0x0E: _Handle0EClickWindow(sp.Side, (PacketC0EClickWindow)sp.Packet); break;",
        """                    case 0x0E: _Handle0EClickWindow(sp.Side, (PacketC0EClickWindow)sp.Packet); break;
                    case 0x0F: _server.Players.FindPlayerBySocket(sp.Side!)?.PacketPointNavigator((PacketC0FPointNavigator)sp.Packet); break;""", rel, 1)
save(rel, t)

# Игрок: атрибуты и навигатор
rel = r"Entity\Player\PlayerBase.cs"
t = load(rel)
t = add_using(t, "Mvk.Engine.Entity.Attributes")
t = add_using(t, "Mvk.Engine.Navigator")
t = rep(t, """        public bool CreativeMode { get; protected set; } = false;
""", """        public bool CreativeMode { get; protected set; } = false;
        /// <summary>
        /// [ПОВЕДЕНИЕ] Атрибуты игрока: сила, ловкость, интеллект
        /// </summary>
        public AttributesBase Attributes { get; } = new AttributesBase();
        /// <summary>
        /// [ПОВЕДЕНИЕ] Навигатор: точки и заряд (создаёт наследник игры)
        /// </summary>
        public NavigatorManager? Navigator { get; protected set; }
""", rel, 1)
save(rel, t)

rel = r"Entity\Player\PlayerServer.cs"
t = load(rel)
t = add_using(t, "Mvk.Engine.Entity.Attributes")
t = add_using(t, "Mvk.Engine.Navigator")
t = rep(t, """            // Обновление урона
            Damage?.Update();
""", """            // Обновление урона
            Damage?.Update();
            // [ПОВЕДЕНИЕ] Заряд навигатора в руке
            Navigator?.UpdateServer(this);
""", rel, 1)
t = rep(t, """                _speedTick = _server.TickCounterGlobal;
                PosX = packet.X;""", """                _speedTick = _server.TickCounterGlobal;
                // [ПОВЕДЕНИЕ] Опыт ловкости за перемещение
                _agility.AddMovement(this, dx, dy, dz);
                PosX = packet.X;""", rel, 1)
t = rep(t, """        public void PacketPlayerPosition(PacketC04PlayerPosition packet)""", """        /// <summary>
        /// [ПОВЕДЕНИЕ] Опыт ловкости за перемещение
        /// </summary>
        private readonly AttributeAgility _agility = new AttributeAgility();

        public void PacketPlayerPosition(PacketC04PlayerPosition packet)""", rel, 1)
t = rep(t, """                        damage *= StaminaFactor(StaminaAction.Attack);
""", """                        damage *= StaminaFactor(StaminaAction.Attack);
                        // [ПОВЕДЕНИЕ] Сила
                        damage *= Attributes.GetStrengthDamage();
""", rel, 1)
t = rep(t, """                            // [ПОВЕДЕНИЕ] Износ оружия или инструмента при ударе (сервер)
                            if (stack != null) ItemWear.DamageHeld(this, 1);""", """                            // [ПОВЕДЕНИЕ] Износ оружия или инструмента при ударе (сервер)
                            if (stack != null) ItemWear.DamageHeld(this, 1);
                            // [ПОВЕДЕНИЕ] Опыт силы за удар
                            Attributes.Add(this, EnumAttribute.Strength);""", rel, 1)
t = rep(t, """            float need = (int)(block.Hardness * acceleration);""",
        """            // [ПОВЕДЕНИЕ] Сила ускоряет добычу, удар по блоку даёт опыт силы
            float need = (int)(block.Hardness * acceleration * Attributes.GetStrengthDig());
            if (block.Hardness > 0) Attributes.Add(this, EnumAttribute.Strength);""", rel, 1)
t = rep(t, """            // Атрибуты игрока
            SendPlayerAbilities();
""", """            // Атрибуты игрока
            SendPlayerAbilities();
            // [ПОВЕДЕНИЕ] Опыт атрибутов и точки навигатора
            SendPacket(Attributes.ToPacket());
            if (Navigator != null) SendPacket(Navigator.ToPacket());
""", rel, 1)
t = rep(t, """            nbt.SetBool("Sneak", IsSneaking());
        }""", """            nbt.SetBool("Sneak", IsSneaking());
            // [ПОВЕДЕНИЕ] Атрибуты и точки навигатора
            Attributes.WriteToNBT(nbt);
            Navigator?.WriteToNBT(nbt);
        }""", rel, 1)
t = rep(t, """            SetSneaking(nbt.GetBool("Sneak"));
        }""", """            SetSneaking(nbt.GetBool("Sneak"));
            // [ПОВЕДЕНИЕ] Атрибуты и точки навигатора
            Attributes.ReadFromNBT(nbt);
            Navigator?.ReadFromNBT(nbt);
        }""", rel, 1)
t = rep(t, """        public virtual void PacketClickWindow(PacketC0EClickWindow packet) { }""", """        public virtual void PacketClickWindow(PacketC0EClickWindow packet) { }

        /// <summary>
        /// [ПОВЕДЕНИЕ] Пакет: игрок ставит или убирает свою точку навигатора (цветные точки и задание)
        /// </summary>
        public void PacketPointNavigator(PacketC0FPointNavigator packet)
        {
            if (Navigator == null || packet.Index < (int)NavigatorType.Exercise
                || packet.Index >= NavigatorManager.PointMax) return;
            if (packet.IsRemove) Navigator.RemovePoint(this, packet.Index);
            else
            {
                string name = packet.Name.Length > 24 ? packet.Name.Substring(0, 24) : packet.Name;
                Navigator.SetPoint(this, (NavigatorType)packet.Index, packet.X, packet.Z, name);
            }
        }""", rel, 1)
save(rel, t)

rel = r"Entity\Player\PlayerClientOwner.cs"
t = load(rel)
t = rep(t, """            if (Options.ControlForward == index)
            {
                Movement.SetForward(down);""", """            if (Options.ControlForward == index)
            {
                // [ПОВЕДЕНИЕ] Ловкость ускоряет движение вперёд (на уровне 0 множитель 1)
                if (down) Movement.SetForward(Attributes.GetAgilityForward());
                else Movement.SetForward(false);""", rel, 1)
t = rep(t, """        /// <summary>
        /// Задать атрибуты игроку
        /// </summary>
        public void PacketPlayerAbilities(PacketS39PlayerAbilities packet)""", """        /// <summary>
        /// [ПОВЕДЕНИЕ] Пакет опыта атрибутов
        /// </summary>
        public void PacketPlayerAttributes(PacketS0APlayerAttributes packet) => Attributes.ReceivedPacket(packet);

        /// <summary>
        /// [ПОВЕДЕНИЕ] Пакет точек навигатора
        /// </summary>
        public void PacketNavigatorManager(PacketS2CNavigatorManager packet) => Navigator?.ReceivedPacket(packet);

        /// <summary>
        /// Задать атрибуты игроку
        /// </summary>
        public void PacketPlayerAbilities(PacketS39PlayerAbilities packet)""", rel, 1)
save(rel, t)

rel = r"Entity\Player\HandManager.cs"
t = load(rel)
t = rep(t, """                    _pauseAction = resultAction.Pause;
                    //Console.Write(_pauseAction + " ");""", """                    _pauseAction = resultAction.Pause;
                    // [ПОВЕДЕНИЕ] Ловкость укорачивает паузу руки
                    if (_pauseAction > 0) _pauseAction = (int)(_pauseAction * _player.Attributes.GetAgilityPause());""", rel, 1)
t = rep(t, """                        _BlockDigging(moving.BlockPosition);
                        //Console.WriteLine("BlockDigging");
                        _pauseAction = 6;""", """                        _BlockDigging(moving.BlockPosition);
                        //Console.WriteLine("BlockDigging");
                        _pauseAction = (int)(6 * _player.Attributes.GetAgilityPause());""", rel, 1)
save(rel, t)

# Цвет блока на карте
rel = r"World\Block\Ctb.cs"
t = load(rel)
t = rep(t, """        public const string ParticleColors = "ParticleColors";""", """        public const string ParticleColors = "ParticleColors";
        /// <summary>
        /// [ПОВЕДЕНИЕ] Цвет блока на карте навигатора, RRGGBB
        /// </summary>
        public const string MapColor = "MapColor";""", rel, 1)
save(rel, t)

rel = r"World\Block\BlockBase.cs"
t = load(rel)
t = rep(t, """        public Vector3[] ParticleColors { get; protected set; } = null!;""", """        public Vector3[] ParticleColors { get; protected set; } = null!;
        /// <summary>
        /// [ПОВЕДЕНИЕ] Цвет блока на карте навигатора 0xRRGGBB; 0 — не задан (карта возьмёт цвет текстуры)
        /// </summary>
        public int MapColor { get; private set; }""", rel, 1)
t = rep(t, """                    if (json.IsKey(Ctb.ParticleColors))
                    {
                        string[] ar = json.GetArray().ToArrayString();""", """                    if (json.IsKey(Ctb.MapColor))
                    {
                        MapColor = Convert.ToInt32(json.GetString(), 16) & 0xFFFFFF;
                    }
                    if (json.IsKey(Ctb.ParticleColors))
                    {
                        string[] ar = json.GetArray().ToArrayString();""", rel, 1)
save(rel, t)

rel = r"World\Chunk\ChunkClient.cs"
t = load(rel)
t = rep(t, """        public int Distance;
""", """        public int Distance;
        /// <summary>
        /// [ПОВЕДЕНИЕ] Счётчик изменений блоков чанка: карта навигатора перестраивает тайл, когда он сменился
        /// </summary>
        public int MapVersion;
""", rel, 1)
save(rel, t)

rel = r"World\WorldClient.cs"
t = load(rel)
t = rep(t, """                    if (chunk != null)
                    {
                        for (y = c0y; y <= c1y; y++)
                        {
                            chunk.ModifiedToRender(y);""", """                    if (chunk != null)
                    {
                        chunk.MapVersion++;
                        for (y = c0y; y <= c1y; y++)
                        {
                            chunk.ModifiedToRender(y);""", rel, 1)
save(rel, t)
print("navigator_attributes ok")
