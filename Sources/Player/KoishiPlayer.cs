using UnityEngine;
using Cysharp.Threading.Tasks;

using LBoL.ConfigData;
using LBoL.Core.Units;

using LBoLEntitySideloader.Attributes;
using LBoLEntitySideloader.Entities;
using LBoLEntitySideloader.Resource;

using LBoLEntitySideloader;

using EmotionalSurge.Utilities.Image;
using EmotionalSurge.Sources.Loadouts;
using static LBoLEntitySideloader.Entities.CardTemplate;
//using SampleCharacterMod.BattleActions;

namespace EmotionalSurge.Sources.Player
{
    public sealed class KoishiPlayerDef : PlayerUnitTemplate
    {
        public KoishiPlayerDef()
        {
            AddLoadout(
                VanillaCharNames.Koishi,
                KoishiLoadouts.UltimateSkillC,
                KoishiLoadouts.ExhibitB,
                KoishiLoadouts.DeckB,
                3
            );
        }

        public UniTask<Sprite>? LoadSpellPortraitAsync { get; private set; }

        // private const string _id = nameof(KoishiPlayer);
        private const string _id = nameof(VanillaCharNames.Koishi);
        public string Id { get; } = _id;

        public override IdContainer GetId()
        {
            return Id;
        }

        public override LocalizationOption LoadLocalization()
        {
            return playerBatchLoc.AddEntity(this);
        }

        public override PlayerImages LoadPlayerImages()
        {
            return ImageLoaderUtilities.LoadPlayerImages(VanillaCharNames.Koishi);
        }

        public override PlayerUnitConfig MakeConfig()
        {
            return KoishiLoadouts.KoishiUnitConfig;
        }

        // [EntityLogic(typeof(KoishiPlayerDef))]
        // public sealed class KoishiPlayer : PlayerUnit
        // {
        // }
    }
}
