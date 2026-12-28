using Mvk.Engine.World.Block;
using Mvk.Game.Entity.List;
using Mvk.Game.Entity.Inventory;
using Mvk.Engine.Item.List;
using Mvk.Engine.Item;
using Mvk.Engine.Entity.List;
using System.Globalization;
using Mvk.Engine;
using Mvk.Engine.Command;
using Mvk.Engine.Entity;
using Mvk.Engine.Entity.Player;
using Mvk.Engine.Games;
using Mvk.Engine.Realms;
using Mvk.Engine.World;
using Mvk.Game.Entity;
using Mvk.Game.Games;

namespace Mvk.Desktop
{
    /// <summary>
    /// Серверный мод Малювек с отладочными командами хоста. Включается только ключом --cmd
    /// (снимки и проверка рендера без человека), в обычной игре команд нет.
    /// </summary>
    /// <summary>
    /// [ПОВЕДЕНИЕ] Мод сервера хоста ПК: стартовый набор предметов (/kit)
    /// </summary>
    internal class GameModServerKit : GameModServerMvk
    {
        public override void InitCommand(ManagerCommand managerCommand)
        {
            base.InitCommand(managerCommand);
            managerCommand.Registration(new CommandKit(Server));
        }
    }

    internal sealed class GameModServerDebug : GameModServerKit
    {
        public override void InitCommand(ManagerCommand managerCommand)
        {
            base.InitCommand(managerCommand);
            managerCommand.Registration(new CommandSummon(Server));
            managerCommand.Registration(new CommandSpawning(Server));
            managerCommand.Registration(new CommandThrow(Server));
            managerCommand.Registration(new CommandHealth(Server));
            managerCommand.Registration(new CommandWear(Server));
            managerCommand.Registration(new CommandHurt(Server));
            managerCommand.Registration(new CommandSetBlock(Server));
            managerCommand.Registration(new CommandHold(Server));
            managerCommand.Registration(new CommandAttribute(Server));
            managerCommand.Registration(new CommandAttack(Server));
            managerCommand.Registration(new CommandBlock(Server));
            managerCommand.Registration(new CommandUse(Server));
            managerCommand.Registration(new CommandPut(Server));
        }
    }

    /// <summary>
    /// /spawning on|off — включить или выключить периодический спавн врагов (EnemySpawner)
    /// </summary>
    internal sealed class CommandSpawning : CommandBase
    {
        public CommandSpawning(GameServer server) : base(server) => Name = "spawning";

        public override string UseCommand(CommandSender sender)
        {
            string[] p = sender.GetCommandParams();
            if (p.Length > 0) Mvk.Game.Entity.EnemySpawner.Enabled = p[0] != "off";
            return "spawning: " + (Mvk.Game.Entity.EnemySpawner.Enabled ? "on" : "off");
        }
    }

    /// <summary>
    /// /summon [количество] [расстояние] [Chicken|Zombie|Bandit]: поставить мобов перед игроком (по направлению взгляда)
    /// </summary>
    internal sealed class CommandSummon : CommandBase
    {
        public CommandSummon(GameServer server) : base(server) => Name = "summon";

        public override string UseCommand(CommandSender sender)
        {
            PlayerServer player = sender.GetPlayer();
            if (player == null) return ChatStyle.Red + "summon: нет игрока";
            string[] p = sender.GetCommandParams();
            int count = p.Length > 0 ? int.Parse(p[0], CultureInfo.InvariantCulture) : 1;
            float distance = p.Length > 1 ? float.Parse(p[1], CultureInfo.InvariantCulture) : 4f;
            ushort id = p.Length < 3 ? EntitiesRegMvk.ChickenId : p[2] switch
            {
                "Zombie" => EntitiesRegMvk.ZombieId,
                "Bandit" => EntitiesRegMvk.BanditId,
                _ => EntitiesRegMvk.ChickenId
            };
            WorldServer world = player.GetWorldServer();
            float sin = System.MathF.Sin(player.RotationYaw);
            float cos = System.MathF.Cos(player.RotationYaw);
            for (int i = 0; i < count; i++)
            {
                // Ряд поперёк взгляда, шаг 1.5 блока
                float side = (i - (count - 1) / 2f) * 1.5f;
                EntityBase entity = Ce.Entities.CreateEntityServer(id, world);
                entity.PosX = player.PosX + sin * distance + cos * side;
                entity.PosZ = player.PosZ - cos * distance + sin * side;
                entity.PosY = world.GetHeightMap((int)System.MathF.Floor(entity.PosX), (int)System.MathF.Floor(entity.PosZ));
                world.SpawnEntityInWorld(entity);
            }
            return "";
        }
    }

