using Mvk.Game.Item.List.Tool;
using Mvk.Game.Item.List;
using Mvk.Engine.Item;
using Mvk.Game.Item;
using Mvk.Game.Entity.List;
using Mvk.Game.Entity.Inventory;
using Mvk.Engine.Item.List;
using System;
using System.Runtime.CompilerServices;
using Mvk.Engine.Entity;
using Mvk.Engine.Entity.Particle;
using Mvk.Engine.World;
using Mvk.Core.Maths;

namespace Mvk.Game.Entity.Damage
{
    /// <summary>
    /// Класс урона для живых сущностей, мобов и игроков
    /// </summary>
    public class DamageLiving : DamageBase
    {
        /// <summary>
        /// Сколько тактов сущность будет видна, покуда не исчезнет
        /// </summary>
        private static int _tiktOfDeath = 60;
        /// <summary>
        /// Сущность к которой прекреплена физика
        /// </summary>
        protected readonly EntityLiving _entity;
        /// <summary>
        /// Мир сервера где находится сущность
        /// </summary>
        protected WorldServer _worldServer => _entity.GetWorldServer();

        /// <summary>
        /// Оставшееся время эта сущность должна вести себя как «мертвая», то есть иметь в мире труп.
        /// </summary>
        public int DeathTime { get; protected set; } = 0;

        /// <summary>
        /// [ПОВЕДЕНИЕ] Игрок в творческом и наблюдатель неуязвимы (Vge b41e147)
        /// </summary>
        protected override bool _IsImmuneToAll()
            => _entity is Mvk.Engine.Entity.Player.PlayerServer player && (player.CreativeMode || player.IsSpectator());

        /// <summary>
        /// [ПОВЕДЕНИЕ] Запас воздуха (Vge 2f3af2e, 028a101): глаза в жидкости — убывает на такт, после -20 урон 1
        /// (раз в секунду) и пузыри; на воздухе восстанавливается на 2 за такт
        /// </summary>
        private void _UpdateAir()
        {
            WorldServer world = _worldServer;
            if (world == null || _entity.GetHealth() <= 0 || _IsImmuneToAll() || _IsImmuneToLackOfAir()) return;
            float eye = _entity.PosY + _entity.GetEyeHeight();
            Mvk.Engine.World.Block.BlockPos pos = new Mvk.Engine.World.Block.BlockPos(_entity.PosX, eye, _entity.PosZ);
            Mvk.Engine.World.Block.BlockState state = world.GetBlockState(pos);
            int air = _entity.GetAir();
            if (state.GetBlock().IsLiquidEye(state, eye, pos, world))
            {
                air--;
                if (air <= -20)
                {
                    _entity.SetAir(0);
                    OnAttack((byte)EnumDamageSource.Drown, -2, 1f);
                    // Пузыри у головы
                    world.SpawnParticle(EntitiesFXReg.PartColorId, 20,
                        _entity.GetPositionCenterVec() + new Vector3(0, _entity.Size.GetHeight() / 2f, 0),
                        new Vector3(_entity.Size.GetWidth() * 2, .5f, _entity.Size.GetWidth() * 2), 10, 0x222288);
                }
                else _entity.SetAir(air);
            }
            else if (air < AirDefault)
            {
                _entity.SetAir(Math.Min(air + 2, AirDefault));
            }
        }

        /// <summary>
        /// Пауза между уронами в огне, тактов
        /// </summary>
        private const int _InvulnerableFire = 5;
        /// <summary>
        /// Сколько первых касаний огня без урона
        /// </summary>
        private const int _InvulnerableBeginDefault = 2;
        /// <summary>
        /// Сколько ещё касаний огня без урона
        /// </summary>
        private int _invulnerableBegin;
        /// <summary>
        /// Пауза до следующего урона в огне
        /// </summary>
        private int _invulnerable;
        /// <summary>
        /// Сколько тактов ещё горит сущность
        /// </summary>
        private int _fireTakt;
        /// <summary>
        /// Индекс звука шипения при тушении, -1 ещё не найден
        /// </summary>
        private static int _sampleFizz = -1;

