using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

using LBoL.ConfigData;
using LBoLEntitySideloader.Resource;

using EmotionalSurge.Sources.Cards;

namespace EmotionalSurge.Sources.Packs
{
    public enum CardsEnum
    {
        ClosedEyesOfLove,
        GeneticsOfTheUnconscious,
        GrowingPain,
        InspirationFrash,
        LunaticKnifeofLove,
        ParanoiaSweets,
        PassionateHeartBurst,
        SweetyLove,
        UnconsciousLoveCall
    };

    public abstract class EmotionalSurgePackDefBase : BoosterPackBase
    {
        public const string PackId = "EmotionalSurge";

        public sealed override string PackIdValue => PackId;


        protected static string GenerateUniquePackId(string uniqueId)
            => BuildUniquePackId(PackId, uniqueId);

        private static readonly string ClosedEyesOfLove = nameof(ClosedEyesofLoveDef.ClosedEyesofLove);
        private static readonly string GeneticsOfTheUnconscious = nameof(GeneticsoftheUnconsciousDef.GeneticsoftheUnconscious);
        private static readonly string GrowingPain = nameof(GrowingPainDef.GrowingPain);
        private static readonly string InspirationFrash = nameof(InspirationFrashDef.InspirationFrash);
        private static readonly string LunaticKnifeofLove = nameof(LunaticKnifeofLoveDef.LunaticKnifeofLove);
        private static readonly string ParanoiaSweets = nameof(ParanoiaSweetsDef.ParanoiaSweets);
        private static readonly string PassionateHeartBurst = nameof(PassionateHeartBurstDef.PassionateHeartBurst);
        private static readonly string SweetyLove = nameof(SweetyLoveDef.SweetyLove);
        private static readonly string UnconsciousLoveCall = nameof(UnconsciousLoveCallDef.UnconsciousLoveCall);

        public readonly static ReadOnlyDictionary<CardsEnum, string> CardsDict
        = new(new Dictionary<CardsEnum, string>
        {
            [CardsEnum.ClosedEyesOfLove] = ClosedEyesOfLove,
            [CardsEnum.GeneticsOfTheUnconscious] = GeneticsOfTheUnconscious,
            [CardsEnum.GrowingPain] = GrowingPain,
            [CardsEnum.InspirationFrash] = InspirationFrash,
            [CardsEnum.LunaticKnifeofLove] = LunaticKnifeofLove,
            [CardsEnum.ParanoiaSweets] = ParanoiaSweets,
            [CardsEnum.PassionateHeartBurst] = PassionateHeartBurst,
            [CardsEnum.SweetyLove] = SweetyLove,
            [CardsEnum.UnconsciousLoveCall] = UnconsciousLoveCall
        });

        private readonly static List<string> cards = [.. CardsDict.Select(card => card.Value)];

        public sealed override PackConfig MakeConfig()
        {
            var conf = this.DefaultConfig();
            conf.Id = this.GetId();

            conf.CardList = cards;

            DoLog($"{PackIdValue} PackConfig: {conf}");

            return conf;
        }

        public override PackIcons LoadPackIcon()
        {
            var pi = new PackIcons
            {
                mainIcon = GetSprite("Packs/EmotionalSurgePack-Hex.png"),
                disabledIcon = GetSprite("Packs/EmotionalSurgePackOff-Hex.png"),
            };
            return pi;
        }
    }
}
