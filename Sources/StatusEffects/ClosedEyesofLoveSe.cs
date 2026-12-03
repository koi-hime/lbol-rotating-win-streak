using System.Collections.Generic;
using System.Linq;
using JetBrains.Annotations;
using LBoL.Base;
using LBoL.ConfigData;
using LBoL.Core;
using LBoL.Core.Battle;
using LBoL.Core.Battle.BattleActions;
using LBoL.Core.Cards;
using LBoL.Core.StatusEffects;
using LBoL.Core.Units;
using LBoL.EntityLib.Cards.Character.Koishi;
using LBoL.EntityLib.StatusEffects.Neutral.TwoColor;
using LBoLEntitySideloader;
using LBoLEntitySideloader.Attributes;
using LBoLEntitySideloader.Entities;
using LBoLEntitySideloader.Resource;
using UnityEngine;

namespace EmotionalSurge.Sources.StatusEffects
{
    public sealed class ClosedEyesofLoveSeDef : StatusEffectTemplate
    {
        public override IdContainer GetId()
        {
            return nameof(ClosedEyesofLoveSe);
        }

        public override Sprite LoadSprite()
        {
            return ResourceLoader.LoadSprite("ClosedEyesofLoveSe.png", embeddedSource);
        }

        /// <summary>
        /// <para>
        /// <b>Identity and ordering</b><br/>
        /// <c>Id</c> — leave blank; it is assigned by <c>GetId()</c> at runtime.<br/>
        /// <c>Order</c> — default priority for reactors/handlers. 
        /// Priority argument on reactors/handlers can also be used instead. Priority 10 is normal<br/>
        /// <c>Type</c> — Positive, Negative, or Special. Special effects do not
        /// interact with most of the game's mechanics (e.g. Event Horizon's game-over effect).
        /// </para>
        /// <para>
        /// <b>Display</b><br/>
        /// <c>IsVerbose</c> — whether the effect has a "Brief" description. The brief
        /// text is set in YAML under the <c>Brief:</c> node and is used as the status
        /// description outside of battle. Set this when a generic effect (Firepower,
        /// Flawless, etc.) may need to appear as a card tooltip; otherwise false is fine.<br/>
        /// <c>Keywords</c> — keyworrds to show up as related tooltips; default <c>Keyword.None</c>.<br/>
        /// <c>RelativeEffects</c> — list of effect to show up as related tooltips (use <c>nameof(Seclass)</c>); default empty.
        /// <c>VFX</c> — presumably VFX when applying the SE? (Untested); default <c>"Default"</c>.<br/>
        /// <c>VFXloop</c> — vfx loop while status exists. See <see cref="Grace"/>'s configs; default <c>"Default"</c>.<br/>
        /// <c>SFX</c> — sound effect when applying the SE? (Untested); default <c>"Default"</c>.
        /// </para>
        /// <para>
        /// <b>Stacking and levels</b><br/>
        /// <c>IsStackable</c> — can the same status be applied on top of itself?
        /// Almost status effects set this true. Most unstackable just have no level.<br/>
        /// <c>HasLevel</c> — does the effect carry a stack count? Most ability effects
        /// do, letting them grow stronger when additional copies of the same ability
        /// are played. Fire of Ena (<see cref="ModuoluoFireSe"/>), for example, deals
        /// damage equal to <c>stacks × rainbow_mana_spent</c>.<br/>
        /// <c>LevelStackType</c> — how levels combine when the effect is applied while
        /// already present. Ignored when <c>HasLevel</c> is false:
        /// <br/>  • <c>StackType.Add</c> — sum the two levels (most common).
        /// <br/>  • <c>StackType.Max</c> — take the higher level.
        /// <br/>  • <c>StackType.Min</c> — take the lower level.
        /// <br/>  • <c>StackType.Keep</c> — keep the existing level.
        /// <br/>  • <c>StackType.Overwrite</c> — discard the existing level and use the new one.
        /// <br/>
        /// <c>StackActionTriggerLevel</c> — if set, the effect is removed and its
        /// <c>StatusAction</c> runs upon reaching this level. Charge
        /// (<see cref="Charging"/>) uses 8, applying Burst when it maxes out.
        /// </para>
        /// <para>
        /// <b>Duration</b><br/>
        /// <c>HasDuration</c> — does the status expire after a number of turns?
        /// Frail, Weak, Vulnerable, etc. all expire this way.<br/>
        /// <c>DurationStackType</c> — how durations combine; default <c>StackType.Add</c>.<br/>
        /// <c>DurationDecreaseTiming</c> — when the duration ticks down; default <c>DurationDecreaseTiming.Custom</c>.
        /// </para>
        /// <para>
        /// <b>Counters</b><br/>
        /// <c>HasCount</c> — whether the icon displays a counter for tracking an
        /// auxiliary value. Rain of Hell (<see cref="HekaHellRainSe"/>) uses it to show
        /// the total damage that will be dealt at end of turn.<br/>
        /// <c>CountStackType</c> — how counters combine; default <c>StackType.Keep</c>.<br/>
        /// <c>LimitStackType</c> — Undocumented; default <c>StackType.Keep</c>.<br/>
        /// <c>ShowPlusByLimit</c> — undocumented; default false.
        /// </para>
        /// </summary>
        public override StatusEffectConfig MakeConfig()
        {
            var seConfig = DefaultConfig();
            seConfig.Type = StatusEffectType.Special;
            seConfig.IsStackable = true;
            seConfig.HasLevel = true;
            seConfig.LevelStackType = StackType.Add;
            seConfig.IsVerbose = true;
            return seConfig;
        }

