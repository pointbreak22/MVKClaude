"""[ПОВЕДЕНИЕ] Браконьер (решение пользователя 12.12): враг на основе наших враждебных мобов с внешностью
из Vge bc88631. Сущность регистрируется последней, яйцо браконьера — последним предметом (индексы не сдвигаются);
ItemSpawn получает сущность параметром (яйцо курицы прежнее)."""
import os
from portlib import load, save, rep, ROOT
GAME = os.path.join(ROOT, r"src\Mvk.Game")

rel = r"Entity\EntitiesRegMvk.cs"
t = load(rel, GAME)
t = rep(t, """            EntitiesReg.RegisterEntityClass(EntityBanditMvk.AliasBandit, typeof(EntityBanditMvk));""",
        """            EntitiesReg.RegisterEntityClass(EntityBanditMvk.AliasBandit, typeof(EntityBanditMvk));
            EntitiesReg.RegisterEntityClass(EntityPoacherMvk.AliasPoacher, typeof(EntityPoacherMvk));""", rel, 1)
t = rep(t, """                else if (alias == EntityBanditMvk.AliasBandit) BanditId = i;""",
        """                else if (alias == EntityBanditMvk.AliasBandit) BanditId = i;
                else if (alias == EntityPoacherMvk.AliasPoacher) PoacherId = i;""", rel, 1)
t = rep(t, """        public static ushort BanditId { get; private set; }""", """        public static ushort BanditId { get; private set; }
        public static ushort PoacherId { get; private set; }""", rel, 1)
save(rel, t, GAME)

rel = r"Item\List\ItemSpawn.cs"
t = load(rel, GAME)
t = rep(t, """    public class ItemSpawn : ItemBase
    {""", """    public class ItemSpawn : ItemBase
    {
        /// <summary>
        /// [ПОВЕДЕНИЕ] Индекс сущности, которую ставит яйцо (индексы известны после регистрации сущностей)
        /// </summary>
        private readonly Func<ushort> _entityId;

        public ItemSpawn() : this(() => EntitiesRegMvk.ChickenId) { }

        public ItemSpawn(Func<ushort> entityId) => _entityId = entityId;
""", rel, 1)
t = rep(t, """Ce.Entities.CreateEntityServer(EntitiesRegMvk.ChickenId, worldServer);""",
        """Ce.Entities.CreateEntityServer(_entityId(), worldServer);""", rel, 1)
save(rel, t, GAME)

rel = r"Item\ItemsRegMvk.cs"
t = load(rel, GAME)
t = rep(t, """        public static ItemBase Terracotta { get; private set; }""", """        public static ItemBase Terracotta { get; private set; }
        /// <summary>
        /// [ПОВЕДЕНИЕ] Яйцо браконьера
        /// </summary>
        public static ItemBase SpawnPoacher { get; private set; }""", rel, 1)
t = rep(t, """            ItemsReg.RegisterItemClass("Terracotta", Terracotta = new ItemBlock(BlocksRegMvk.Terracotta));""",
        """            ItemsReg.RegisterItemClass("Terracotta", Terracotta = new ItemBlock(BlocksRegMvk.Terracotta));
            // [ПОВЕДЕНИЕ] Яйцо браконьера (последним)
            ItemsReg.RegisterItemClass("SpawnPoacher", SpawnPoacher = new ItemSpawn(() => Mvk.Game.Entity.EntitiesRegMvk.PoacherId));""", rel, 1)
save(rel, t, GAME)

rel = r"Item\ItemsCreative.cs"
t = load(rel, GAME)
t = rep(t, """            tabCraft.Add(new ItemStack(ItemsRegMvk.PieceDirt));""", """            tabCraft.Add(new ItemStack(ItemsRegMvk.PieceDirt));
            tabCraft.Add(new ItemStack(ItemsRegMvk.SpawnPoacher));""", rel, 1)
save(rel, t, GAME)
print("game_seam9_zpoacher ok")