        /// <summary>
        /// [ПОВЕДЕНИЕ] Огонь (Vge 3873585, b49b2ce): урон в клетках с FireHazard, горение, тушение в жидкости
        /// </summary>
        private void _UpdateFire()
        {
            WorldServer world = _worldServer;
            if (world == null) return;
            if (_entity.GetHealth() <= 0)
            {
                if (_fireTakt > 0 || _entity.InFire())
                {
                    _fireTakt = 0;
                    _entity.SetInFire(false);
                }
                return;
            }
            if (_invulnerable > 0) _invulnerable--;

            // Горение: раз в секунду урон, флаг «горит» для клиента
            if (_fireTakt > 0)
            {
                _fireTakt--;
                if (_fireTakt % 20 == 0)
                {
                    _entity.SetInFire(_fireTakt > 0);
                    OnAttack((byte)EnumDamageSource.OnFire, -1, .5f);
                }
            }

            // Клетки, которые занимает сущность: огонь и жидкость
            float w = _entity.Size.GetWidth(), h = _entity.Size.GetHeight();
            int x0 = Mth.Floor(_entity.PosX - w), x1 = Mth.Floor(_entity.PosX + w - .001f);
            int y0 = Mth.Floor(_entity.PosY), y1 = Mth.Floor(_entity.PosY + h - .001f);
            int z0 = Mth.Floor(_entity.PosZ - w), z1 = Mth.Floor(_entity.PosZ + w - .001f);
            bool found = false, liquid = false;
            int fx = 0, fy = 0, fz = 0;
            Mvk.Engine.World.Block.BlockPos pos;
            Mvk.Engine.World.Block.BlockState state;
            Mvk.Engine.World.Block.BlockBase block;
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    for (int z = z0; z <= z1; z++)
                    {
                        pos = new Mvk.Engine.World.Block.BlockPos(x, y, z);
                        state = world.GetBlockState(pos);
                        block = state.GetBlock();
                        if (block.Material.FireHazard)
                        {
                            if (!found || y < fy)
                            {
                                fx = x; fy = y; fz = z;
                                found = true;
                            }
                        }
                        else if (block.IsLiquid(state)) liquid = true;
                    }
                }
            }

            if (!found)
            {
                // Вне огня снова две «бесплатные» секунды касания
                _invulnerableBegin = _InvulnerableBeginDefault;
                if (liquid && _entity.InFire())
                {
                    // В воде гаснет
                    _entity.SetInFire(false);
                    _fireTakt = 0;
                    if (_sampleFizz < 0) _sampleFizz = Mvk.Engine.Audio.AudioIndexs.GetKey("FireFizz");
                    world.PlaySoundDistance(_sampleFizz, _entity.GetPositionCenterVec(), 1f, 1f);
                }
                return;
            }

            if (_IsImmuneToAll() || _IsImmuneToFire() || _invulnerable > 0) return;
            _invulnerable = _InvulnerableFire;

            if (_invulnerableBegin > 0) _invulnerableBegin--;
            else
            {
                float hitY = Math.Max(fy, _entity.PosY) - _entity.PosY;
                if (OnAttack((byte)EnumDamageSource.InFire, hitY, .5f)) _SetFire(160);
            }

