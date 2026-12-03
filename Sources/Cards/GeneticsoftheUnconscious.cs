using System.Collections.Generic;
using EmotionalSurge.Sources.Packs;
using JetBrains.Annotations;
using LBoL.Base;
using LBoL.ConfigData;
using LBoL.Core;
using LBoL.Core.Battle;
using LBoL.Core.Battle.BattleActions;
using LBoL.Core.Cards;
using LBoL.EntityLib.Cards.Character.Koishi;
using LBoL.EntityLib.StatusEffects.Koishi;
using LBoLEntitySideloader;
using LBoLEntitySideloader.Attributes;
using LBoLEntitySideloader.Entities;
using LBoLEntitySideloader.ExtraFunc.GunHelpers;
using LBoLEntitySideloader.Resource;

namespace EmotionalSurge.Sources.Cards
{
    public sealed class GeneticsoftheUnconsciousDef : KoishiBaseCardTemplate
    {

        private static readonly int MultihitCountDef = 3;

        public override string CardId { get { return EmotionalSurgePackDefBase.CardsDict[CardsEnum.GeneticsOfTheUnconscious]; } }

        public sealed class GeneticsoftheUnconsciousPackDef : EmotionalSurgePackDefBase
        {
            public override IdContainer GetId()
            {
                return GenerateUniquePackId(CardsDict[CardsEnum.GeneticsOfTheUnconscious]);
            }
        }

        public sealed override CardConfig MakeConfig()
        {
            var cardConfig = DefaultConfig();
            SetCardConfigDefaults(cardConfig, this);
            SetBothKeywords(cardConfig, Keyword.Accuracy);
            SetBothRelativeEffects(cardConfig, [nameof(MoodPeace), nameof(UpgradePeace)]);
            SetBothRelativeCards(cardConfig, [nameof(Anatta), nameof(KoishiDnaAttack)]);
            cardConfig.Value1 = MultihitCountDef;
            cardConfig.Value2 = 1;
            cardConfig.UpgradedValue2 = 2;
            cardConfig.Damage = 7;
            cardConfig.UpgradedDamage = 9;
            cardConfig.Colors = [ManaColor.Green, ManaColor.White];
            cardConfig.Cost = new ManaGroup
            {
                Green = 2,
                White = 1,
                Any = 1
            };
            cardConfig.UpgradedCost = new ManaGroup
            {
                Green = 1,
                Any = 2
            };
            cardConfig.Type = CardType.Attack;
            cardConfig.TargetType = TargetType.SingleEnemy;
            cardConfig.Rarity = Rarity.Rare;

            return cardConfig;
        }

        public sealed class GeneticsoftheUnconsciousSpell : SpellTemplate
        {
            public override IdContainer GetId()
            {
                return nameof(GeneticsoftheUnconscious);
            }

            public override SpellConfig MakeConfig()
            {
                var spellConfig = DefaultConfig();
                return spellConfig;
            }

            public override LocalizationOption LoadLocalization()
            {
                return spellBatchLoc.AddEntity(this);
            }
        }

        [EntityLogic(typeof(GeneticsoftheUnconsciousDef))]
        public sealed class GeneticsoftheUnconscious : Card
        {

            [UsedImplicitly]
            public int MultihitCount = MultihitCountDef;

            protected override IEnumerable<BattleAction> Actions(UnitSelector selector, ManaGroup consumingMana, Interaction precondition)
            {
                CardGuns = new Guns(
                [
                    GunNameID.GetGunFromId(15161),
                    GunNameID.GetGunFromId(15163),
                    GunNameID.GetGunFromId(15165)
                ]);

                if (CardGuns.Count != MultihitCount)
                {
                    DoLog(
                        $"{nameof(GeneticsoftheUnconscious)} Multi hit mismatch\nCount: {CardGuns.Count} vs MultihitCount: {MultihitCount}\nPlease verify config and yaml",
                        BepInEx.Logging.LogLevel.Warning
                    );
                }

                yield return PerformAction.Spell(Battle.Player, new GeneticsoftheUnconsciousSpell().UniqueId);
                foreach (GunPair gunPair in CardGuns.GunPairs)
                {
                    yield return AttackAction(selector, gunPair);
                }
                if (!Battle.Player.HasStatusEffect<UpgradePeace>())
                {
                    yield return BuffAction<UpgradePeace>();
                }
                yield return BuffAction<MoodPeace>();
                yield return new AddCardsToHandAction(Library.CreateCards<KoishiDnaAttack>(Value2));
            }
        }
    }
}
