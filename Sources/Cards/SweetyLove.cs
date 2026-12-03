using System.Collections.Generic;
using EmotionalSurge.Sources.Packs;
using LBoL.Base;
using LBoL.ConfigData;
using LBoL.Core;
using LBoL.Core.Battle;
using LBoL.Core.Battle.BattleActions;
using LBoL.Core.Cards;
using LBoL.Core.StatusEffects;
using LBoL.Core.Units;
using LBoLEntitySideloader;
using LBoLEntitySideloader.Attributes;
using LBoLEntitySideloader.ExtraFunc.GunHelpers;

namespace EmotionalSurge.Sources.Cards
{
    public sealed class SweetyLoveDef : KoishiBaseCardTemplate
    {
        public override string CardId { get { return EmotionalSurgePackDefBase.CardsDict[CardsEnum.SweetyLove]; } }

        public sealed class SweetyLovePackDef : EmotionalSurgePackDefBase
        {
            public override IdContainer GetId()
            {
                return GenerateUniquePackId(CardsDict[CardsEnum.SweetyLove]);
            }
        }

        public sealed override CardConfig MakeConfig()
        {
            var cardConfig = DefaultConfig();
            SetCardConfigDefaults(cardConfig, this);
            SetBothKeywords(cardConfig, Keyword.FollowAttack);
            SetBothRelativeKeywords(cardConfig, Keyword.Exile | Keyword.Ethereal);
            SetBothRelativeEffects(cardConfig, [nameof(Weak)]);
            cardConfig.Value1 = 1;
            cardConfig.UpgradedValue1 = 2;
            cardConfig.Value2 = 2;
            cardConfig.UpgradedValue2 = 2;
            cardConfig.Illustrator = "京田スズカ";// I love Suzuka Kyouda!
            cardConfig.Damage = 8;
            cardConfig.UpgradedDamage = 11;
            cardConfig.GunName = GunNameID.GetGunFromId(15130);
            cardConfig.GunNameBurst = GunNameID.GetGunFromId(15132);
            cardConfig.Colors = [ManaColor.Black];
            cardConfig.Cost = new ManaGroup
            {
                Black = 2,
                Any = 1,
            };
            cardConfig.UpgradedCost = new ManaGroup
            {
                Black = 1,
                Any = 1,
            };
            cardConfig.Type = CardType.Attack;
            cardConfig.TargetType = TargetType.SingleEnemy;
            cardConfig.Rarity = Rarity.Rare;

            return cardConfig;
        }

        [EntityLogic(typeof(SweetyLoveDef))]
        public sealed class SweetyLove : Card
        {
            protected override IEnumerable<BattleAction> Actions(UnitSelector selector, ManaGroup consumingMana, Interaction precondition)
            {
                CardGuns = new Guns(
                [
                    Config.GunName,
                    Config.GunNameBurst
                ]);

                // Apply Weak first before damage, so that if the enemy counters on damage taken or death, the Weak debuff will be applied first.
                // example of this are Orin's spirit summons that counter on death, and the Weak debuff will be applied to them before they death counterattack (which does attack damage).
                if (Value1 > 0)
                {
                    EnemyUnit selectedEnemy = selector.SelectedEnemy;
                    yield return DebuffAction<Weak>(selectedEnemy, 0, Value1, 0, 0, true, 0.2f);
                }

                foreach (GunPair gunPair in CardGuns.GunPairs)
                {
                    yield return AttackAction(selector, gunPair);
                }
                if (Battle.BattleShouldEnd)
                {
                    yield break;
                }
                yield return new FollowAttackAction(selector, 2, false);
            }

            /// <summary>
            /// The intented purpose of this is to return this card back
            /// to its previous location when it is exiled by any direct exile effect.
            /// </summary>
            /// <remarks>
            /// When exiled by Ethereal, it will stay in the exile pile.
            /// </remarks>
            /// <param name="srcZone">Where the card was at on Exile</param>
            /// <returns></returns>
            public override IEnumerable<BattleAction> OnExile(CardZone srcZone)
            {
                if (IsExile || IsEthereal)
                {
                    yield break;
                }
                if (Zone == CardZone.Exile)
                {
                    yield return new MoveCardAction(this, CardZone.Hand);
                }
                yield break;
            }

            public override IEnumerable<BattleAction> AfterUseAction()
            {
                yield return EchoCloneAction();
                if (IsExile)
                {
                    yield return new ExileCardAction(this);
                }
                if (Zone == CardZone.PlayArea)
                {
                    yield return new MoveCardAction(this, CardZone.Discard);
                }
                int count = PlayCount + 1;
                PlayCount = count;
                yield break;
            }

            public override IEnumerable<BattleAction> AfterFollowPlayAction()
            {
                yield return EchoCloneAction();
                if (IsExile)
                {
                    yield return new ExileCardAction(this);
                }
                if (Zone == CardZone.FollowArea)
                {
                    yield return new MoveCardAction(this, CardZone.Discard);
                }
                int count = PlayCount + 1;
                PlayCount = count;
                yield break;
            }
        }
    }
}
