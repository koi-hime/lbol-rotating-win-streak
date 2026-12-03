using System;
using LBoL.Base.Extensions;
using LBoL.ConfigData;

using LBoLEntitySideloader;
using LBoLEntitySideloader.Entities;
using LBoLEntitySideloader.Resource;

namespace EmotionalSurge.Sources.Packs
{
    public abstract class BoosterPackBase : PackTemplate
    {
        public abstract string PackIdValue { get; }

        protected static string BuildUniquePackId(string packId, string uniqueId)
            => $"{packId}-{uniqueId}";

        public override IdContainer GetId()
        {
            return PackIdValue;
        }

        /// <summary>
        /// ! This is intended to set up the pack config for booster packs, but it does nothing from what i've observed
        /// just leaving it here for future updates if `MakeConfig` ever appears to be working as intended.
        /// perhaps this is supposed to allow the cards to be togglable individually
        /// for now though, we need to make individual packs for each card
        /// </summary>
        /// <returns>PackConfig</returns>
        public virtual new PackConfig MakeConfig()
        {
            var conf = this.DefaultConfig();
            conf.Id = this.GetId();

            conf.CardList = null;

            DoLog($"{PackIdValue} PackConfig: {conf}");

            return conf;
        }

        public abstract override PackIcons LoadPackIcon();


        public sealed override LocalizationOption LoadLocalization()
        {
            return packBatchLoc.AddEntity(this);
        }

        /// <summary>
        /// this is for setting the booster pack for the card config
        /// this is the only way i am able to get booster packs working<br/>
        /// the example `PackTemplate` `DeezPackDef`
        /// in `LBoL-Entity-Sideloader/src/Random-Examples/PlayerUnitExamples.cs`
        /// wasn't really of much help<br/><br/>
        ///
        /// With the update for in-game config menu support
        /// So far, this setting doesn't update live in game, so will require a hard restart
        /// don't know how to make it hot reload yet<br/><br/>
        ///
        /// By adding the unique id to the pack Id, we can make the cards individually togglable.
        /// They are technically different booster packs, but they are displayed as the same booster pack name
        /// as what the yaml is.
        /// </summary>
        /// <param name="config"></param>
        /// <param name="basePackId">The pack ID to use when individual booster packs are disabled.</param>
        /// <param name="uniquePackId">
        /// The card's unique ID, used to create its individual booster pack ID.<br/>
        /// Most of the time, this should probably by the config's card Id, to keep things simple
        /// </param>
        /// <param name="setPacksIndividually">
        /// When true, packs will be set individually; on by default.<br/>
        /// If you want a booster pack to contain mulitple cards for the basePackId, set this to false.
        /// </param>
        public static void SetBoosterPackForCard(CardConfig config, string basePackId, string uniquePackId, bool setPacksIndividually)
        {
            string generatedPackId;
            try
            {
                var isSet = !uniquePackId.IsNullOrEmpty();
                var boosterCardsSetIndividiually = SetKoishiCardsAsBoosterPacks.Value && setPacksIndividually;

                generatedPackId = isSet && boosterCardsSetIndividiually ?
                    BuildUniquePackId(basePackId, uniquePackId)
                    : basePackId;

                if (!isSet)
                {
                    DoLog($"ERROR: {config.Id} doesn't have an Individual Booster Pack set; Defaulting to `{basePackId}`.", BepInEx.Logging.LogLevel.Error);
                }

            }
            catch (Exception e)
            {
                DoLog($"ERROR: Any error occurred while setting booster packs for {config.Id}; Defaulting to `{basePackId}`.\n {e}", BepInEx.Logging.LogLevel.Error);
                generatedPackId = basePackId;
            }

            // ! this is where the final booster pack set is done.
            config.Pack = generatedPackId;

            DoLog($"Card: {config.Id}, Pack: {config.Pack}");
        }
    }
}