            // Отталкивает от огня
            float dx = _entity.PosX - (fx + .5f);
            float dz = _entity.PosZ - (fz + .5f);
            float len = MathF.Sqrt(dx * dx + dz * dz);
            if (len > .01f) _entity.SetPhysicsImpulse(dx / len * .2f, 0, dz / len * .2f);
            else
            {
                // Точно в центре блока — назад от взгляда
                Vector3 ray = Glm.Ray(_entity.RotationYaw, 0);
                _entity.SetPhysicsImpulse(ray.X * -.2f, 0, ray.Z * -.2f);
            }
        }

        /// <summary>
        /// Задать сколько тактов будет гореть сущность, сохраняя фазу ежесекундного урона
        /// </summary>
        private void _SetFire(int takt)
        {
            if (_fireTakt < takt)
            {
                int phase = _fireTakt % 20;
                int f = takt - takt % 20 + phase;
                _fireTakt = f < takt ? f + 20 : f;
            }
        }

        public DamageLiving(EntityLiving entity)
        {
            _entity = entity;
        }

        /// <summary>
        /// Обновление в игровом такте
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override void Update()
        {
            // [ПОВЕДЕНИЕ] Запас воздуха и утопление
            _UpdateAir();
            // [ПОВЕДЕНИЕ] Огонь и горение
            _UpdateFire();
            // если нет хп обновлям смертельную картинку
            // [ПОВЕДЕНИЕ] После смерти из мира убираются только мобы, игрок ждёт возрождения (Vge d35bc91)
            if (DeathTime != -1 && _entity.GetHealth() <= 0 && _entity is EntityMob)
            {
                DeathTime++;
                if (DeathTime >= _tiktOfDeath)
                {
                    // Исчизновение сущности после смерти
                    _worldServer.SpawnParticle(EntitiesFXReg.PartColorId, 50,
                        _entity.GetPositionCenterVec(), new Vector3(2f, .5f, 2f), 25, 0x882222);
                    _worldServer.SpawnParticle(EntitiesFXReg.PartColorId, 50,
                        _entity.GetPositionCenterVec(), new Vector3(2f, .5f, 2f), 25, 0x1000000);

                    //World.SpawnParticle(EnumParticle.Test, 100, Position, new vec3(Width, .25f, Width), 0);
                    DeathTime = -1;
                    _entity.SetDead();
                }

                //DeathUpdate();
            }
        }

        /// <summary>
        /// Сущность получает урон, только на сервере.
        /// hitY = -1 удар по всему телу, 
        /// hitY = -2 = удар повсему телу без урона по одежде
        /// </summary>
        /// <returns>true - урон был нанесён</returns>
        public override bool OnAttack(byte source, float hitY, float damage,
            EntityLiving entityAttack = null)
        {
            // Блок (сервер): атакующий спереди, щит в любой руке или два меча «крестом»
            if (entityAttack != null && _entity is PlayerServerMvk blocker && blocker.IsBlocking
                && _IsInFront(blocker, entityAttack))
            {
                damage = _Block(blocker, damage, entityAttack);
            }
            if (_entity is EntityMob entityMob) entityMob.EntityAge = 0;
            if (_entity.GetHealth() <= 0) return false;

            return base.OnAttack(source, hitY, damage, entityAttack);
        }

        /// <summary>
        /// Атака уже после проверок имунитетов
        /// </summary>
        protected override void _OnAttack(byte source, float damage, EntityLiving entityAttack)
        {
            float health = _entity.GetHealth() - damage;
            _entity.SetHealth(health);

            // Анимация урона
            _worldServer.SpawnParticle(EntitiesFXReg.PartColorId, 5, 
                _entity.GetPositionCenterVec(), new Vector3(.5f), 1, 0x1000000);
            //worldServer.Tracker.SendToAllTrackingEntityCurrent(this, new PacketS0BAnimation(Id,
            //        PacketS0BAnimation.EnumAnimation.Hurt, (byte)enumBody));

            if (health <= 0)
            {
                // Звук смерти
               // _worldServer.PlaySound
                //World.PlaySound(GetDeathSound(), Position, 1, (rand.NextFloat() - rand.NextFloat()) * .2f + 1f);
               // _entity.OnDeath(source, entityAttack == null ? -1 : entityAttack.IndexEntity);

                // [ПОВЕДЕНИЕ] Гибель игрока: экран «Вы погибли» с причиной
                if (_entity is PlayerServerMvk player) player.Vitals.OnDeath(player, source, entityAttack);
            }
            else
            {
                // Звук урона
                //if (source != EnumDamageSource.OnFire && source != EnumDamageSource.Drown
                //    && source != EnumDamageSource.Fall)
                //{
                //    World.PlaySound(SampleHurt(), Position, 1, (rand.NextFloat() - rand.NextFloat()) * .2f + 1f);
                //}

                if (entityAttack != null && _entity is EntityMob entityMob)
                {
                    entityMob.SetLastAttacker(entityAttack);
                }
            }
        }

        /// <summary>
        /// Получить урон от расположения по телу.
        /// 1. Коэффицент в голову или другую чась тиела
        /// 2. Защита от брони
        /// 3. Защита от магии
        /// </summary>
        /// <param name="hitY">если -1 = удар по всему телу, если -2 = удар повсему телу без урона по одежде</param>
        /// <summary>
        /// Защита одежды игрока по части тела: голова — шапка, тело — куртка, ноги — штаны, стопы — обувь,
        /// всё тело — средняя защита четырёх частей
        /// </summary>
        private float _Protection(EnumBodyDamage body)
        {
            if (_entity is not PlayerServerMvk player) return 0;
            InventoryPlayerMvk inventory = player.InvPlayer;
            return body switch
            {
                EnumBodyDamage.Head => _Cloth(inventory, EnumCloth.Hat),
                EnumBodyDamage.Body => _Cloth(inventory, EnumCloth.Jacket),
                EnumBodyDamage.Legs => _Cloth(inventory, EnumCloth.Pants),
                EnumBodyDamage.Feet => _Cloth(inventory, EnumCloth.Shoes),
                EnumBodyDamage.All => (_Cloth(inventory, EnumCloth.Hat) + _Cloth(inventory, EnumCloth.Jacket)
                    + _Cloth(inventory, EnumCloth.Pants) + _Cloth(inventory, EnumCloth.Shoes)) / 4f,
                _ => 0
            };
        }

        /// <summary>
        /// [ПОВЕДЕНИЕ] Урон после блока: щит в левой, иначе в правой руке снимает свою долю (Protection) и изнашивается;
        /// два меча снимают CrossProtection и изнашиваются оба
        /// </summary>
        private static float _Block(PlayerServerMvk blocker, float damage, EntityLiving attacker)
        {
            InventoryPlayerMvk inventory = blocker.InvPlayer;
            int left = InventoryPlayerMvk.PocketCount;
            int right = inventory.GetCurrentIndex();
            // [ПОВЕДЕНИЕ] Парирование: щит поднят нажатием только что — урона нет, атакующий отброшен
            if (blocker.IsParrying()
                && (inventory.GetStackInSlot(left)?.Item is ItemShield || inventory.GetStackInSlot(right)?.Item is ItemShield))
            {
                ItemWear.DamageSlot(blocker, inventory.GetStackInSlot(left)?.Item is ItemShield ? left : right, 1);
                float dx = attacker.PosX - blocker.PosX, dz = attacker.PosZ - blocker.PosZ;
                float d = System.MathF.Sqrt(dx * dx + dz * dz);
                if (d > .01f) attacker.SetPhysicsImpulse(dx / d * 1.2f, .35f, dz / d * 1.2f);
                return 0;
            }
            if (inventory.GetStackInSlot(left)?.Item is ItemShield shieldLeft)
            {
                ItemWear.DamageSlot(blocker, left, 1);
                return damage * (1f - shieldLeft.Protection);
            }
            if (inventory.GetStackInSlot(right)?.Item is ItemShield shieldRight)
            {
                ItemWear.DamageSlot(blocker, right, 1);
                return damage * (1f - shieldRight.Protection);
            }
            if (inventory.GetStackInSlot(left)?.Item is ItemSword swordLeft
                && inventory.GetStackInSlot(right)?.Item is ItemSword swordRight)
            {
                ItemWear.DamageSlot(blocker, left, 1);
                ItemWear.DamageSlot(blocker, right, 1);
                return damage * (1f - System.Math.Min(swordLeft.CrossProtection, swordRight.CrossProtection));
            }
            return damage;
        }

        /// <summary>
        /// Атакующий перед игроком: угол между взглядом и направлением на атакующего не больше 90°
        /// </summary>
        private static bool _IsInFront(EntityLiving player, EntityLiving attacker)
        {
            float dx = attacker.PosX - player.PosX, dz = attacker.PosZ - player.PosZ;
            // Взгляд игрока: yaw 0 — на -Z (как бросок предмета)
            float lookX = MathF.Sin(player.RotationYaw), lookZ = -MathF.Cos(player.RotationYaw);
            return dx * lookX + dz * lookZ >= 0;
        }

        /// <summary>
        /// Износ брони, принявшей удар (сервер, ItemWear рассылает слот)
        /// </summary>
        private void _WearArmor(EnumBodyDamage body)
        {
            if (_entity is not PlayerServerMvk player) return;
            if (body == EnumBodyDamage.Head || body == EnumBodyDamage.All) _WearCloth(player, EnumCloth.Hat);
            if (body == EnumBodyDamage.Body || body == EnumBodyDamage.All) _WearCloth(player, EnumCloth.Jacket);
            if (body == EnumBodyDamage.Legs || body == EnumBodyDamage.All) _WearCloth(player, EnumCloth.Pants);
            if (body == EnumBodyDamage.Feet || body == EnumBodyDamage.All) _WearCloth(player, EnumCloth.Shoes);
        }

        private static void _WearCloth(PlayerServerMvk player, EnumCloth part)
        {
            int slot = InventoryPlayerMvk.PocketCount + (int)part - 1;
            if (player.InvPlayer.GetStackInSlot(slot)?.Item is ItemCloth cloth && cloth.Protection > 0)
            {
                ItemWear.DamageSlot(player, slot, 1);
            }
        }

        /// <summary>
        /// Защита вещи в слоте одежды (слот одежды = карманы + ключ части тела - 1)
        /// </summary>
        private static float _Cloth(InventoryPlayerMvk inventory, EnumCloth part)
            => inventory.GetStackInSlot(InventoryPlayerMvk.PocketCount + (int)part - 1)?.Item is ItemCloth cloth
                ? cloth.Protection : 0;

        protected override float _GetDamageFromBody(byte source, float hitY, float damage)
        {
            // Определяем куда попали
            EnumBodyDamage enumBody;

            if (hitY == -1) enumBody = EnumBodyDamage.All;
            else if (hitY == -2) enumBody = EnumBodyDamage.Null;
            else
            {
                float height = _entity.Size.GetHeight();

                if (hitY < .1f) enumBody = EnumBodyDamage.Feet; // Стопы
                else if (hitY >= height * .75f)
                {
                    enumBody = EnumBodyDamage.Head; // Голова
                    damage *= 1.25f; // в голову урон на 25% больше
                }
                else if (hitY < height * .375f)
                {
                    enumBody = EnumBodyDamage.Legs; // Ноги
                    damage *= .85f; // в ноги на 15% меньше
                }
                else enumBody = EnumBodyDamage.Body; // Тело
            }

            // Защита надетой брони по части тела (сервер): только от ударов, снарядов и взрывов, вещь изнашивается
            if (source == (byte)EnumDamageSource.Player || source == (byte)EnumDamageSource.Piece
                || source == (byte)EnumDamageSource.ExplosionSource)
            {
                float protection = _Protection(enumBody);
                if (protection > 0)
                {
                    damage *= 1f - protection;
                    _WearArmor(enumBody);
                }
            }

            return damage;
        }
    }
}
