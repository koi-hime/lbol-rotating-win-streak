using System.Collections.Generic;
using EmotionalSurge.Sources.Packs;
using LBoL.Base;
using LBoL.ConfigData;
using LBoL.Core;
using LBoL.Core.Battle;
using LBoL.Core.Cards;
using LBoL.Core.StatusEffects;
using LBoL.Core.Units;
using LBoLEntitySideloader;
using LBoLEntitySideloader.Attributes;
using LBoLEntitySideloader.ExtraFunc.GunHelpers;

namespace EmotionalSurge.Sources.Cards
{
    public sealed class GrowingPainDef : KoishiBaseCardTemplate
    {
        public override string CardId { get { return EmotionalSurgePackDefBase.CardsDict[CardsEnum.GrowingPain]; } }

        public sealed class GrowingPainPackDef : EmotionalSurgePackDefBase
        {
            public override IdContainer GetId()
            {
                return GenerateUniquePackId(CardsDict[CardsEnum.GrowingPain]);
            }
        }

        public sealed override CardConfig MakeConfig()
        {
            var cardConfig = DefaultConfig();
            SetCardConfigDefaults(cardConfig, this);
            SetBothRelativeEffects(cardConfig, [nameof(Weak), nameof(Vulnerable)]);
            // for 1/2 stack of Vulnerable and Weak
            cardConfig.Value1 = 1;
            cardConfig.UpgradedValue1 = 2;
            cardConfig.Illustrator = "真潮";
            cardConfig.Damage = 18;
            cardConfig.UpgradedDamage = 21;
            cardConfig.GunName = GunNameID.GetGunFromId(15180);// Mischievous Rose
            cardConfig.Colors = [ManaColor.Black, ManaColor.Green];
            cardConfig.Cost = new ManaGroup
            {
                Green = 1,
                Black = 1,
                Hybrid = 1,
                HybridColor = 8 // B/G
            };
            cardConfig.UpgradedCost = new ManaGroup
            {
                Green = 1,
                Black = 1,
                Hybrid = 1,
                HybridColor = 8 // B/G
            };
            cardConfig.Type = CardType.Attack;
            cardConfig.TargetType = TargetType.SingleEnemy;
            cardConfig.Rarity = Rarity.Uncommon;
            cardConfig.Keywords = Keyword.FollowCard;
            cardConfig.UpgradedKeywords = Keyword.Accuracy | Keyword.FollowCard;

            return cardConfig;
        }

        [EntityLogic(typeof(GrowingPainDef))]
        public sealed class GrowingPain : Card
        {
            protected override IEnumerable<BattleAction> Actions(UnitSelector selector, ManaGroup consumingMana, Interaction precondition)
            {
                EnemyUnit selectedEnemy = selector.SelectedEnemy;
                if (Value1 > 0)
                {
                    yield return DebuffAction<Weak>(selectedEnemy, 0, Value1, 0, 0, true, 0.2f);
                }

                yield return AttackAction(selector);
                if (Battle.BattleShouldEnd)
                {
                    yield break;
                }
                if (Value1 > 0 && selectedEnemy.IsAlive)
                {
                    yield return DebuffAction<Vulnerable>(selectedEnemy, 0, Value1, 0, 0, true, 0.2f);
                }
                yield break;
            }
        }
    }
}
