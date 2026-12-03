using System.Collections.Generic;
using EmotionalSurge.Sources.Packs;
using LBoL.Base;
using LBoL.ConfigData;
using LBoL.Core.Cards;
using LBoLEntitySideloader.Entities;
using LBoLEntitySideloader.ExtraFunc;
using static LBoLEntitySideloader.Entities.CardTemplate;

namespace EmotionalSurge.Utilities
{
    public sealed partial class EmotionalSurgeUtilities
    {
        /// <summary>
        /// 
        /// </summary>
        /// <param name="config">the cardConfig</param>
        /// <param name="template">the cardTemplate</param>
        /// <param name="basePackId">The pack ID to use when individual booster packs are disabled.</param>
        /// <param name="setPacksIndividually">
        /// When true, packs will be set individually; on by default.<br/>
        /// If you want a booster pack to contain mulitple cards for the basePackId, set this to false.
        /// </param>
        /// <param name="unfinished">
        /// sets if the card is unfinished or not<br/>
        /// doesn't appear to do anything though?
        /// </param>
        public static void SetCardConfigDefaults(CardConfig config, CardTemplate template, string basePackId = EmotionalSurgePackDefBase.PackId, bool setPacksIndividually = true, bool unfinished = true)
        {
            var cardId = template.GetId();
            config.Id = cardId;

            config.Index = CardIndexGenerator.GetUniqueIndex(config);

            config.Owner = VanillaCharNames.Koishi;
            config.Unfinished = unfinished;
            config.Illustrator = "ユメイル";
            config.EmptyDescription = false;

            BoosterPackBase.SetBoosterPackForCard(
                config,
                basePackId,
                cardId,
                setPacksIndividually);
        }

        /// <summary>
        /// Sets both the normal and upgraded keywords of a card config to the same value.
        /// This is useful for cards that have the same keywords in both their normal and upgraded forms
        /// </summary>
        /// <param name="config"></param>
        /// <param name="keyword"></param>
        public static void SetBothKeywords(CardConfig config, Keyword keyword)
        {
            config.Keywords = keyword;
            config.UpgradedKeywords = keyword;
        }

        /// <summary>
        /// Sets both the normal and upgraded relative keywords of a card config to the same value.
        /// This is useful for cards that have the same relative keywords in both their normal and upgraded forms
        /// </summary>
        /// <param name="config"></param>
        /// <param name="relativeKeyword"></param>
        public static void SetBothRelativeKeywords(CardConfig config, Keyword relativeKeyword)
        {
            config.RelativeKeyword = relativeKeyword;
            config.UpgradedRelativeKeyword = relativeKeyword;
        }

        /// <summary>
        /// Sets both the normal and upgraded relative effects of a card config to the same value.
        /// This is useful for cards that have the same relative effects in both their normal and upgraded forms
        /// </summary>
        /// <param name="config"></param>
        /// <param name="relativeEffects"></param>
        public static void SetBothRelativeEffects(CardConfig config, IReadOnlyList<string> relativeEffects)
        {
            config.RelativeEffects = relativeEffects;
            config.UpgradedRelativeEffects = relativeEffects;
        }

        /// <summary>
        /// Sets both the normal and upgraded relative cards of a card config to the same value.
        /// This is useful for cards that have the same relative cards in both their normal and upgraded forms
        /// </summary>
        /// <param name="config"></param>
        /// <param name="relativeCards"></param>
        public static void SetBothRelativeCards(CardConfig config, IReadOnlyList<string> relativeCards)
        {
            config.RelativeCards = relativeCards;
            config.UpgradedRelativeCards = relativeCards;
        }

        /// <summary>
        /// Return number of times in battle card is played.
        /// </summary>
        /// <param name="card">the card being played</param>
        /// <returns>if Debut effect is active</returns>
        public static int CardBattlePlayCount(Card card)
        {
            return card.Battle.BattleCardPlayHistory.Count;
        }
    }
}
