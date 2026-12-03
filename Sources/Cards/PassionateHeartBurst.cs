using System.Collections.Generic;
using EmotionalSurge.Sources.Packs;
using LBoL.Base;
using LBoL.ConfigData;
using LBoL.Core;
using LBoL.Core.Battle;
using LBoL.Core.Cards;
using LBoL.EntityLib.StatusEffects.Koishi;
using LBoLEntitySideloader;
using LBoLEntitySideloader.Attributes;
using LBoLEntitySideloader.ExtraFunc.GunHelpers;

namespace EmotionalSurge.Sources.Cards
{
    public sealed class PassionateHeartBurstDef : KoishiBaseCardTemplate
    {
        public override string CardId { get { return EmotionalSurgePackDefBase.CardsDict[CardsEnum.PassionateHeartBurst]; } }

        public sealed class PassionateHeartBurstPackDef : EmotionalSurgePackDefBase
        {
            public override IdContainer GetId()
            {
                return GenerateUniquePackId(CardsDict[CardsEnum.PassionateHeartBurst]);
            }
        }

        public sealed override CardConfig MakeConfig()
        {
            var cardConfig = DefaultConfig();
            SetCardConfigDefaults(cardConfig, this);
            cardConfig.Damage = 14;
            cardConfig.UpgradedDamage = 18;
            cardConfig.GunName = GunNameID.GetGunFromId(4053);// Passionate Heart Burst (Unused Enemy Koishi Attack)
            cardConfig.Colors = [ManaColor.Green, ManaColor.Red];
            cardConfig.Cost = new ManaGroup
            {
                Green = 1,
                Red = 1,
                Any = 1
            };
            cardConfig.UpgradedCost = new ManaGroup
            {
                Red = 1,
                Any = 2
            };
            cardConfig.Type = CardType.Attack;
            cardConfig.TargetType = TargetType.AllEnemies;
            SetBothKeywords(cardConfig, Keyword.Accuracy);
            SetBothRelativeEffects(cardConfig, [nameof(MoodPassion)]);
            cardConfig.Rarity = Rarity.Uncommon;
            cardConfig.Illustrator = "京田スズカ";

            return cardConfig;
        }

        [EntityLogic(typeof(PassionateHeartBurstDef))]
        public sealed class PassionateHeartBurst : Card
        {
            protected override IEnumerable<BattleAction> Actions(UnitSelector selector, ManaGroup consumingMana, Interaction precondition)
            {
                yield return AttackAction(selector);
                yield return BuffAction<MoodPassion>();
            }
        }
    }
}