    /// <summary>
    /// /throw псевдоним [сила] [aim|-] [сущность]: бросить предмет снарядом от игрока (проверка EntityProjectile),
    /// aim — прямо в ближайшего моба, сущность — снаряд в реестре (например Dynamite)
    /// </summary>
    internal sealed class CommandThrow : CommandBase
    {
        public CommandThrow(GameServer server) : base(server) => Name = "throw";

        public override string UseCommand(CommandSender sender)
        {
            PlayerServer player = sender.GetPlayer();
            if (player == null) return ChatStyle.Red + "throw: нет игрока";
            string[] p = sender.GetCommandParams();
            if (p.Length == 0) return ChatStyle.Red + "throw: нужен псевдоним предмета";
            float power = p.Length > 1 ? float.Parse(p[1], CultureInfo.InvariantCulture) : 1f;
            for (int i = 0; i < Ce.Items.ItemAlias.Length; i++)
            {
                if (Ce.Items.ItemAlias[i] == p[0])
                {
                    EntityProjectile? projectile = EntityProjectile.Throw(player, new ItemStack(Ce.Items.ItemObjects[i], 1), power,
                        p.Length > 3 ? p[3] : EntityProjectile.Alias);
                    if (projectile != null && p.Length > 2 && p[2] == "aim") _Aim(player, projectile, power);
                    return "";
                }
            }
            return ChatStyle.Red + "throw: нет предмета " + p[0];
        }

        /// <summary>
        /// Направить снаряд прямо в ближайшую живую сущность (не игрока): проверка попадания без прицеливания
        /// </summary>
        private static void _Aim(PlayerServer player, EntityProjectile projectile, float power)
        {
            WorldServer world = player.GetWorldServer();
            EntityLiving? target = null;
            float best = float.MaxValue;
            for (int i = 0; i < world.LoadedEntityList.Count; i++)
            {
                if (world.LoadedEntityList.GetAt(i) is EntityLiving living && living is not PlayerServer)
                {
                    float dx = living.PosX - projectile.PosX, dz = living.PosZ - projectile.PosZ;
                    float d = dx * dx + dz * dz;
                    if (d < best) { best = d; target = living; }
                }
            }
            if (target == null) return;
            float tx = target.PosX - projectile.PosX;
            float len0 = System.MathF.Sqrt(tx * tx + (target.PosZ - projectile.PosZ) * (target.PosZ - projectile.PosZ));
            float ty = target.PosY + target.Size.GetHeight() * .5f - projectile.PosY + len0 * len0 * .004f;
            float tz = target.PosZ - projectile.PosZ;
            float len = System.MathF.Sqrt(tx * tx + ty * ty + tz * tz);
            float speed = 1.4f * power;
            projectile.Physics.MotionX = tx / len * speed;
            projectile.Physics.MotionY = ty / len * speed + .1f;
            projectile.Physics.MotionZ = tz / len * speed;
        }
    }

    /// <summary>
    /// /hp: напечатать в консоль здоровье живых сущностей мира, кроме игроков
    /// </summary>
    internal sealed class CommandHealth : CommandBase
    {
        public CommandHealth(GameServer server) : base(server) => Name = "hp";

