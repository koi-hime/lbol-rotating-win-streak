using System.Collections.Generic;
using LBoL.Base;
using LBoL.ConfigData;
using LBoL.Core;
using LBoL.Core.Battle;
using LBoL.Core.Battle.BattleActions;
using LBoL.Core.Cards;
using LBoL.Core.StatusEffects;
using LBoL.Core.Units;
using LBoL.EntityLib.Cards.Character.Koishi;
using LBoL.EntityLib.StatusEffects.Koishi;
using LBoLEntitySideloader;
using LBoLEntitySideloader.Attributes;
using LBoLEntitySideloader.Entities;
using LBoLEntitySideloader.Resource;
using UnityEngine;

namespace EmotionalSurge.Sources.StatusEffects
{
    public sealed class UnconsciousLoveCallSeDef : StatusEffectTemplate
    {
        public override IdContainer GetId()
        {
            return nameof(UnconsciousLoveCallSe);
        }

        public override Sprite LoadSprite()
        {
            return ResourceLoader.LoadSprite("UnconsciousLoveCallSe.png", embeddedSource);
        }

        public override StatusEffectConfig MakeConfig()
        {
            var seConfig = DefaultConfig();
            seConfig.Type = StatusEffectType.Positive;
            seConfig.Keywords = Keyword.Accuracy | Keyword.FollowCard | Keyword.FollowAttack;
            seConfig.RelativeEffects = [nameof(KoishiPhoneSe)];
            seConfig.IsStackable = false;
            seConfig.HasLevel = false;
            seConfig.IsVerbose = true;
            seConfig.SFX = "电话铃声";
            return seConfig;
        }

        public override LocalizationOption LoadLocalization()
        {
            return statusEffectsBatchLoc.AddEntity(this);
        }

        [EntityLogic(typeof(UnconsciousLoveCallSeDef))]
        public sealed class UnconsciousLoveCallSe : StatusEffect
        {
            protected override void OnAdded(Unit unit)
            {
                if (unit is not PlayerUnit)
                {
                    Debug.LogWarning(DebugName + " should not apply to non-player unit.");
                    React(new RemoveStatusEffectAction(this, true, 0.1f));
                    return;
                }
                if (Owner.HasStatusEffect<KoishiPhoneSe>() && !Highlight)
                    Highlight = true;
                HandleOwnerEvent(Owner.DamageDealing, new GameEventHandler<DamageDealingEventArgs>(OnDamageDealing));
                ReactOwnerEvent(Battle.CardUsed, new EventSequencedReactor<CardUsingEventArgs>(OnCardUsed));
            }

            private void OnDamageDealing(DamageDealingEventArgs args)
            {
                if (args.DamageInfo.DamageType == DamageType.Attack)
                {
                    if ((args.ActionSource is Card card && (card.HasKeyword(Keyword.FollowCard) || card.HasKeyword(Keyword.FollowAttack) || card is KoishiKiss or KoishiDance or YaoguaiLaser))
                        || Battle.Player.HasStatusEffect<KoishiPhoneSe>())
                    {
                        DamageInfo damageInfo = args.DamageInfo;
                        damageInfo.IsAccuracy = true;
                        args.DamageInfo = damageInfo;
                    }
                    args.AddModifier(this);
                    if (args.Cause != ActionCause.OnlyCalculate)
                    {
                        NotifyActivating();
                    }
                }
            }

            private IEnumerable<BattleAction> OnCardUsed(CardUsingEventArgs args)
            {
                if (args.Card is KoishiPhone && !Highlight)
                {
                    Highlight = true;
                }
                yield break;
            }
        }
    }
}
