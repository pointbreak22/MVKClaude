using Mvk.Engine.Navigator;
using Mvk.Engine.Entity.Attributes;
using Mvk.Engine.Entity.Inventory;
#nullable enable
using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using Mvk.Engine.Entity.List;
using Mvk.Engine.Entity.Render;
using Mvk.Engine.Games;
using Mvk.Engine.Item;
using Mvk.Engine.Management;
using Mvk.Core.Nbt;
using Mvk.Engine.Nbt;
using Mvk.Engine.Network;
using Mvk.Engine.Network.Packets.Client;
using Mvk.Engine.Network.Packets.Server;
using Mvk.Core.Util;
using Mvk.Engine.Util;
using Mvk.Engine.World;
using Mvk.Engine.World.Block;
using Mvk.Engine.World.Chunk;
using Mvk.Core.Maths;

namespace Mvk.Engine.Entity.Player
{
    /// <summary>
    /// Объект игрока, как локального так и сетевого, не сущность
    /// </summary>
    public class PlayerServer : PlayerBase, IAnchor
    {
        /// <summary>
        /// Сетевой сокет
        /// </summary>
        public readonly SocketSide Socket;
        /// <summary>
        /// Флаг является ли этот игрок владельцем
        /// </summary>
        public readonly bool Owner;
        /// <summary>
        /// Указать причину удаления
        /// </summary>
        public string CauseRemove = "";
        /// <summary>
        /// Сколько мили секунд эта сущность прожила
        /// </summary>
        public double TimesExisted { get; private set; }

        #region Anchor (якорь)

        /// <summary>
        /// Является ли якорь активным
        /// </summary>
        public bool IsActive => true;
        /// <summary>
        /// Активный радиус обзора для сервера, нужен для спавна и тиков блоков
        /// </summary>
        public byte ActiveRadius => GetWorldServer().Settings.ActiveRadius;
        /// <summary>
        /// Является ли якорь игроком
        /// </summary>
        public bool IsPlayer => true;

        /// <summary>
        /// В какой позиции X чанка было обработка видимых чанков
        /// </summary>
        public int ChunkPosManagedX { get; private set; }
        /// <summary>
        /// В какой позиции Y чанка было обработка видимых чанков
        /// </summary>
        public int ChunkPosManagedZ { get; private set; }

        /// <summary>
        /// Список координат чанков для загрузки, формируется по дистанции к игроку.
        /// Список пополняется при перемещении и уменьшается при проверке, что чанк загружен.
        /// Когда все загружены должно быть 0.
        /// </summary>
        private ListFast<ulong> _loadingChunksSort = new ListFast<ulong>();
        /// <summary>
        /// Список всех ChunkPosition которые сервер должен загрузить возле игрока,
        /// Корректируется от перемещения, используется до сортировки.
        /// После сортирует в _loadingChunksSort.
        /// Когда все загружены должно быть 0
        /// </summary>
        private readonly MapChunk _loadingChunks = new MapChunk();

        /// <summary>
        /// Список координат видимых чанков для игрока, формируется по дистанции к игроку.
        /// Список пополняется при перемещении и уменьшается при проверке, что чанк загружен.
        /// Когда все отправлены должно быть 0
        /// </summary>
        public ListFast<ulong> _clientChunksSort { get; private set; } = new ListFast<ulong>();
        /// <summary>
        /// Список всех ChunkPosition которые видит игрок, сервер отправляет через пакеты.
        /// Корректируется от перемещения, должен быть на 5 по обзору меньше _loadingChunks.
        /// После сортирует в _clientChunksSort.
        /// </summary>
        private readonly MapChunk _clientChunks = new MapChunk();

        /// <summary>
        /// Массив для перезаписи
        /// </summary>
        private ListFast<ulong> _loadedNull = new ListFast<ulong>(10);
        /// <summary>
        /// Рфзмер партии закачки чанков
        /// </summary>
        private byte _batchSizeReceive;
        /// <summary>
        /// Размер партии распаковки чанков
        /// </summary>
        private byte _batchSizeUnpack;
        /// <summary>
        /// Желаемый размер партии закачки чанков
        /// </summary>
        private byte _desiredBatchSize;

        #endregion

        /// <summary>
        /// Основной сервер
        /// </summary>
        protected readonly GameServer _server;

        /// <summary>
        /// Имя пути к папке игрока
        /// </summary>
        private readonly string _pathName;
        /// <summary>
        /// Смена обзора чанков, для трекера
        /// </summary>
        private bool _flagOverviewChunkChanged;
        /// <summary>
        /// Список сущностей не игрок, которые в ближайшем тике будут удалены
        /// </summary>
        private ListMessy<int> _destroyedItemsNetCache = new ListMessy<int>();
        /// <summary>
        /// Флаг, сущность переходит в другой мир
        /// </summary>
        private bool _flagChangeWorld;
        /// <summary>
        /// ID другово мира для перехода
        /// </summary>
        private byte _idChangeWorld;
        /// <summary>
        /// Счётчик перехода мира
        /// </summary>
        private int _changeWorldCounter;

        /// <summary>
        /// Создать сетевого
        /// </summary>
        public PlayerServer(string login, string token, SocketSide socket, GameServer server)
        {
            Login = login;
            Token = GetHash(token);
            _InitIndexPlayer();
            Socket = socket;
            _server = server;
            UUID = GetHash(login);
            _pathName = server.Settings.PathPlayers + UUID + ".dat";
            Owner = socket == null;
            _batchSizeReceive = _batchSizeUnpack 
                = _desiredBatchSize = Ce.MinDesiredBatchSize;
            Id = server.LastEntityId();
            _lastTimeServer = server.Time();
            Render = new EntityRenderBase();
            _InitMetaData();
            _InitSize();
            _CreateInventory();
        }

        /// <summary>
        /// Создать игрока, тут первый спавн игрока
        /// </summary>
        public virtual void CreatePlayer() { }

        #region Tracker

        /// <summary>
        /// Была ли смена обзора чанков, для трекера
        /// </summary>
        public override bool IsOverviewChunkChanged() => _flagOverviewChunkChanged;

        /// <summary>
        /// Сделана смена обзора чанков, для трекера
        /// </summary>
        public override void MadeOverviewChunkChanged() => _flagOverviewChunkChanged = false;

        #endregion

        #region GetSet

