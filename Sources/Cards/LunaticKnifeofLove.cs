using System.Collections.Generic;
using EmotionalSurge.Sources.Packs;
using LBoL.Base;
using LBoL.ConfigData;
using LBoL.Core;
using LBoL.Core.Battle;
using LBoL.Core.Cards;
using LBoL.Core.StatusEffects;
using LBoL.EntityLib.Cards.Character.Koishi;
using LBoL.EntityLib.StatusEffects.Koishi;
using LBoLEntitySideloader;
using LBoLEntitySideloader.Attributes;
using LBoLEntitySideloader.ExtraFunc.GunHelpers;
using LBoLEntitySideloader.Resource;

namespace EmotionalSurge.Sources.Cards
{
    public sealed class LunaticKnifeofLoveDef : KoishiBaseCardTemplate
    {
        public override string CardId { get { return EmotionalSurgePackDefBase.CardsDict[CardsEnum.LunaticKnifeofLove]; } }

        public sealed override CardImages LoadCardImages()
        {
            return GetCardImages(GetId(), UniqueId, true);
        }

        public sealed class LunaticKnifeofLovePackDef : EmotionalSurgePackDefBase
        {
            public override IdContainer GetId()
            {
                return GenerateUniquePackId(CardsDict[CardsEnum.LunaticKnifeofLove]);
            }
        }

        public sealed override CardConfig MakeConfig()
        {
            var cardConfig = DefaultConfig();
            SetCardConfigDefaults(cardConfig, this);
            SetBothRelativeEffects(cardConfig, [nameof(Graze), nameof(MoodPassion)]);
            SetBothRelativeCards(cardConfig, [nameof(LunaticPassion)]);
            cardConfig.Damage = 20;
            cardConfig.UpgradedDamage = 26;
            cardConfig.GunName = GunNameID.GetGunFromId(15111);// Transference Blade (Passion)
            cardConfig.Colors = [ManaColor.Green, ManaColor.Black, ManaColor.Red];
            cardConfig.Cost = new ManaGroup
            {
                Green = 1,
                Black = 1,
                Red = 1,
            };
            cardConfig.UpgradedCost = new ManaGroup
            {
                Black = 1,
                Red = 1,
            };
            cardConfig.Type = CardType.Attack;
            cardConfig.TargetType = TargetType.SingleEnemy;
            cardConfig.Rarity = Rarity.Rare;
            cardConfig.Keywords = Keyword.Accuracy;
            cardConfig.UpgradedKeywords = Keyword.Accuracy | Keyword.FollowCard;
            // This card with high amount of Scry effect is too strong. it should be low amount.
            // Scry caused some error when used by Dream follow up.
            //cardConfig.Scry = 1;
            //cardConfig.UpgradedScry = 2;
            // for 1/2 stack of graze
            cardConfig.Value1 = 1;
            cardConfig.UpgradedValue1 = 2;
            cardConfig.SubIllustrator = ["Inrro"];

            return cardConfig; // this is the default config with single target tuning
        }

        [EntityLogic(typeof(LunaticKnifeofLoveDef))]
        public sealed class LunaticKnifeofLove : Card
        {
            protected override IEnumerable<BattleAction> Actions(UnitSelector selector, ManaGroup consumingMana, Interaction precondition)
            {
                if (!Battle.Player.HasStatusEffect<LunaticPassionSe>())
                {
                    yield return BuffAction<LunaticPassionSe>();
                }
                yield return BuffAction<MoodPassion>();
                yield return AttackAction(selector);
                if (Battle.BattleShouldEnd)
                {
                    yield break;
                }
                yield return BuffAction<Graze>(Value1);
            }
        }
    }
}