        public override string UseCommand(CommandSender sender)
        {
            PlayerServer player = sender.GetPlayer();
            if (player == null) return "";
            WorldServer world = player.GetWorldServer();
            ItemStack held = player.Inventory.GetCurrentItem();
            if (held != null) System.Console.WriteLine($"held {held.Item.Alias} износ {held.ItemDamaged}/{held.Item.MaxDamage}");
            if (player is PlayerBase pb) System.Console.WriteLine($"vitals hp {pb.GetHealth()} st {pb.GetStamina()}");
            { int hostiles = 0; for (int i = 0; i < world.LoadedEntityList.Count; i++) if (world.LoadedEntityList.GetAt(i) is Mvk.Game.Entity.List.EntityHostileMvk) hostiles++; System.Console.WriteLine($"hostiles {hostiles} spawning {Mvk.Game.Entity.EnemySpawner.Enabled}"); }
            ItemStack? left = player.Inventory.GetCurrentLeftItem();
            { var sb = new System.Text.StringBuilder("inv"); for (int i = 0; i < 55; i++) { var s = player.Inventory.GetStackInSlot(i); if (s != null) sb.Append($" {i}:{s.Item.Alias}x{s.Amount}m{s.Met}"); } System.Console.WriteLine(sb); }
            int drops = 0;
            for (int i = 0; i < world.LoadedEntityList.Count; i++) if (world.LoadedEntityList.GetAt(i) is EntityItem) drops++;
            int bullets = 0;
            for (int i = 0; i < 55; i++) if (player.Inventory.GetStackInSlot(i)?.Item.Alias == "Bullet") bullets += player.Inventory.GetStackInSlot(i).Amount;
            System.Console.WriteLine($"bullets {bullets} met {held?.Met ?? 0} s0met {player.Inventory.GetStackInSlot(0)?.Met ?? 0} s1met {player.Inventory.GetStackInSlot(1)?.Met ?? 0}");
            System.Console.WriteLine($"hands right {held?.Item.Alias ?? "-"} x{held?.Amount ?? 0} left {left?.Item.Alias ?? "-"} x{left?.Amount ?? 0} износ {left?.ItemDamaged ?? 0} drops {drops} s0 {player.Inventory.GetStackInSlot(0)?.Item.Alias} s1 {player.Inventory.GetStackInSlot(1)?.Item.Alias} x{player.Inventory.GetStackInSlot(1)?.Amount ?? 0} s2 {player.Inventory.GetStackInSlot(2)?.Item.Alias}");
            for (int i = 0; i < world.LoadedEntityList.Count; i++)
            {
                if (world.LoadedEntityList.GetAt(i) is EntityLiving living && living is not PlayerServer)
                {
                    System.Console.WriteLine($"hp {living.Id}: {living.GetHealth()} dead {living.IsDead} pos {living.PosX:0.0} {living.PosY:0.0} {living.PosZ:0.0} size {living.Size.GetHeight():0.00} coll {living.CanBeCollidedWith()}");
                }
            }
            return "";
        }
    }

    /// <summary>
    /// /wear псевдоним...: надеть одежду или броню в её слот (слот одежды = карманы + ключ части тела - 1)
    /// </summary>
    internal sealed class CommandWear : CommandBase
    {
        public CommandWear(GameServer server) : base(server) => Name = "wear";

        public override string UseCommand(CommandSender sender)
        {
            if (sender.GetPlayer() is not PlayerServerMvk player) return ChatStyle.Red + "wear: нет игрока";
            foreach (string alias in sender.GetCommandParams())
            {
                for (int i = 0; i < Ce.Items.ItemAlias.Length; i++)
                {
                    if (Ce.Items.ItemAlias[i] != alias || Ce.Items.ItemObjects[i] is not ItemCloth cloth) continue;
                    for (byte key = 2; key <= InventoryPlayerMvk.ClothCount; key++)
                    {
                        if (cloth.CheckSlotClothKey(key))
                        {
                            player.InvPlayer.SetInventorySlotContents(InventoryPlayerMvk.PocketCount + key - 1, new ItemStack(cloth, 1));
                            break;
                        }
                    }
                }
            }
            return "";
        }
    }

    /// <summary>
    /// /hurt урон [высота]: нанести игроку урон атакой (высота -1 — всё тело) и напечатать здоровье до и после
    /// </summary>
    internal sealed class CommandHurt : CommandBase
    {
        public CommandHurt(GameServer server) : base(server) => Name = "hurt";