        /// <summary>
        /// Изменить позицию игрока на стороне сервера
        /// </summary>
        public void SetPositionServer(float x, float y, float z)
        {
            PosX = x;
            PosY = y;
            PosZ = z;
            // Местоположение игрока
            SendPacket(new PacketS08PlayerPosLook(PosX, PosY, PosZ, RotationYaw, RotationPitch));
        }

        /// <summary>
        /// Задать импульс
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override void SetPhysicsImpulse(float x, float y, float z)
            => SendPacket(new PacketS08PlayerPosLook(x, y, z));

        /// <summary>
        /// Пробудить физику
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override void AwakenPhysicSleep()
            => SendPacket(new PacketS08PlayerPosLook(PacketS08PlayerPosLook.EnumAction.Awaken));

        /// <summary>
        /// Задать режим игры игрока
        /// </summary>
        /// <param name="gm">0 - выживания, 1 - творческий, 2 - наблюдателя, 3 - наблюдателя конца игры</param>
        public virtual void SetGameMode(int gm)
        {
            SetSpectator(gm >= 2);
            CreativeMode = gm == 1;
            NoClip = gm == 2;
            DisableDamage = AllowFlying = gm != 0;
            SendPlayerAbilities();
            // На сервере нет физики у игрока, по этому её не переключаем
        }

        #endregion

        #region Update

        /// <summary>
        /// Игровой такт
        /// </summary>
        public override void Update()
        {
            // Добавить время к игроку
            TimesExisted += _server.DeltaTime;

            // Синхронизация времени с клиентом
            uint tick = GetWorldServer().Settings.Environment.TickCounter;
            if (tick % 600 == 0)
            {
                // Раз в 30 секунд обновляем тик с клиентом
                SendPacket(new PacketS04TickUpdate(tick));
            }

            // [ПОВЕДЕНИЕ] Фитиль в руке
            _UpdateFuse();
            // [ПОВЕДЕНИЕ] Свет предмета в руке
            HandLight.Update(this, ref _handLightPos);

            // Обновление урона
            Damage?.Update();
            // [ПОВЕДЕНИЕ] Заряд навигатора в руке
            Navigator?.UpdateServer(this);

            // Обновить наличие блоков в каких находится игрок
            UpdatePresenceBlocks(GetWorldServer());

            // Тут надо анализ сделать было ли перемещение
            if (IsPositionChange() || IsChangeOverview())
            {
                //server.Filer.StartSection("Fragment" + OverviewChunk);
                GetWorldServer().Fragment.UpdateMountedMovingAnchor(this);
                //server.Filer.EndSection();
                PosPrevX = PosX;
                PosPrevY = PosY;
                PosPrevZ = PosZ;
            }
            if (IsRotationChange())
            {
                RotationPrevYaw = RotationYaw;
                RotationPrevPitch = RotationPitch;
            }

            // Отправляем запрос на удаление сущностей которые не видим
            if (_destroyedItemsNetCache.Count > 0)
            {
                SendPacket(new PacketS13DestroyEntities(_destroyedItemsNetCache.ToArray()));
                _destroyedItemsNetCache.Clear();
            }

            // Обновления предметов которые могут видеть игроки, что в руке, броня
            Inventory.UpdateServer(this, GetWorldServer());

            _UpdatePlayer();
        }

        /// <summary>
        /// Вызывается только на сервере у игроков для передачи перемещения
        /// </summary>
        private void _UpdatePlayer()
        {
            ulong index;
            int x, y;
            ChunkBase chunk;
            _loadedNull.Clear();
            byte quantityBatch = 0;
            
            while (_clientChunksSort.Count > 0 && quantityBatch < _desiredBatchSize)
            {
                index = _clientChunksSort.GetLast();
                _clientChunksSort.RemoveLast();
                x = Conv.IndexToChunkX(index);
                y = Conv.IndexToChunkY(index);

                chunk = GetWorldServer().GetChunk(x, y);
                // NULL по сути не должен быть!!!
                if (chunk != null && chunk.IsSendChunk)
                {
                    _clientChunks.Remove(x, y);
                    if (quantityBatch == 0)
                    {
                        // Отправляем перед партией закачки чанков
                        SendPacket(new PacketS20ChunkSend());
                    }
                    quantityBatch++;
                    // TODO::2024-12-07 подумать как (PacketS21ChunkData) создание вынести в поток мира!
                    // В основном потоке загрузка компрессия чанков, занимает примерн 1 мс за чанк
                    long statsBegin = ChunkStats.Begin();
                    SendPacket(new PacketS21ChunkData(chunk, true, uint.MaxValue));
                    ChunkStats.End(ChunkStats.Stage.Pack, statsBegin);
                }
                else
                {
                    _loadedNull.Add(index);
                }
            }
            if (quantityBatch > 0)
            {
                // Отправляем в конце партии закачки чанков
                SendPacket(new PacketS20ChunkSend(_clientChunksSort.Count == 0
                    ? _desiredBatchSize : quantityBatch));
            }

            int count = _loadedNull.Count;
            if (count > 0)
            {
                for (int i = 0; i < count; i++)
                {
                    _clientChunksSort.Add(_loadedNull[i]);
                }
                // Запрос на пересортировку ClientChunks
            }
        }

        /// <summary>
        /// TODO:: Пометка активности игрока
        /// </summary>
        public void MarkPlayerActive() { }// => playerLastActiveTime = ServerMain.TickCounter;

        /// <summary>
        /// Обновить наличие блоков в каких находится сущность
        /// Вода, огонь, лава, и прочее
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override void UpdatePresenceBlocks(WorldBase world)
        {
            bool inLiquid = PresenceBlocks.IsInLiquid;
            bool climb = PresenceBlocks.IsClimb;
            PresenceBlocks.Update(world);
            if (inLiquid != PresenceBlocks.IsInLiquid)
            {
                SetInLiquid(PresenceBlocks.IsInLiquid);
            }
            if (climb != PresenceBlocks.IsClimb)
            {
                SetClimb(PresenceBlocks.IsClimb);
            }
        }

        #endregion

        #region Packet

        /// <summary>
        /// Отправить сетевой пакет этому игроку
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SendPacket(IPacket packet)
            => _server.ResponsePacket(Socket, packet);

        /// <summary>
        /// Отправить системное сообщение конкретному игроку
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SendMessage(string message) 
            => SendPacket(new PacketS3AMessage(message));

