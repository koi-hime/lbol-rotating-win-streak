using System.Collections;
using System.Collections.Generic;
using JetBrains.Annotations;
using LBoL.Base;
using LBoL.ConfigData;
using LBoL.Core;
using LBoL.Core.Battle;
using LBoL.Core.Battle.BattleActions;
using LBoL.Core.Cards;
using LBoL.Core.Units;
using LBoL.EntityLib.Cards.Character.Koishi;
using LBoL.EntityLib.StatusEffects.Koishi;
using LBoL.Presentation;
using LBoLEntitySideloader;
using LBoLEntitySideloader.Attributes;
using LBoLEntitySideloader.Entities;
using LBoLEntitySideloader.ExtraFunc.GunHelpers;
using LBoLEntitySideloader.Resource;
using UnityEngine;

namespace EmotionalSurge.Sources.UltimateSkills
{
    public sealed class GeneticsoftheUnconsciousUltimateSkillDef : KoishiBaseUltimateSkillTemplate
    {
        private const string _id = nameof(GeneticsoftheUnconsciousUltimateSkill);
        public override string Id { get; } = _id;

        public override Sprite LoadSprite()
        {
            var name = nameof(GeneticsoftheUnconsciousUltimateSkill);
            return GetSprite($"UltimateSkills/{name}/{name}.png");
        }

        public override UltimateSkillConfig MakeConfig()
        {
            // var newConfig = new UltimateSkillConfig(
            //     Id: "",
            //     Order: 10,
            //     PowerCost: 45,
            //     PowerPerLevel: 100,
            //     MaxPowerLevel: 2,
            //     RepeatableType: UsRepeatableType.FreeToUse,
            //     Damage: 13,
            //     Value1: 0,
            //     Value2: 0,
            //     Keywords: Keyword.None,
            //     RelativeEffects: [],
            //     RelativeCards: [nameof(KoishiDnaAttack)]
            //     );

            var ultConfig = this.DefaultConfig();
            ultConfig.Damage = 9;
            ultConfig.RelativeCards = [nameof(Anatta), nameof(KoishiDnaAttack)];
            ultConfig.RelativeEffects = [nameof(MoodPeace), nameof(UpgradePeace)];

            return ultConfig;
        }

        [EntityLogic(typeof(GeneticsoftheUnconsciousUltimateSkillDef))]
        public sealed class GeneticsoftheUnconsciousUltimateSkill : UltimateSkill
        {
            [UsedImplicitly]
            public int MultihitCount = 3;
            [UsedImplicitly]
            public int DNAAdded = 2;

            public GeneticsoftheUnconsciousUltimateSkill()
            {
                base.TargetType = TargetType.SingleEnemy;
                base.GunName = GunNameID.GetGunFromId(15161);
                // base.GunName = GunNameID.GetGunFromId(39090); // Fist of the Hakurai / 博丽一拳;

            }

            // remove accurate
            public override DamageInfo Damage => DamageInfo.Attack(Config.Damage);


            protected override IEnumerable<BattleAction> Actions(UnitSelector selector)
            {
                var bgGo = StageTemplate.TryGetEnvObject(NewBackgrounds.ghibliDeez);

                bgGo.SetActive(true);
                GameMaster.Instance.StartCoroutine(DeactivateDeez(bgGo));

                yield return PerformAction.Spell(Owner, new GeneticsoftheUnconsciousUltimateSkillDef().UniqueId);

                var gunNames = new List<string>([
                    GunNameID.GetGunFromId(15161),
                    GunNameID.GetGunFromId(15163),
                    GunNameID.GetGunFromId(15165)])
                ;

                if (gunNames.Count != MultihitCount)
                {
                    DoLog(
                        $"{nameof(GeneticsoftheUnconsciousUltimateSkill)} Multi hit mismatch\nCount: {gunNames.Count} vs MultihitCount: {MultihitCount}\nPlease verify config and yaml",
                        BepInEx.Logging.LogLevel.Warning
                    );
                }

                foreach (string name in gunNames)
                {
                    yield return new DamageAction(base.Owner, selector.GetEnemy(base.Battle), this.Damage, name, GunType.Single);
                }

                // todo: make a unique spell card effect for this?
                // found this in EffectConfig.txt for Koishi and SfxConfig.txt for sound effects
                // {SfxConfig Name=PhoneCall, Folder=Alice, Path=PhoneCall.wav, Rep=0.08, Volume=0.8}
                // we can probably add our own sound effect and then reference it.
                // var effectName = "KoishiSpellGreenExplo";
                // var effectName = "KoishiHeart2";

                // 恋热情 — Koishi: Passion
                // 恋平静 — Koishi: Calm
                // 恋神游 — Koishi: Daydreaming / Mind-wandering

                var effectName = "KoishiSpellGreenExplo";
                // var soundEffectName = "PhoneCall";
                var soundEffectName = "恋平静";

                yield return PerformAction.Effect(base.Owner, effectName, 0, soundEffectName);

                if (!Battle.Player.HasStatusEffect<UpgradePeace>())
                {
                    yield return new ApplyStatusEffectAction<UpgradePeace>(base.Owner);
                }

                yield return new ApplyStatusEffectAction<MoodPeace>(base.Owner);

                yield return new AddCardsToHandAction(Library.CreateCards<KoishiDnaAttack>(DNAAdded));
            }

            IEnumerator DeactivateDeez(GameObject go)
            {
                yield return new WaitForSeconds(5f);
                go.SetActive(false);
            }
        }
    }
}