        public override string UseCommand(CommandSender sender)
        {
            PlayerServer player = sender.GetPlayer();
            if (player?.Damage == null) return "";
            string[] p = sender.GetCommandParams();
            float damage = p.Length > 0 ? float.Parse(p[0], CultureInfo.InvariantCulture) : 1f;
            float hitY = p.Length > 1 ? float.Parse(p[1], CultureInfo.InvariantCulture) : -1f;
            // третий параметр mob — удар от ближайшего моба (для щита: направление атакующего)
            EntityLiving? attacker = null;
            if (p.Length > 2 && p[2] == "mob")
            {
                WorldServer world = player.GetWorldServer();
                for (int i = 0; i < world.LoadedEntityList.Count; i++)
                {
                    if (world.LoadedEntityList.GetAt(i) is EntityLiving living && living is not PlayerServer) attacker = living;
                }
            }
            float before = player.GetHealth();
            player.Damage.OnAttack((byte)EnumDamageSource.Player, hitY, damage, attacker!);
            System.Console.WriteLine($"hurt {damage} at {hitY}: {before} -> {player.GetHealth()}");
            if (player is PlayerServerMvk mvk)
            {
                string wear = "";
                foreach (byte key in new byte[] { 2, 4, 6, 8 })
                {
                    ItemStack cloth = mvk.InvPlayer.GetStackInSlot(InventoryPlayerMvk.PocketCount + key - 1);
                    wear += cloth == null ? " -" : $" {cloth.Item.Alias} {cloth.ItemDamaged}/{cloth.Item.MaxDamage}";
                }
                System.Console.WriteLine("броня:" + wear);
            }
            return "";
        }
    }

    /// <summary>
    /// /setblock псевдоним [расстояние] [сбоку]: поставить блок на землю перед игроком (по взгляду), сбоку — смещение
    /// </summary>
    internal sealed class CommandSetBlock : CommandBase
    {
        public CommandSetBlock(GameServer server) : base(server) => Name = "setblock";

        public override string UseCommand(CommandSender sender)
        {
            PlayerServer player = sender.GetPlayer();
            if (player == null) return "";
            string[] p = sender.GetCommandParams();
            if (p.Length == 0) return ChatStyle.Red + "setblock: нужен псевдоним блока";
            float distance = p.Length > 1 ? float.Parse(p[1], CultureInfo.InvariantCulture) : 3f;
            float side = p.Length > 2 ? float.Parse(p[2], CultureInfo.InvariantCulture) : 0f;
            for (int i = 0; i < Ce.Blocks.BlockAlias.Length; i++)
            {
                if (Ce.Blocks.BlockAlias[i] != p[0]) continue;
                WorldServer world = player.GetWorldServer();
                float sin = System.MathF.Sin(player.RotationYaw), cos = System.MathF.Cos(player.RotationYaw);
                int x = (int)System.MathF.Floor(player.PosX + sin * distance + cos * side);
                int z = (int)System.MathF.Floor(player.PosZ - cos * distance + sin * side);
                int y = world.GetHeightMap(x, z);
                world.SetBlockState(new BlockPos(x, y, z), new BlockState(i), BlockFlag.cNotify);
                BlockState near = world.GetBlockState(new BlockPos(x + 1, y, z));
                System.Console.WriteLine($"setblock {p[0]} at {x} {y} {z}, рядом свет блока {near.LightBlock} неба {near.LightSky}");
                return "";
            }
            return ChatStyle.Red + "setblock: нет блока " + p[0];
        }
    }

    /// <summary>
    /// [ПОВЕДЕНИЕ] /attr strength|agility|intelligence очки: добавить очки атрибута (проверка уровней и сообщений)
    /// </summary>
    internal sealed class CommandAttribute : CommandBase
    {
        public CommandAttribute(GameServer server) : base(server) => Name = "attr";

        public override string UseCommand(CommandSender sender)
        {
            PlayerServer player = sender.GetPlayer();
            string[] p = sender.GetCommandParams();
            if (player == null || p.Length < 2) return ChatStyle.Red + "attr: strength|agility|intelligence очки";
            if (!System.Enum.TryParse(p[0], true, out Mvk.Engine.Entity.Attributes.EnumAttribute attribute))
            {
                return ChatStyle.Red + "attr: нет атрибута " + p[0];
            }
            player.Attributes.Add(player, attribute, int.Parse(p[1], CultureInfo.InvariantCulture));
            System.Console.WriteLine("attr " + attribute + " " + player.Attributes.Get(attribute));
            return "";
        }
    }

    /// <summary>
    /// /hold псевдоним [количество] [met]: положить предмет в правую руку (текущий слот); met — заряд, износ
    /// </summary>
    internal sealed class CommandHold : CommandBase
    {
        public CommandHold(GameServer server) : base(server) => Name = "hold";

