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
using LBoL.EntityLib.StatusEffects.Koishi;
using LBoLEntitySideloader;
using LBoLEntitySideloader.Attributes;
using LBoLEntitySideloader.ExtraFunc.GunHelpers;

namespace EmotionalSurge.Sources.Cards
{
    public sealed class InspirationFrashDef : KoishiBaseCardTemplate
    {
        public override string CardId { get { return EmotionalSurgePackDefBase.CardsDict[CardsEnum.InspirationFrash]; } }

        public sealed class InspirationFrashPackDef : EmotionalSurgePackDefBase
        {
            public override IdContainer GetId()
            {
                return GenerateUniquePackId(CardsDict[CardsEnum.InspirationFrash]);
            }
        }

        public sealed override CardConfig MakeConfig()
        {
            var cardConfig = DefaultConfig();
            SetCardConfigDefaults(cardConfig, this);
            SetBothKeywords(cardConfig, Keyword.Accuracy | Keyword.Upgrade | Keyword.Battlefield);
            SetBothRelativeKeywords(cardConfig, Keyword.Battlefield);
            SetBothRelativeEffects(cardConfig, [nameof(Inspiration)]);
            SetBothRelativeCards(cardConfig, [nameof(InspirationCard)]);
            // for 2 stack of Inspiration
            cardConfig.Value1 = 1;
            cardConfig.UpgradedValue1 = 2;
            // add two InspirationCard to draw pile
            cardConfig.Value2 = 2;
            cardConfig.Damage = 18;
            cardConfig.UpgradedDamage = 23;
            cardConfig.GunName = GunNameID.GetGunFromId(4052); // unused Enemy Koishi attack
            cardConfig.Colors = [ManaColor.Green, ManaColor.Black];
            cardConfig.Cost = new ManaGroup
            {
                Green = 2,
                Black = 2,
                Any = 1
            };
            cardConfig.UpgradedCost = new ManaGroup
            {
                Green = 2,
                Black = 1,
                Any = 2
            };
            cardConfig.Type = CardType.Attack;
            cardConfig.TargetType = TargetType.AllEnemies;
            cardConfig.Rarity = Rarity.Rare;

            return cardConfig;
        }

        [EntityLogic(typeof(InspirationFrashDef))]
        public sealed class InspirationFrash : Card
        {
            protected override IEnumerable<BattleAction> Actions(UnitSelector selector, ManaGroup consumingMana, Interaction precondition)
            {
                yield return AttackAction(selector);
                if (Battle.BattleShouldEnd)
                {
                    yield break;
                }
                yield return BuffAction<Inspiration>(Value1);
                yield return new AddCardsToDrawZoneAction(Library.CreateCards<InspirationCard>(Value2), DrawZoneTarget.Top);
                // upgrade all InspirationCard in the current battle
                yield return new UpgradeCardsAction(from card in Battle.EnumerateAllCardsButExile()
                                                    where card.CanUpgradeAndPositive && card is InspirationCard
                                                    select card);
                yield break;
            }
        }
    }
}
