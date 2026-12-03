using System.Collections.Generic;
using LBoL.Base;
using LBoL.ConfigData;
using LBoL.EntityLib.Cards.Character.Koishi;
using LBoL.EntityLib.Cards.Neutral.NoColor;
using LBoL.EntityLib.Exhibits.Shining;
using LBoL.EntityLib.UltimateSkills;
using static EmotionalSurge.Sources.UltimateSkills.GeneticsoftheUnconsciousUltimateSkillDef;
using static LBoLEntitySideloader.Entities.CardTemplate;

namespace EmotionalSurge.Sources.Loadouts
{
    /// <summary>
    /// TODO: WIP; look at Loadout C mod to see how they did this, maybe?
    /// or `LBoL.Presentation/LBoL/Presentation/UI/Widgets/CharacterButtonWidget.cs`?
    /// </summary>
    public class KoishiLoadouts
    {
        public static string UltimateSkillA = nameof(KoishiUltG);
        public static string UltimateSkillB = nameof(KoishiUltB);
        public static string UltimateSkillC = nameof(GeneticsoftheUnconsciousUltimateSkill);

        public static string ExhibitA = nameof(KoishiG);
        public static string ExhibitB = nameof(KoishiB);
        public static List<string> DeckA = [
            nameof(Shoot),
            nameof(Shoot),
            nameof(Boundary),
            nameof(Boundary),
            nameof(KoishiAttackG),
            nameof(KoishiAttackG),
            nameof(KoishiBlockB),
            nameof(KoishiBlockB),
            nameof(DefaultPassion),
            nameof(DefaultPeace),
        ];

        public static List<string> DeckB = [
            nameof(Shoot),
            nameof(Shoot),
            nameof(Boundary),
            nameof(Boundary),
            nameof(KoishiAttackB),
            nameof(KoishiAttackB),
            nameof(KoishiBlockG),
            nameof(KoishiBlockG),
            nameof(KoishiBlockG),
            nameof(KoishiKiss),
            nameof(BaseFollower),
        ];

        // todo: maybe we need to make a new CharacterButtonWidget if we want to make a Loadout C for this spell card to be in its own place? not sure
        // file: `LBoL.Presentation/LBoL/Presentation/UI/Widgets/CharacterButtonWidget.cs`
        public static PlayerUnitConfig KoishiUnitConfig = new(
            Id: VanillaCharNames.Koishi,
            HasHomeName: true,
            ShowOrder: 8,
            Order: 0,
            UnlockLevel: 0,
            ModleName: "",
            NarrativeColor: "#e58c27",
            IsSelectable: true,
            MaxHp: 80,
            InitialMana: new ManaGroup() { White = 1, Blue = 1, Black = 1, Red = 1, Green = 0, Colorless = 0, Philosophy = 0 },
            InitialMoney: 99,
            InitialPower: 0,
            BasicRingOrder: null,
            LeftColor: ManaColor.Philosophy,
            RightColor: ManaColor.Colorless,
            UltimateSkillA: UltimateSkillA,
            UltimateSkillB: UltimateSkillB,
            ExhibitA: ExhibitA,
            ExhibitB: ExhibitB,
            DeckA: DeckA,
            DeckB: DeckB,
            DifficultyA: 3,
            DifficultyB: 2
        );
    }
}