        public override string UseCommand(CommandSender sender)
        {
            PlayerServer player = sender.GetPlayer();
            if (player == null) return "";
            string[] p = sender.GetCommandParams();
            if (p.Length == 0) return ChatStyle.Red + "hold: нужен псевдоним предмета";
            int amount = p.Length > 1 ? int.Parse(p[1], CultureInfo.InvariantCulture) : 1;
            int met = p.Length > 2 ? int.Parse(p[2], CultureInfo.InvariantCulture) : 0;
            for (int i = 0; i < Ce.Items.ItemAlias.Length; i++)
            {
                if (Ce.Items.ItemAlias[i] != p[0]) continue;
                player.Inventory.SetInventorySlotContents(player.Inventory.GetCurrentIndex(),
                    new ItemStack(Ce.Items.ItemObjects[i], (byte)amount, 0, (byte)met));
                return "";
            }
            return ChatStyle.Red + "hold: нет предмета " + p[0];
        }
    }

    /// <summary>
    /// /attack [высота]: серверный путь удара игрока по ближайшему мобу (тот же пакет, что шлёт клиент),
    /// проверка урона оружия и износа без прицеливания мышью
    /// </summary>
    internal sealed class CommandAttack : CommandBase
    {
        public CommandAttack(GameServer server) : base(server) => Name = "attack";

        public override string UseCommand(CommandSender sender)
        {
            PlayerServer player = sender.GetPlayer();
            if (player == null) return "";
            string[] p = sender.GetCommandParams();
            float hitY = p.Length > 0 ? float.Parse(p[0], CultureInfo.InvariantCulture) : .5f;
            WorldServer world = player.GetWorldServer();
            EntityLiving? target = null;
            float best = float.MaxValue;
            for (int i = 0; i < world.LoadedEntityList.Count; i++)
            {
                if (world.LoadedEntityList.GetAt(i) is EntityLiving living && living is not PlayerServer)
                {
                    float dx = living.PosX - player.PosX, dz = living.PosZ - player.PosZ;
                    if (dx * dx + dz * dz < best) { best = dx * dx + dz * dz; target = living; }
                }
            }
            if (target == null) return ChatStyle.Red + "attack: нет мобов";
            player.PacketUseEntity(new Mvk.Engine.Network.Packets.Client.PacketC03UseEntity(target.Id, hitY, 0, .1f, 0));
            return "";
        }
    }

    /// <summary>
    /// /block on|off [псевдоним]: блок щитом на сервере (как пакет C0B), псевдоним — положить предмет в левую руку
    /// </summary>
    internal sealed class CommandBlock : CommandBase
    {
        public CommandBlock(GameServer server) : base(server) => Name = "block";

        public override string UseCommand(CommandSender sender)
        {
            if (sender.GetPlayer() is not PlayerServerMvk player) return "";
            string[] p = sender.GetCommandParams();
            if (p.Length > 1)
            {
                for (int i = 0; i < Ce.Items.ItemAlias.Length; i++)
                {
                    if (Ce.Items.ItemAlias[i] == p[1])
                    {
                        player.InvPlayer.SetInventorySlotContents(InventoryPlayerMvk.PocketCount, new ItemStack(Ce.Items.ItemObjects[i], 1));
                    }
                }
            }
            player.PacketBlocking(new Mvk.Engine.Network.Packets.Client.PacketC0BBlocking(p.Length == 0 || p[0] != "off"));
            return "";
        }
    }

    /// <summary>
    /// /use число: серверный путь второго действия предмета в руке (как пакет C05 с числом), печатает руки
    /// </summary>
    internal sealed class CommandUse : CommandBase
    {
        public CommandUse(GameServer server) : base(server) => Name = "use";

        public override string UseCommand(CommandSender sender)
        {
            PlayerServer player = sender.GetPlayer();
            if (player == null) return "";
            string[] p = sender.GetCommandParams();
            ItemStack stack = player.Inventory.GetCurrentItem();
            int number = 0;
            // fire — первое действие (как пакет C05 без числа), иначе второе с числом
            if (p.Length > 0 && p[0] == "fire") stack?.Item.OnUseAction(stack, player);
            else
            {
                number = p.Length > 0 ? int.Parse(p[0], CultureInfo.InvariantCulture) : 100;
                stack?.Item.OnUseSecond(stack, player, number);
            }
            ItemStack right = player.Inventory.GetCurrentItem();
            ItemStack left = player.Inventory.GetCurrentLeftItem();
            System.Console.WriteLine($"use {number}: правая {right?.Item.Alias} {right?.Amount} износ {right?.ItemDamaged} мет {right?.Met}, "
                + $"левая {left?.Item.Alias} {left?.Amount}");
            return "";
        }
    }