        /// <summary>
        /// Сущность которую надо удалить у клиента
        /// </summary>
        public void SendRemoveEntity(EntityBase entity)
        {
            if (entity is PlayerServer)
            {
                SendPacket(new PacketS13DestroyEntities(new int[] { entity.Id }));
            }
            else
            {
                _destroyedItemsNetCache.Add(entity.Id);
            }
        }

        /// <summary>
        /// Отправить атрибуты игрока клиенту
        /// </summary>
        public void SendPlayerAbilities() 
            => SendPacket(new PacketS39PlayerAbilities(this));

        /// <summary>
        /// Пакет: позиции игрока
        /// </summary>
        /// <summary>
        /// [ПОВЕДЕНИЕ] Опыт ловкости за перемещение
        /// </summary>
        private readonly AttributeAgility _agility = new AttributeAgility();

        public void PacketPlayerPosition(PacketC04PlayerPosition packet)
        {
            OnGround = packet.OnGround;
            if (packet.IsPosition)
            {
                float dx = packet.X - PosX, dy = packet.Y - PosY, dz = packet.Z - PosZ;
                _speed = Math.Max(MathF.Sqrt(dx * dx + dz * dz), -dy);
                _speedTick = _server.TickCounterGlobal;
                // [ПОВЕДЕНИЕ] Опыт ловкости за перемещение
                _agility.AddMovement(this, dx, dy, dz);
                PosX = packet.X;
                PosY = packet.Y;
                PosZ = packet.Z;
            }
            if (packet.IsRotate)
            {
                RotationYaw = packet.Yaw;
                RotationPitch = packet.Pitch;
            }
            if (IsSneaking() != packet.IsSneaking)
            {
                SetSneaking(packet.IsSneaking);
                if (packet.IsSneaking) Sitting(); else Standing();
            }
            // [ПОВЕДЕНИЕ] Бег с клиента (выносливость, разгон)
            if (IsSprinting() != packet.IsSprinting) SetSprinting(packet.IsSprinting);
            LevelMotionChange = 1;
        }

        /// <summary>
        /// Пакет: Взаимодействие с сущностью
        /// </summary>
        /// <summary>
        /// Игрок держит блок щитом (вторая кнопка зажата); работает ли блок, решает урон сервера
        /// </summary>
        public bool IsBlocking { get; private set; }

        /// <summary>
        /// Пакет: блок щитом начат или закончен
        /// </summary>
        public void PacketBlocking(PacketC0BBlocking packet)
        {
            IsBlocking = packet.Blocking;
            if (packet.Blocking && packet.Parry) ParryTick = _server.TickCounterGlobal;
            SetHandPose(IsBlocking || IsDrawing);
        }

        /// <summary>
        /// [ПОВЕДЕНИЕ] Игрок натягивает лук (задаёт лук на сервере)
        /// </summary>
        public bool IsDrawing { get; private set; }

        /// <summary>
        /// [ПОВЕДЕНИЕ] Такт сервера, когда блок щитом подняли нажатием (окно парирования)
        /// </summary>
        public uint ParryTick { get; private set; }

        /// <summary>
        /// [ПОВЕДЕНИЕ] Окно парирования в тактах (0.25 с)
        /// </summary>
        public const int ParryTicks = 5;

        /// <summary>
        /// [ПОВЕДЕНИЕ] Идёт ли окно парирования
        /// </summary>
        public bool IsParrying() => IsBlocking && ParryTick != 0 && _server.TickCounterGlobal - ParryTick <= ParryTicks;

        /// <summary>
        /// [ПОВЕДЕНИЕ] Начало или конец натяжения лука: поза руки
        /// </summary>
        public void SetDrawing(bool drawing)
        {
            IsDrawing = drawing;
            SetHandPose(IsBlocking || IsDrawing);
        }

        /// <summary>
        /// Скорость последнего перемещения (по горизонтали или падения) и такт сервера, когда она была
        /// </summary>
        private float _speed;
        private uint _speedTick;

        /// <summary>
        /// [ПОВЕДЕНИЕ] Разгон: бег, в воздухе или скорость быстрее шага в последние 3 такта
        /// </summary>
        public bool IsMomentum() => IsSprinting() || !OnGround
            || (_server.TickCounterGlobal - _speedTick <= 3 && _speed > .3f);

        /// <summary>
        /// [ПОВЕДЕНИЕ] Скорость игрока за последние 3 такта (блоков за такт), 0 — стоит
        /// </summary>
        public float MoveSpeed() => _server.TickCounterGlobal - _speedTick <= 3 ? _speed : 0;

        /// <summary>
        /// Такт сервера последнего удара по сущности правой и левой рукой
        /// </summary>
        private readonly uint[] _attackTick = new uint[] { uint.MaxValue - 100, uint.MaxValue - 100 };

