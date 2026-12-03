using System.Collections.Generic;
using System.Linq;
using EmotionalSurge.Sources.Packs;
using JetBrains.Annotations;
using LBoL.Base;
using LBoL.ConfigData;
using LBoL.Core;
using LBoL.Core.Battle;
using LBoL.Core.Battle.BattleActions;
using LBoL.Core.Cards;
using LBoL.EntityLib.Cards.Character.Koishi;
using LBoL.EntityLib.Cards.Enemy;
using LBoL.EntityLib.StatusEffects.Koishi;
using LBoLEntitySideloader;
using LBoLEntitySideloader.Attributes;

namespace EmotionalSurge.Sources.Cards
{
    public sealed class ParanoiaSweetsDef : KoishiBaseCardTemplate
    {
        public override string CardId { get { return EmotionalSurgePackDefBase.CardsDict[CardsEnum.ParanoiaSweets]; } }

        public sealed class ParanoiaSweetsPackDef : EmotionalSurgePackDefBase
        {
            public override IdContainer GetId()
            {
                return GenerateUniquePackId(CardsDict[CardsEnum.ParanoiaSweets]);
            }
        }

        public sealed override CardConfig MakeConfig()
        {
            var cardConfig = DefaultConfig();
            SetCardConfigDefaults(cardConfig, this);
            SetBothKeywords(cardConfig, Keyword.Replenish | Keyword.Retain | Keyword.Battlefield | Keyword.Debut);
            SetBothRelativeKeywords(cardConfig, Keyword.Exile);
            SetBothRelativeCards(cardConfig, [nameof(BlackEpiphany), nameof(Bribery), nameof(Frog), nameof(Payment), nameof(LoveLetter)]);
            cardConfig.Colors = [ManaColor.Black, ManaColor.Green];
            cardConfig.Cost = new ManaGroup
            {
                Black = 1,
                Green = 1,
            };
            cardConfig.UpgradedCost = new ManaGroup
            {
                Black = 1,
                Green = 1,
            };
            cardConfig.Mana = new ManaGroup
            {
                Black = 1,
                Green = 1,
            };
            cardConfig.Type = CardType.Skill;
            cardConfig.TargetType = TargetType.Self;
            cardConfig.Rarity = Rarity.Rare;
            // heal value
            cardConfig.Value1 = 2;
            cardConfig.UpgradedValue1 = 4;
            // status exile value
            cardConfig.Value2 = 2;
            cardConfig.UpgradedValue2 = 3;
            cardConfig.Illustrator = "京田スズカ";

            return cardConfig;
        }

        [EntityLogic(typeof(ParanoiaSweetsDef))]
        public sealed class ParanoiaSweets : Card
        {
            [UsedImplicitly]
            public int HealProcCount = 0;
            [UsedImplicitly]
            public int HealCount = 2;
            [UsedImplicitly]
            public int MaxHealCount = 2;

            protected override string GetBaseDescription()
            {
                // if there's active battle, process description checking
                DoLog("starting description checking");
                if (Battle != null)
                {
                    DoLog("battle is active");

                    DoLog("debut & heal - checking");
                    if (!DebutActive && !HealActive())
                    {
                        DoLog("debut & heal - both disabled ");
                        return GetExtraDescription3;
                    }

                    DoLog("debut - checking");
                    if (!DebutActive)
                    {
                        DoLog("debut - disabled");
                        return GetExtraDescription1;
                    }

                    DoLog("heal - checking");
                    if (!HealActive())
                    {
                        DoLog("heal - disabled");
                        return GetExtraDescription2;
                    }
                }

                DoLog("fallback base description - mainly when no battle");
                // this needs base so the correct `GetBaseDescription()` is called and recursion doesn't happen
                return base.GetBaseDescription();
            }

            /// <summary>
            /// The active effect (when played) of this card is to remove all debuffs.
            /// This is the only effect that is applied when the card is played.
            /// Testing if should be Debut type effect.
            /// </summary>
            /// <param name="selector"></param>
            /// <param name="consumingMana"></param>
            /// <param name="precondition"></param>
            /// <returns></returns>
            protected override IEnumerable<BattleAction> Actions(UnitSelector selector, ManaGroup consumingMana, Interaction precondition)
            {
                // SakuyaTea and other Vanilla Debut cards use `TriggeredAnyhow instead
                // of DebutActive for the Actions method, so we'll try this.
                if (TriggeredAnyhow)
                {
                    yield return new RemoveAllNegativeStatusEffectAction(Battle.Player);
                    DecreaseBaseCost(Mana);
                }
            }

            public override IEnumerable<BattleAction> OnTurnEndingInHand()
            {
                if (Battle.Player.HasStatusEffect<Tired>())
                {
                    NotifyActivating();
                    yield return new RemoveStatusEffectAction(Battle.Player.GetStatusEffect<Tired>());
                }
                yield break;
            }

            /// <summary>
            /// Card will heal for an amount on retain.
            /// capped by `MaxHealCount`
            /// </summary>
            public override IEnumerable<BattleAction> OnRetain()
            {
                if (HealActive())
                {
                    NotifyActivating();
                    yield return HealAction(Value1);
                    this.HealProcCount++;
                    this.HealCount -= 1;
                }
            }

            private bool HealActive()
            {
                return this.HealProcCount < this.MaxHealCount;
            }

            protected override void OnEnterBattle(BattleController battle)
            {
                ReactBattleEvent(Battle.Player.TurnStarting, new EventSequencedReactor<UnitEventArgs>(OnPlayerTurnStarted));
            }

            private IEnumerable<BattleAction> OnPlayerTurnStarted(UnitEventArgs args)
            {
                // Do not exile Frog or Love Letter Status cards; these are enemy specific statuses and exiling them will cause issues for these fights.
                List<Card> statusCardsThatAreNotFrogOrLoveLetter =
                    [.. Battle.EnumerateAllCardsButExile().Where(card => card.CardType == CardType.Status && card is not (Bribery or Frog or LoveLetter or Payment))];
                if (Zone != CardZone.Hand || statusCardsThatAreNotFrogOrLoveLetter.Count == 0)
                {
                    yield break;
                }
                if (statusCardsThatAreNotFrogOrLoveLetter.Count > Value2)
                {
                    statusCardsThatAreNotFrogOrLoveLetter.RemoveRange(Value2, statusCardsThatAreNotFrogOrLoveLetter.Count - Value2);
                }
                NotifyActivating();
                yield return new ExileManyCardAction(statusCardsThatAreNotFrogOrLoveLetter);
                yield break;
            }
        }
    }
}