    /// <summary>
    /// /put слот псевдоним [количество]: положить предмет в слот инвентаря игрока
    /// </summary>
    internal sealed class CommandPut : CommandBase
    {
        public CommandPut(GameServer server) : base(server) => Name = "put";

        public override string UseCommand(CommandSender sender)
        {
            PlayerServer player = sender.GetPlayer();
            string[] p = sender.GetCommandParams();
            if (player == null || p.Length < 2) return "";
            int slot = int.Parse(p[0], CultureInfo.InvariantCulture);
            byte amount = p.Length > 2 ? byte.Parse(p[2], CultureInfo.InvariantCulture) : (byte)1;
            for (int i = 0; i < Ce.Items.ItemAlias.Length; i++)
            {
                if (Ce.Items.ItemAlias[i] == p[1])
                {
                    player.Inventory.SetInventorySlotContents(slot, new ItemStack(Ce.Items.ItemObjects[i], amount));
                }
            }
            return "";
        }
    }

    /// <summary>
    /// [ПОВЕДЕНИЕ] /kit: стартовый набор для проверки (оба режима), один раз: если меча из набора ещё нет. Одежда
    /// и левая рука нового игрока не меняются (карманы и рюкзак от одежды); предметы раскладываются по карманам
    /// и рюкзаку: оружие, инструменты, щит, нож, копьё, лук со стрелами, мушкет и двустволка с боеприпасами, факелы, динамит,
    /// огниво, крюк с верёвками, вёдра, блоки, паутина, железная броня (надеть из инвентаря)
    /// </summary>
    internal sealed class CommandKit : CommandBase
    {
        public CommandKit(GameServer server) : base(server) => Name = "kit";

        /// <summary>
        /// Предметы по порядку раскладки (первые — в карманы): псевдоним и количество (0 — полный стак)
        /// </summary>
        private static readonly (string Alias, int Amount)[] _items =
        {
            ("SwordIron", 1), ("PickaxeIron", 1), ("Shield", 1), ("Knife", 1), ("Spear", 1), ("Torch", 0), ("Cobblestone", 0), ("Navigator", 1), ("Battery", 5), ("Bow", 1),
            ("Arrow", 0), ("Musket", 1), ("DoubleBarrel", 1), ("Bullet", 0), ("Powder", 0), ("Shell", 0),
            ("Dynamite", 0), ("Flint", 1), ("Hook", 1), ("Rope", 0), ("AxeIron", 1), ("ShovelIron", 1),
            ("HoeIron", 1), ("Bucket", 1), ("BucketWater", 1), ("Cobweb", 0), ("Glass", 0), ("PieceStone", 0),
            ("HelmetIron", 1), ("ChestplateIron", 1), ("LeggingsIron", 1), ("BootsIron", 1),
            ("HoodieUser", 1), ("PantsUser", 1), ("ShoesUser", 1), ("HoodUser", 1), ("MaskUser", 1), ("GlassesUser", 1), ("BackpackUser", 1)
        };

        public override string UseCommand(CommandSender sender)
        {
            PlayerServer player = sender.GetPlayer();
            if (player == null || player.Inventory is not InventoryPlayerMvk inventory) return "";
            ItemBase? sword = _Item("SwordIron");
            int all = InventoryPlayerMvk.PocketCount + InventoryPlayerMvk.ClothCount + InventoryPlayerMvk.BackpackCount;
            for (int i = 0; i < all; i++)
            {
                if (inventory.GetStackInSlot(i)?.Item == sword) return "";
            }
            foreach ((string alias, int amount) in _items)
            {
                ItemBase? item = _Item(alias);
                if (item == null) continue;
                // Оружие заряжено
                byte met = item is Mvk.Game.Item.List.ItemGun gun ? (byte)gun.Barrels : (byte)0;
                inventory.AddItemStackToInventory(new ItemStack(item, (byte)(amount > 0 ? amount : item.MaxStackSize), 0, met));
            }
            return ChatStyle.Green + "Стартовый набор выдан";
        }

        private static ItemBase? _Item(string alias)
        {
            for (int i = 0; i < Ce.Items.ItemAlias.Length; i++)
            {
                if (Ce.Items.ItemAlias[i] == alias) return Ce.Items.ItemObjects[i];
            }
            return null;
        }
    }
}
