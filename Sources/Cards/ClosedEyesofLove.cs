using System.Collections.Generic;
using System.Linq;
using EmotionalSurge.Sources.Packs;
using LBoL.Base;
using LBoL.ConfigData;
using LBoL.Core;
using LBoL.Core.Battle;
using LBoL.Core.Battle.BattleActions;
using LBoL.Core.Cards;
using LBoL.EntityLib.Cards.Character.Koishi;
using LBoLEntitySideloader;
using LBoLEntitySideloader.Attributes;
using static EmotionalSurge.Sources.StatusEffects.ClosedEyesofLoveSeDef;

namespace EmotionalSurge.Sources.Cards
{
    public sealed class ClosedEyesofLoveDef : KoishiBaseCardTemplate
    {
        public override string CardId { get { return EmotionalSurgePackDefBase.CardsDict[CardsEnum.ClosedEyesOfLove]; } }

        public sealed class ClosedEyesOfLovePackDef : EmotionalSurgePackDefBase
        {
            public override IdContainer GetId()
            {
                return GenerateUniquePackId(CardsDict[CardsEnum.ClosedEyesOfLove]);
            }
        }

        /// <summary>
        /// TODO: this card is planned to be part of Library/Loadout A?<br/>
        /// Not currently inside of a Loadout right now.<br/>
        /// Perhaps this can be part of a Loadout C later.
        /// </summary>
        /// <returns></returns>
        public sealed override CardConfig MakeConfig()
        {
            var cardConfig = this.DefaultConfig();
            SetCardConfigDefaults(cardConfig, this);
            SetBothRelativeKeywords(cardConfig, Keyword.Basic | Keyword.Shield | Keyword.Exile | Keyword.Battlefield);
            SetBothRelativeCards(cardConfig, [nameof(KoishiBlockB)]);
            cardConfig.UpgradedKeywords = Keyword.Initial;
            cardConfig.Value1 = 8;
            cardConfig.UpgradedValue1 = 10;
            cardConfig.Shield = 16;
            cardConfig.UpgradedShield = 20;
            cardConfig.Mana = ManaGroup.Anys(1);
            cardConfig.Colors = [ManaColor.Black, ManaColor.Green];
            cardConfig.Cost = new ManaGroup
            {
                Black = 2,
                Green = 2,
            };
            cardConfig.UpgradedCost = new ManaGroup
            {
                Black = 1,
                Green = 1,
                Any = 1
            };
            cardConfig.Type = CardType.Ability;
            cardConfig.TargetType = TargetType.Self;
            cardConfig.Rarity = Rarity.Rare;

            return cardConfig;
        }

        [EntityLogic(typeof(ClosedEyesofLoveDef))]
        public sealed class ClosedEyesofLove : Card
        {
            protected override IEnumerable<BattleAction> Actions(UnitSelector selector, ManaGroup consumingMana, Interaction precondition)
            {
                List<Card> basicDefenseCards =
                    [.. Battle.EnumerateAllCardsButExile().Where
                    (card => card.CardType == CardType.Defense && card.HasKeyword(Keyword.Basic) && card is not KoishiBlockB)];
                yield return DefenseAction(0, Shield.Shield, BlockShieldType.Direct, true);
                if (basicDefenseCards.Count > 0)
                {
                    yield return new ExileManyCardAction(basicDefenseCards);
                    yield return new AddCardsToDrawZoneAction(Library.CreateCards<KoishiBlockB>(basicDefenseCards.Count), DrawZoneTarget.Random);
                }
                yield return BuffAction<ClosedEyesofLoveSe>(Value1);
            }
        }
    }
}
