"""[ПОВЕДЕНИЕ] Навигатор и батарейка (коммиты оригинала Navigator, Battery, Item Tablet после dfbd814): предметы
регистрируются последними (номера прежних предметов и сохранения не меняются), навигатор игрока на сервере и
клиенте, места возрождения и смерти отмечаются сами. Имя файла — после остальных game_seam9 по алфавиту."""
import os
from portlib import load, save, rep, add_using, ROOT
GAME = os.path.join(ROOT, r"src\Mvk.Game")

rel = r"Item\ItemsRegMvk.cs"
t = load(rel, GAME)
t = rep(t, """            BackpackUser = ItemsReg.RegisterItemClothClass("BackpackUser");
""", """            BackpackUser = ItemsReg.RegisterItemClothClass("BackpackUser");

            // [ПОВЕДЕНИЕ] Навигатор с миникартой и батарейка к нему
            ItemsReg.RegisterItemClass("Navigator", Navigator = new ItemNavigator(), _Tools);
            ItemsReg.RegisterItemClass("Battery", Battery = new ItemBase());
""", rel, 1)
t = rep(t, """        public static ItemCloth HoodUser { get; private set; }""", """        public static ItemCloth HoodUser { get; private set; }
        /// <summary>
        /// [ПОВЕДЕНИЕ] Навигатор: миникарта, пока он в руке
        /// </summary>
        public static ItemNavigator Navigator { get; private set; }
        /// <summary>
        /// [ПОВЕДЕНИЕ] Батарейка: заряд навигатора
        /// </summary>
        public static ItemBase Battery { get; private set; }""", rel, 1)
save(rel, t, GAME)

rel = r"Item\ItemsCreative.cs"
t = load(rel, GAME)
t = rep(t, """            tabTools.Add(new ItemStack(ItemsRegMvk.Dynamite));""", """            tabTools.Add(new ItemStack(ItemsRegMvk.Dynamite));
            tabTools.Add(new ItemStack(ItemsRegMvk.Navigator));
            tabTools.Add(new ItemStack(ItemsRegMvk.Battery, 20));""", rel, 1)
save(rel, t, GAME)

rel = r"Entity\List\PlayerServerMvk.cs"
t = load(rel, GAME)
t = add_using(t, "Mvk.Engine.Navigator")
t = rep(t, """            Inventory = InvPlayer = new InventoryPlayerMvk(this);
            InvPlayer.SlotSetted += _InventoryPlayer_SlotSetted;""", """            Inventory = InvPlayer = new InventoryPlayerMvk(this);
            Navigator = new NavigatorManager(InvPlayer, ItemsRegMvk.Navigator.IndexItem, ItemsRegMvk.Battery.IndexItem);
            InvPlayer.SlotSetted += _InventoryPlayer_SlotSetted;""", rel, 1)
save(rel, t, GAME)

rel = r"Entity\List\PlayerClientOwnerMvk.cs"
t = load(rel, GAME)
t = add_using(t, "Mvk.Engine.Navigator")
t = add_using(t, "Mvk.Game.Item")
t = rep(t, """            Inventory = InvPlayer = new InventoryPlayerMvk(null);
            Inventory.OutsideChanged += (sender, e) => Render.OutsideItemChanged();""", """            Inventory = InvPlayer = new InventoryPlayerMvk(null);
            Navigator = new NavigatorManager(InvPlayer, ItemsRegMvk.Navigator.IndexItem, ItemsRegMvk.Battery.IndexItem);
            Inventory.OutsideChanged += (sender, e) => Render.OutsideItemChanged();""", rel, 1)
save(rel, t, GAME)

rel = r"Entity\Player\PlayerVitals.cs"
t = load(rel, GAME)
t = rep(t, """                if (_deadTicks == 0 && c.DropOnDeath) _DropInventory(player);""", """                if (_deadTicks == 0 && c.DropOnDeath) _DropInventory(player);
                // [ПОВЕДЕНИЕ] Место смерти на карте навигатора
                if (_deadTicks == 0) player.Navigator?.SetPoint(player, Mvk.Engine.Navigator.NavigatorType.DiedHere,
                    (int)System.MathF.Floor(player.PosX), (int)System.MathF.Floor(player.PosZ));""", rel, 1)
t = rep(t, """            _deadTicks = 0;
            if (player.CreativeMode || player.IsSpectator() || health <= 0)""", """            _deadTicks = 0;
            // [ПОВЕДЕНИЕ] Место возрождения на карте навигатора
            if (player.Navigator != null && player.Navigator.Points[(int)Mvk.Engine.Navigator.NavigatorType.RespawnPoint].IsEmpty)
            {
                player.Navigator.SetPoint(player, Mvk.Engine.Navigator.NavigatorType.RespawnPoint, _SpawnX, _SpawnZ);
            }
            if (player.CreativeMode || player.IsSpectator() || health <= 0)""", rel, 1)
save(rel, t, GAME)
print("game_seam9_xnavigator ok")