        public override LocalizationOption LoadLocalization()
        {
            return statusEffectsBatchLoc.AddEntity(this);
        }

        [EntityLogic(typeof(ClosedEyesofLoveSeDef))]
        public sealed class ClosedEyesofLoveSe : StatusEffect
        {
            [UsedImplicitly]
            public ManaGroup Mana
            {
                get
                {
                    if (base.Limit != 1)
                    {
                        return ManaGroup.Anys(1);
                    }
                    return ManaGroup.Empty;
                }
            }

            protected override void OnAdded(Unit unit)
            {
                ReactOwnerEvent(Battle.CardUsed, new EventSequencedReactor<CardUsingEventArgs>(OnCardUsed));
                SetMana(Battle.EnumerateAllCards());
                HandleOwnerEvent(Battle.CardsAddedToDiscard, new GameEventHandler<CardsEventArgs>(this.OnAddCard));
                HandleOwnerEvent(Battle.CardsAddedToHand, new GameEventHandler<CardsEventArgs>(this.OnAddCard));
                HandleOwnerEvent(Battle.CardsAddedToExile, new GameEventHandler<CardsEventArgs>(this.OnAddCard));
                HandleOwnerEvent(Battle.CardsAddedToDrawZone, new GameEventHandler<CardsAddingToDrawZoneEventArgs>(this.OnCardsAddedToDrawZone));
            }

            private IEnumerable<BattleAction> OnCardUsed(CardUsingEventArgs args)
            {
                if (Battle.BattleShouldEnd)
                {
                    yield break;
                }
                if (args.Card is KoishiBlockB)
                {
                    base.NotifyActivating();
                    yield return new CastBlockShieldAction(Battle.Player, 0, Level, BlockShieldType.Direct, true);
                }
            }

            private void SetMana(IEnumerable<Card> card)
            {
                List<Card> KoishiBlockBCard = [.. card.Where(card => card is KoishiBlockB)];
                if (KoishiBlockBCard.Count > 0)
                {
                    base.NotifyActivating();
                    foreach (Card cards in KoishiBlockBCard)
                    {
                        cards.SetBaseCost(Mana);
                    }
                }
            }

            private void OnAddCard(CardsEventArgs args)
            {
                this.SetMana(args.Cards);
            }

            private void OnCardsAddedToDrawZone(CardsAddingToDrawZoneEventArgs args)
            {
                this.SetMana(args.Cards);
            }
        }
    }
}
