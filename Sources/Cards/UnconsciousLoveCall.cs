using System.Collections.Generic;
using EmotionalSurge.Sources.Packs;
using LBoL.Base;
using LBoL.ConfigData;
using LBoL.Core;
using LBoL.Core.Battle;
using LBoL.Core.Cards;
using LBoL.EntityLib.Cards.Character.Koishi;
using LBoL.EntityLib.StatusEffects.Koishi;
using LBoLEntitySideloader;
using LBoLEntitySideloader.Attributes;
using LBoLEntitySideloader.Resource;
using static EmotionalSurge.Sources.StatusEffects.UnconsciousLoveCallSeDef;

namespace EmotionalSurge.Sources.Cards
{
    public sealed class UnconsciousLoveCallDef : KoishiBaseCardTemplate
    {
        public override string CardId { get { return EmotionalSurgePackDefBase.CardsDict[CardsEnum.UnconsciousLoveCall]; } }

        public sealed override CardImages LoadCardImages()
        {
            return GetCardImages(GetId(), UniqueId, true);
        }

        public sealed class UnconsciousLoveCallPackDef : EmotionalSurgePackDefBase
        {
            public override IdContainer GetId()
            {
                return GenerateUniquePackId(CardsDict[CardsEnum.UnconsciousLoveCall]);
            }
        }

        public sealed override CardConfig MakeConfig()
        {
            var cardConfig = DefaultConfig();
            SetCardConfigDefaults(cardConfig, this);
            SetBothRelativeKeywords(cardConfig, Keyword.Accuracy | Keyword.FollowCard | Keyword.FollowAttack);
            SetBothRelativeCards(cardConfig, [nameof(KoishiPhone)]);
            cardConfig.Colors = [ManaColor.Black];
            cardConfig.Cost = new ManaGroup
            {
                Black = 1
            };
            cardConfig.UpgradedCost = new ManaGroup
            {
                Any = 0
            };
            cardConfig.Type = CardType.Ability;
            cardConfig.TargetType = TargetType.Self;
            cardConfig.Rarity = Rarity.Uncommon;
            cardConfig.Illustrator = "京田スズカ";

            return cardConfig; // this is the default config with single target tuning
        }

        [EntityLogic(typeof(UnconsciousLoveCallDef))]
        public sealed class UnconsciousLoveCall : Card
        {
            protected override IEnumerable<BattleAction> Actions(UnitSelector selector, ManaGroup consumingMana, Interaction precondition)
            {
                yield return BuffAction<UnconsciousLoveCallSe>();
            }
        }
    }
}