        public virtual void PacketUseEntity(PacketC03UseEntity packet)
        {
            EntityBase entity = GetWorldServer().LoadedEntityList.Get(packet.Index);
            if (entity != null)
            {
                if (packet.Action == PacketC03UseEntity.EnumAction.Impulse)
                {
                    entity.SetPhysicsImpulse(packet.X, packet.Y, packet.Z);
                }
                else if (packet.Action == PacketC03UseEntity.EnumAction.Awaken)
                {
                    entity.AwakenPhysicSleep();
                }
                else if (packet.Action == PacketC03UseEntity.EnumAction.Interact)
                {
                    entity.OnInteract(this);
                }
                else if (packet.Action == PacketC03UseEntity.EnumAction.Attack)
                {
                    // [ПОВЕДЕНИЕ] Удар предметом на предплечье (щитом) только с разгона
                    if (Inventory.GetCurrentItem()?.Item.Forearm == true && !IsMomentum()) return;
                    // [ПОВЕДЕНИЕ] Не чаще раза в 4 такта на руку
                    uint tick = _server.TickCounterGlobal;
                    int hand = packet.Left ? 1 : 0;
                    if (tick - _attackTick[hand] < 4) return;
                    _attackTick[hand] = tick;
                    if (entity.Damage != null)
                    {
                        ItemStack stack = Inventory.GetCurrentItem();
                        float damage = stack != null ? stack.Item.GetDamageToAttack() : 1;
                        // [ПОВЕДЕНИЕ] Колющий выпад: урон от скорости игрока
                        if (packet.Thrust && stack != null && stack.Item.ThrustSpeed > 0)
                        {
                            damage *= 1 + MoveSpeed() * stack.Item.ThrustSpeed;
                        }
                        if (PresenceBlocks.IsInLiquid) damage *= .75f;
                        // [ПОВЕДЕНИЕ] Крит в прыжке или на бегу (в оригинале в воздухе ×1.1)
                        else if (IsMomentum()) damage *= stack != null ? stack.Item.CritMultiplier : 1.5f;
                        // [ПОВЕДЕНИЕ] Удар тратит выносливость, без неё слабее
                        damage *= StaminaFactor(StaminaAction.Attack);
                        // [ПОВЕДЕНИЕ] Сила
                        damage *= Attributes.GetStrengthDamage();

                        if (entity.Damage.OnAttack((byte)EnumDamageSource.Player, 
                            packet.HitY, damage, this))
                        {
                            // Если урон сработал добавляем импулс; [ПОВЕДЕНИЕ] толчок ограничен, сила по предмету
                            float knockback = stack != null ? stack.Item.Knockback : 1;
                            entity.SetPhysicsImpulse(Math.Clamp(packet.X, -1, 1) * knockback,
                                Math.Clamp(packet.Y, -.3f, .3f) * knockback, Math.Clamp(packet.Z, -1, 1) * knockback);
                            // [ПОВЕДЕНИЕ] Износ оружия или инструмента при ударе (сервер)
                            if (stack != null) ItemWear.DamageHeld(this, 1);
                            // [ПОВЕДЕНИЕ] Опыт силы за удар
                            Attributes.Add(this, EnumAttribute.Strength);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// [ПОВЕДЕНИЕ] Действия, тратящие выносливость
        /// </summary>
        public enum StaminaAction { Attack, Throw }

        /// <summary>
        /// [ПОВЕДЕНИЕ] Потратить выносливость на действие; множитель силы действия (1 — в полную силу)
        /// </summary>
        public virtual float StaminaFactor(StaminaAction action) => 1;

        /// <summary>
        /// Пакет взаимодействие с выбранным предметом в руке без RayCast блока
        /// </summary>
        public virtual void PacketUseItem(PacketC05UseItem packet)
        {
            // Нам нужен предмет
            ItemStack itemStack = Inventory.GetCurrentItem();
            if (itemStack != null)
            {
                if (packet.IsSecond)
                {
                    // Вспомогательное взаимодействие предмета
                    itemStack.Item.OnUseSecond(itemStack, this, packet.Number);
                    
                }
                else
                {
                    // Взаимодействие предмета
                    itemStack.Item.OnUseAction(itemStack, this);
                }
            }
        }


        /// <summary>
        /// Пакет урона предмета в руке
        /// </summary>
        public virtual void PacketDamageItem(PacketC06DamageItem packet)
        {
            ItemStack stack = packet.IsLeft ? Inventory.GetCurrentLeftItem()
                   : Inventory.GetCurrentItem();
            stack?.DamageItemToolNotAttempt(this, packet.Damage, packet.IsLeft);
        }


        /// <summary>
        /// Пакет: Игрок копает / ломает
        /// </summary>
        public virtual void PacketPlayerDigging(PacketC07PlayerDigging packet)
        {
            //Console.WriteLine("Digging " + packet.Digging + " " + packet.GetBlockPos() + " Pr:" + packet.Process);
            // Временно!
            // Уничтожение блока
            WorldServer worldServer = GetWorldServer();
            BlockState blockState = worldServer.GetBlockState(packet.GetBlockPos());
            if (packet.Digging == PacketC07PlayerDigging.EnumDigging.Destroy)
            {
                BlockBase block = blockState.GetBlock();
                if (worldServer.SetBreakBlock(packet.GetBlockPos(), this)
                    && IsDropBreakingBlock())
                {
                    block.DropBlockAsItem(worldServer, this, packet.GetBlockPos(), blockState);
                }
                //worldServer.MarkBlockForUpdate(packet.GetBlockPos().X, packet.GetBlockPos().Y, packet.GetBlockPos().Z);
                //pause = entityPlayer.PauseTimeBetweenBlockDestruction();
            }
            else if (packet.Digging == PacketC07PlayerDigging.EnumDigging.Hit)
            {
                _HitBlock(packet.GetBlockPos());
            }
            else if (packet.Digging == PacketC07PlayerDigging.EnumDigging.ProcessDestroy)
            {
                worldServer.SetBlockDestroy(packet.GetBlockPos(), (byte)((packet.Process & 15) | 96));
               // worldServer.PlaySound(2, packet.GetBlockPos().ToVector3Center(), 1, 1, Id);
            }
            else
            {
                ItemStack itemStack = Inventory.GetCurrentItem();
                if (itemStack != null)
                {
                    int id = Ce.Entities.IndexItem;
                    if (id > 0)
                    {
                        // for (int i = 0; i < 10; i++)
                        {
                            EntityBase entity = Ce.Entities.CreateEntityServer((ushort)id, worldServer);
                            if (entity is EntityItem entityItem)
                            {
                                entityItem.InitRun(this, 0);
                                entityItem.SetEntityItemStack(itemStack);
                            }
                            worldServer.SpawnEntityInWorld(entity);
                        }
                    }
                }
                /*
                // TODO::2025-02-10 Временно спавн моба
                for (int i = 0; i < 1; i++)
                {
                    idBox = 2;
                    int id = _server.Worlds.GetDebugIndex(idBox);
                    if (id == -1)
                    {
                        return;
                    }
                    try
                    {
                        //TODO::2025-06-04 Спавн сущности на сервере, продумать удобным!!!
                        // Для сервера
                        idItem = Inventory.GetCurrentIndex();
                        EntityBase entity = Ce.Entities.CreateEntityServer((ushort)id, world.Collision);
                        if (entity is EntityItem entityItem)
                        {
                            entityItem.InitRun(this, i);
                            entityItem.SetEntityItemStack(new ItemStack(Ce.Items.ItemObjects[idItem], 1));
                            idItem++;
                            if (idItem > 3)
                            {
                                idItem = 0;
                                idBox++;
                            }
                        }
                        else idBox++;
                        if (idBox > 2) idBox = 0;
                        if (entity is EntityThrowable entityThrowable) entityThrowable.InitRun(this, i);
                        entity.SetEntityId(_server.LastEntityId());
                        world.SpawnEntityInWorld(entity);
                    }
                    catch (Exception ex)
                    {
                        return;
                    }
                }*/
            }
        }

        /// <summary>
        /// Пакет: Установки или взаимодействия с блоком
        /// </summary>
        public virtual void PacketPlayerBlockPlacement(PacketC08PlayerBlockPlacement packet)
        {
            if (packet.Put)
            {
                // Нам нужен предмет
                ItemStack itemStack = Inventory.GetCurrentItem();
                if (itemStack != null)
                {
                    BlockPos blockPos = packet.GetBlockPos();
                    // Установить блок который в руке, если блок в досягаемости
                    if (!_IsReachable(blockPos)
                        || !itemStack.Item.OnItemOnBlockPlacement(itemStack, this, blockPos, packet.Side,
                        packet.Facing, packet.Replaceable, RotationYaw))
                    {
                        // Если ты не можешь его установить, надо отправить текущему клиенту откат блока
                        if (packet.Replaceable && !_worldServer.GetBlockState(blockPos).GetBlock().IsReplaceable)
                        {
                            blockPos = blockPos.Offset(packet.Side);
                        }
                        SendPacket(new PacketS23BlockChange(_worldServer.GetChunk(blockPos), blockPos));
                    }
                }
            }
            else
            {
                // Активация выбранного блока, если блок в досягаемости
                BlockPos blockPos = packet.GetBlockPos();
                if (_IsReachable(blockPos))
                {
                    _worldServer.GetBlockState(blockPos).GetBlock()
                        .OnBlockActivated(this, blockPos, packet.Side, packet.Facing);
                }
            }
        }

        /// <summary>
        /// Наибольшее расстояние от глаз игрока до центра блока, с которым сервер разрешает действие:
        /// луч клиента 8 блоков, плюс полдиагонали блока и запас на движение игрока между тактами
        /// </summary>
        private const float _ReachServer = 12f;

        /// <summary>
        /// [ПОВЕДЕНИЕ] Блок в досягаемости игрока (known-issues п. 1): в оригинале сервер не проверял
        /// расстояние до блока из пакета клиента
        /// </summary>
        /// <summary>
        /// [ПОВЕДЕНИЕ] Удар по блоку предметом руки действия: часть прочности, при полном счёте блок ломается
        /// с выпадением; предмет изнашивается за каждый удар
        /// </summary>
        private void _HitBlock(BlockPos blockPos)
        {
            if (IsSpectator() || !_IsReachable(blockPos)) return;
            WorldServer worldServer = GetWorldServer();
            BlockState blockState = worldServer.GetBlockState(blockPos);
            if (blockState.IsAir()) return;
            BlockBase block = blockState.GetBlock();
            BlockPos pos = block.ShiftPosition(blockPos, blockState);
            if (!pos.Equals(blockPos))
            {
                blockState = worldServer.GetBlockState(pos);
                block = blockState.GetBlock();
            }
            ItemStack stack = Inventory.GetCurrentItem();
            float acceleration = stack != null ? stack.Item.DigAcceleration(block, this)
                : (CanHitBlock(block) ? 1 : 0);
            if (acceleration <= 0) return;
            // [ПОВЕДЕНИЕ] Сила ускоряет добычу, удар по блоку даёт опыт силы
            float need = (int)(block.Hardness * acceleration * Attributes.GetStrengthDig());
            if (block.Hardness > 0) Attributes.Add(this, EnumAttribute.Strength);
            float strength = stack != null ? stack.Item.DigStrength(block, this) : 1;
            if (block.Hardness <= 0 || CreativeMode || worldServer.BlockHits.Hit(worldServer, pos, need, strength))
            {
                if (worldServer.SetBreakBlock(pos, this) && IsDropBreakingBlock())
                {
                    block.DropBlockAsItem(worldServer, this, pos, blockState);
                }
            }
            if (stack != null) ItemWear.DamageHeld(this, 1);
        }

        /// <summary>
        /// Такт сервера начала замаха правой и левой рукой (0 — замаха нет)
        /// </summary>
        private readonly uint[] _throwStart = new uint[2];

        /// <summary>
        /// [ПОВЕДЕНИЕ] Управление руками: перекладывание и выброс — инвентарь, замах и бросок — здесь
        /// </summary>
        public void PacketHandControl(PacketC0CHandControl packet)
        {
            int hand = packet.Left ? 1 : 0;
            uint tick = _server.TickCounterGlobal;
            if (packet.Action == PacketC0CHandControl.EnumAction.Give)
            {
                _GiveItem(packet.Target, packet.Left);
                return;
            }
            if (packet.Action == PacketC0CHandControl.EnumAction.Ignite)
            {
                if (IsSpectator() || Inventory.HandBusy(packet.Left)) return;
                ItemStack target = packet.Left ? Inventory.GetCurrentLeftItem() : Inventory.GetCurrentRightItem();
                ItemStack lighter = packet.Left ? Inventory.GetCurrentRightItem() : Inventory.GetCurrentLeftItem();
                if (target != null && lighter != null) target.Item.OnIgnite(target, this, lighter, packet.Left);
                return;
            }
            if (packet.Action == PacketC0CHandControl.EnumAction.ThrowBegin)
            {
                _throwStart[hand] = tick == 0 ? 1 : tick;
                return;
            }
            if (packet.Action == PacketC0CHandControl.EnumAction.ThrowEnd)
            {
                uint start = _throwStart[hand];
                _throwStart[hand] = 0;
                if (start == 0 || IsSpectator() || Inventory.HandBusy(packet.Left)) return;
                Inventory.HandLeft = packet.Left;
                try
                {
                    ItemStack stack = Inventory.GetCurrentItem();
                    if (stack == null || !stack.Item.Throwable) return;
                    float charge = Math.Min(1f, (tick - start) / (float)stack.Item.ThrowCharge);
                    float power = stack.Item.ThrowMin + (stack.Item.ThrowMax - stack.Item.ThrowMin) * charge;
                    // [ПОВЕДЕНИЕ] Бросок тратит выносливость, без неё слабее
                    power *= StaminaFactor(StaminaAction.Throw);
                    if (stack.Item.OnThrow(stack, this, power) && !CreativeMode) Inventory.DecrCurrentItem(1);
                }
                finally
                {
                    Inventory.HandLeft = false;
                }
                return;
            }
            (Inventory as InventoryPlayer)?.ServerHandControl(packet);
        }

        /// <summary>
        /// [ПОВЕДЕНИЕ] Такт сервера конца фитиля подожжённого предмета в руке (0 — нет) и рука
        /// </summary>
        public uint FuseEnd;

        /// <summary>
        /// [ПОВЕДЕНИЕ] Клетка света предмета в руке (HandLight) или null
        /// </summary>
        private BlockPos? _handLightPos;
        public bool FuseLeft;

        /// <summary>
        /// Фитиль догорел: предмет в той руке получает OnFuseEnd
        /// </summary>
        private void _UpdateFuse()
        {
            if (FuseEnd == 0 || _server.TickCounterGlobal < FuseEnd) return;
            FuseEnd = 0;
            Inventory.HandLeft = FuseLeft;
            try
            {
                ItemStack stack = Inventory.GetCurrentItem();
                stack?.Item.OnFuseEnd(stack, this);
            }
            finally
            {
                Inventory.HandLeft = false;
            }
        }

        /// <summary>
        /// [ПОВЕДЕНИЕ] Отдать один предмет руки игроку рядом (до 4 блоков); не влезло — остаётся у себя
        /// </summary>
        private void _GiveItem(int target, bool left)
        {
            if (IsSpectator() || CreativeMode) return;
            if (GetWorldServer().LoadedEntityList.Get(target) is not PlayerServer receiver || receiver == this
                || receiver.IsDead) return;
            float dx = receiver.PosX - PosX, dy = receiver.PosY - PosY, dz = receiver.PosZ - PosZ;
            if (dx * dx + dy * dy + dz * dz > 16) return;
            Inventory.HandLeft = left;
            try
            {
                ItemStack stack = Inventory.GetCurrentItem();
                if (stack == null) return;
                ItemStack one = stack.Copy(1);
                if (receiver.Inventory.AddItemStackToInventory(one)) Inventory.DecrCurrentItem(1);
            }
            finally
            {
                Inventory.HandLeft = false;
            }
        }

        private bool _IsReachable(BlockPos blockPos)
        {
            float x = blockPos.X + .5f - PosX;
            float y = blockPos.Y + .5f - (PosY + GetEyeHeight());
            float z = blockPos.Z + .5f - PosZ;
            return x * x + y * y + z * z <= _ReachServer * _ReachServer;
        }

        /// <summary>
        /// Пакет: выбранный слот у игрока
        /// </summary>
        public void PacketHeldItemChange(PacketC09HeldItemChange packet)
        {
            // Тут нужна проверка слота который был в руке на сервере
            Inventory.ServerHeldItemChange();
            if (Inventory.SetCurrentIndex(packet.SlotId))
            {
                (Inventory as InventoryPlayer)?.ServerCheckTwoHands();
                MarkPlayerActive();
            }
            else
            {
                _server.Log.Server(Srl.UnacceptablePortableItem, UUID, Login);
            }
        }
            //=> GetWorld().Tracker.SendToAllTrackingEntity(this, new PacketS0BAnimation(Id, packet.Animation));


        /// <summary>
        /// Пакет: анимации игрока
        /// </summary>
        public void PacketPlayerAnimation(PacketC0APlayerAnimation packet)
            => GetWorldServer().Tracker.SendToAllTrackingEntity(Id, new PacketS0BAnimation(Id, packet));

        /// <summary>
        /// Пакет: кликов по окну и контролам
        /// </summary>
        public virtual void PacketClickWindow(PacketC0EClickWindow packet) { }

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
        }

        /// <summary>
        /// Пакет: Параметры игрока
        /// </summary>
        public void PacketPlayerSetting(PacketC15PlayerSetting packet)
        {
            SetUserSkin(packet.UserSkin);
            if (packet.OverviewChunk == OverviewChunk) return;
            SetOverviewChunk(packet.OverviewChunk);
            // Изменён обзор корректировка трекеров сущностей
            _flagOverviewChunkChanged = true;
        }
        
        /// <summary>
        /// Пакет: Подтверждение фрагментов
        /// </summary>
        public void PacketAcknowledgeChunks(PacketC20AcknowledgeChunks packet)
        {
            //" dbs:" + _desiredBatchSize;
            if (packet.IsLoad)
            {
                // Желаемое количество при передаче по сети
                _batchSizeReceive = Sundry.RecommendedQuantityBatch(packet.Time,
                packet.Quantity, _batchSizeReceive, Ce.MaxDesiredBatchSize, Ce.MaxBatchChunksTimeUnpack);
                //server.Log.Log("bsr:" + _batchSizeReceive + " T:" + packet.Time);
            }
            else
            {
                // Желаемое количество при распаковке на клиенте
                _batchSizeUnpack = Sundry.RecommendedQuantityBatch(packet.Time,
                packet.Quantity, _batchSizeUnpack, Ce.MaxDesiredBatchSize, Ce.MaxBatchChunksTimeUnpack);
                //server.Log.Log("bsu:" + _batchSizeUnpack + " T:" + packet.Time);
            }
            // Минимальное используем
            _desiredBatchSize = Mth.Min(_batchSizeReceive, _batchSizeUnpack);
        }

        #endregion

        #region JoinLeftGame

        /// <summary>
        /// Пройдены все проверки, отправляем нужные пакеты игроку
        /// </summary>
        public void JoinGame()
        {
            // Id игрока
            SendPacket(new PacketS03JoinGame(Id, UUID));
            // Информацию о мире в каком игрок находиться
            SendPacket(new PacketS07RespawnInWorld(IdWorld, GetWorldServer().Settings));
            // Отправить пакет данных погоды
            GetWorldServer().Settings.Environment.JoinWorld(this);
            // Местоположение игрока
            SendPacket(new PacketS08PlayerPosLook(PosX, PosY, PosZ, RotationYaw, RotationPitch));
            // Передаём весь инвентарь
            SendPacket(new PacketS30WindowItems(true, Inventory.GetAll()));
            // Атрибуты игрока
            SendPlayerAbilities();
            // [ПОВЕДЕНИЕ] Опыт атрибутов и точки навигатора
            SendPacket(Attributes.ToPacket());
            if (Navigator != null) SendPacket(Navigator.ToPacket());

            // И другие пакеты, такие как позиция и инвентарь и прочее


            // Вносим в менеджер фрагментов игрока
            GetWorldServer().Fragment.AddAnchor(this);

            // Установленный перемещенный якорь
            MountedMovedAnchor();
        }

        /// <summary>
        /// Игрок покидает игру
        /// </summary>
        public void LeftGame()
        {
            GetWorldServer().Fragment.RemoveAnchor(this);
            // Сохраняем
            WriteToFile();
        }

        #endregion

        #region World

        /// <summary>
        /// Объект сетевого мира, существует только у сущностей на сервере
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override WorldServer GetWorldServer()
        {
            //if (_worldServer == null)
            //{
            //    _worldServer = _server.Worlds.GetWorld(IdWorld);
            //}
            return _worldServer;
        }

        /// <summary>
        /// Определить мир, при старте сингл
        /// </summary>
        public void DefineWorld()
        {
            _worldServer = _server.Worlds.GetWorld(IdWorld);
        }

        /// <summary>
        /// Начало смены мира, передаём новый id мира
        /// </summary>
        public void ChangeWorldBegin(byte newIdWorld)
        {
            if (IdWorld != newIdWorld)
            {
                // Выходим с мира
                GetWorldServer().RemovePlayerInWorldForNextWorld(this);
                // Устанавливаем флаги для нового мира
                _flagChangeWorld = true;
                _idChangeWorld = newIdWorld;
                // Количество тактов до перехода в другой мир,
                // нужны для выгрузки из старого. Причина разных потоков
                _changeWorldCounter = 10;
            }
        }

        /// <summary>
        /// Провера окончании смены мира, если имеется, переходим
        /// </summary>
        public void ChangeWorldEnd()
        {
            if (_flagChangeWorld)
            {
                if (--_changeWorldCounter == 0)
                {
                    _flagChangeWorld = false;
                    // Смена id мира
                    IdWorld = _idChangeWorld;
                    _worldServer = _server.Worlds.GetWorld(IdWorld);
                    SendPacket(new PacketS07RespawnInWorld(IdWorld, GetWorldServer().Settings));
                    // Отправить пакет данных погоды
                    GetWorldServer().Settings.Environment.JoinWorld(this);
                    // Вносим в менеджер фрагментов игрока
                    IsDead = false;
                    GetWorldServer().PlayerForNextWorld(this);
                    // Установленный перемещенный якорь
                    MountedMovedAnchor();
                }
            }
        }

        #endregion

        #region WriteRead

        /// <summary>
        /// Записать данные игрока в файл
        /// </summary>
        public void WriteToFile()
        {
            GameFile.CheckPath(_server.Settings.PathPlayers);
            TagCompound nbt = new TagCompound();
            _WriteToNBT(nbt);
            NBTTools.WriteToFile(nbt, _pathName, true);
        }

        /// <summary>
        /// Прочесть данные игрока с файла, возращает true если файл существола
        /// </summary>
        public bool ReadFromFile()
        {
            if (File.Exists(_pathName))
            {
                try
                {
                    TagCompound nbt = NBTTools.ReadFromFile(_pathName, true);
                    ReadFromNBT(nbt);
                    return true;
                }
                catch
                {
                    return false;
                }
            }
            return false;
        }

        #endregion

        #region NBT

        protected override void _WriteToNBT(TagCompound nbt)
        {
            base._WriteToNBT(nbt);
            nbt.SetString("Token", Token);
            nbt.SetLong("TimesExisted", (long)TimesExisted);
            nbt.SetByte("IdWorld", IdWorld);
            nbt.SetBool("CreativeMode", CreativeMode);
            nbt.SetBool("NoClip", NoClip);
            nbt.SetBool("AllowFlying", AllowFlying);
            nbt.SetBool("DisableDamage", DisableDamage);
            nbt.SetBool("Invisible", IsSpectator());
            nbt.SetBool("Sneak", IsSneaking());
            // [ПОВЕДЕНИЕ] Атрибуты и точки навигатора
            Attributes.WriteToNBT(nbt);
            Navigator?.WriteToNBT(nbt);
        }

        public override void ReadFromNBT(TagCompound nbt)
        {
            base.ReadFromNBT(nbt);
            Token = nbt.GetString("Token");
            TimesExisted = nbt.GetLong("TimesExisted");
            IdWorld = nbt.GetByte("IdWorld");
            CreativeMode = nbt.GetBool("CreativeMode");
            NoClip = nbt.GetBool("NoClip");
            AllowFlying = nbt.GetBool("AllowFlying");
            DisableDamage = nbt.GetBool("DisableDamage");
            SetSpectator(nbt.GetBool("Invisible"));
            SetSneaking(nbt.GetBool("Sneak"));
            // [ПОВЕДЕНИЕ] Атрибуты и точки навигатора
            Attributes.ReadFromNBT(nbt);
            Navigator?.ReadFromNBT(nbt);
        }

        #endregion

        #region ChunkAddRemove

        /// <summary>
        /// Добавить игрока в конкретный чанк для клиента
        /// </summary>
        public void AddChunkClient(int chunkPosX, int chunkPosY)
            => _clientChunks.Add(new ChunkPosition(chunkPosX, chunkPosY));

        /// <summary>
        /// Удалить игрока из конкретного чанка для клиента
        /// </summary>
        public void RemoveChunkClient(int chunkPosX, int chunkPosY)
        {
            _clientChunks.Remove(chunkPosX, chunkPosY);
            SendPacket(new PacketS21ChunkData(chunkPosX, chunkPosY));
        }

        #endregion

        #region Anchor

        /// <summary>
        /// Проверить имеется ли чанк в загрузке (loadingChunksSort)
        /// </summary>
        public bool IsLoadingChunks(int x, int y)
            => _loadingChunksSort.Contains(Conv.ChunkXyToIndex(x, y));

        /// <summary>
        /// Возвращает имеется ли хоть один чанк для загрузки
        /// </summary>
        public bool CheckLoadingChunks() => _loadingChunksSort.Count > 0;

        /// <summary>
        /// Вернуть координаты чанка для загрузки
        /// </summary>
        public ulong ReturnChunkForLoading()
        {
            ulong index = _loadingChunksSort.GetLast();
            _loadingChunksSort.RemoveLast();
            int x = Conv.IndexToChunkX(index);
            int y = Conv.IndexToChunkY(index);
            _loadingChunks.Remove(x, y);
            return index;
        }

        /// <summary>
        /// Добавить якорь в конкретный чанк
        /// </summary>
        /// <param name="chunkPosX">Позиция X чанка</param>
        /// <param name="chunkPosY">Позиция Y чанка</param>
        public void AddChunk(int chunkPosX, int chunkPosY)
            => _loadingChunks.Add(new ChunkPosition(chunkPosX, chunkPosY));

        /// <summary>
        /// Удалить якорь из конкретного чанка
        /// </summary>
        /// <param name="chunkPosX">Позиция X чанка</param>
        /// <param name="chunkPosY">Позиция Y чанка</param>
        public void RemoveChunk(int chunkPosX, int chunkPosY)
            => _loadingChunks.Remove(chunkPosX, chunkPosY);

        /// <summary>
        /// Установленный перемещенный якорь
        /// </summary>
        public void MountedMovedAnchor()
        {
            _UpOverviewChunkPrev();
            ChunkPosManagedX = ChunkPositionX;
            ChunkPosManagedZ = ChunkPositionZ;
            _FilterChunkLoadQueueRevers();
        }

        /// <summary>
        /// Изменение обзора,
        /// </summary>
        public bool IsChangeOverview() => OverviewChunk != OverviewChunkPrev;

        /// <summary>
        /// Необходимо ли смещение?
        /// </summary>
        public bool IsAnOffsetNecessary() 
            => ChunkPositionX != ChunkPosManagedX || ChunkPositionZ != ChunkPosManagedZ;

        /// <summary>
        /// Фильтрация очереди загрузки фрагментов от центра к краю (реверс)
        /// </summary>
        private void _FilterChunkLoadQueueRevers()
        {
            // Реверс спирали
            _loadingChunksSort.Clear();
            _clientChunksSort.Clear();
            int x, y, i, i2, i3;
            bool isClient = false;
            int overviewClient = OverviewChunk;
            int overview = FragmentManager.GetActiveRadiusAddServer(OverviewChunk, this);

            for (i = overview; i > 0; i--)
            {
                if (!isClient && i <= overviewClient)
                {
                    isClient = true;
                }
                i2 = ChunkPosManagedX - i;
                i3 = ChunkPosManagedX + i;
                y = i + ChunkPosManagedZ;
                for (x = i2; x <= i3; x++)
                {
                    if (_loadingChunks.Contains(x, y)) _loadingChunksSort.Add(Conv.ChunkXyToIndex(x, y));
                    if (isClient && _clientChunks.Contains(x, y)) _clientChunksSort.Add(Conv.ChunkXyToIndex(x, y));
                }
                y = ChunkPosManagedZ - i;
                for (x = i2; x <= i3; x++)
                {
                    if (_loadingChunks.Contains(x, y)) _loadingChunksSort.Add(Conv.ChunkXyToIndex(x, y));
                    if (isClient && _clientChunks.Contains(x, y)) _clientChunksSort.Add(Conv.ChunkXyToIndex(x, y));
                }
                i2 = ChunkPosManagedZ - i + 1;
                i3 = ChunkPosManagedZ + i - 1;
                x = i + ChunkPosManagedX;
                for (y = i2; y <= i3; y++)
                {
                    if (_loadingChunks.Contains(x, y)) _loadingChunksSort.Add(Conv.ChunkXyToIndex(x, y));
                    if (isClient && _clientChunks.Contains(x, y)) _clientChunksSort.Add(Conv.ChunkXyToIndex(x, y));
                }
                x = ChunkPosManagedX - i;
                for (y = i2; y <= i3; y++)
                {
                    if (_loadingChunks.Contains(x, y)) _loadingChunksSort.Add(Conv.ChunkXyToIndex(x, y));
                    if (isClient && _clientChunks.Contains(x, y)) _clientChunksSort.Add(Conv.ChunkXyToIndex(x, y));
                }
            }
            // Позиция где стоит игрок
            if (_loadingChunks.Contains(ChunkPosManagedX, ChunkPosManagedZ))
            {
                _loadingChunksSort.Add(Conv.ChunkXyToIndex(ChunkPosManagedX, ChunkPosManagedZ));
            }
            if (isClient && _clientChunks.Contains(ChunkPosManagedX, ChunkPosManagedZ))
            {
                _clientChunksSort.Add(Conv.ChunkXyToIndex(ChunkPosManagedX, ChunkPosManagedZ));
            }
        }

        #endregion

        #region Drop

        /// <summary>
        /// Добавляет стек предметов в инвентарь, если это невозможно заспавнит предмет рядом
        /// </summary>
        public override void AddItemStackToInventory(ItemStack itemStack)
        {
            if (itemStack != null)
            {
                if (!Inventory.AddItemStackToInventory(itemStack))
                {
                    // Дропаем предмет
                    DropItem(itemStack, true, false);
                }
            }
        }

        /// <summary>
        /// Дропнуть предмет от сущности. Server
        /// </summary>
        /// <param name="itemStack">Стак предмета</param>
        /// <param name="inFrontOf">Флаг перед собой</param>
        /// <param name="longAway">Далеко бросить от себя</param>
        public override void DropItem(ItemStack itemStack, bool inFrontOf, bool longAway)
        {
            WorldServer worldServer = GetWorldServer();
            if (worldServer != null)
            {
                EntityBase entity = Ce.Entities.CreateEntityServer(Ce.Entities.IndexItem, worldServer);
                if (entity is EntityItem entityItem)
                {
                    entityItem.SetEntityItemStack(itemStack);
                }
                worldServer.EntityDropsEntityInWorld(this, entity, inFrontOf, longAway);
            }
        }

        #endregion

        /// <summary>
        /// Получить время в милисекундах с сервера
        /// </summary>
        protected override long _Time() => _server.Time();

        /// <summary>
        /// Получить объект мира
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override WorldBase GetWorld() => _worldServer;

        /// <summary>
        /// Получить хэш по строке
        /// </summary>
        public static string GetHash(string input)
        {
            MD5 md5 = MD5.Create();
            byte[] hash = md5.ComputeHash(Encoding.UTF8.GetBytes(input));
            return BitConverter.ToString(hash).Replace("-", string.Empty).ToLower();
        }

        public override string ToString() => Login + " Lc:" 
            + _loadingChunks.ToString() + " Cc:" + _clientChunks.ToString() 
            + " dbs:" + _desiredBatchSize;
    }
}
