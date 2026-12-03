using LBoL.ConfigData;
using LBoLEntitySideloader;
using LBoLEntitySideloader.Entities;
using LBoLEntitySideloader.Resource;

namespace EmotionalSurge.Sources.Cards
{
    public abstract class KoishiBaseCardTemplate : CardTemplate
    {
        public abstract string CardId { get; }

        public sealed override IdContainer GetId()
        {
            return CardId;
        }

        public override CardImages LoadCardImages()
        {
            return GetCardImages(GetId(), UniqueId);
        }

        public sealed override LocalizationOption LoadLocalization()
        {
            return cardBatchLoc.AddEntity(this);
        }

        /// <summary>
        /// Index: for index ordering in collection, library etc. Can be kept track of easily by using TemplateSequenceTable. Sideloader ensures that every index is unique although duplicate indexes are not game breaking. All modded indexes start at 12000 and can vary depending on other mods loaded.<br/>
        /// Id: should be left blank since it's eventually set by GetId() anyway.<br/>
        /// Order: default priority for reactors/handlers. Priority is used to set order of effects which trigger at the same time, for example, TurnStarted. Priority argument on reactors/handlers can be used instead.<br/>
        /// AutoPerform: perform visual effects on cast automatically? Only one card  Expanding Border(Id:KuosanJiejie) has AutoPerform set to false.<br/>
        /// Perform: visual effects to perform. A bit convoluted and experimentation is needed to fully understand how it works. It best to leave this empty and perform visual effects in Card Actions. TimeWalk is a good example how to perform various effects when card is played. <br/>
        /// Perform needs to be an array of string arrays where each inner array contains information about effect to be performed. The first element of inner array can be "1", "2", "3" or "4". This specifies the type of effect to perform. Second element is the name of the effect. Third, is optional additional property for the effect.<br/>
        /// <br/>
        /// "1" - Gun (attack effect). Name must be from GunConfig. 3rd optional parameter is occupationTime locking the game for certain time in seconds after the effect is performed. Can be float i.e. "1.2"<br/>
        /// "2" - Effect. Name must be from "EffectConfig". 3rd optional parameter is delay in seconds before the effect is performed (sideloader only). It can be used to chain effects one after the other. Can be float.<br/>
        /// "3" - unit animation. Player units have specific spine animations like "spell", "idle" (no full list yet). 3rd optional parameter is occupationTime.<br/>
        /// "4" - sfx. Name must be from SfxConfig.  3rd optional parameter is delay (sideloader only)<br/>
        /// <br/>
        /// GunName: visual effect when the card is played. Has to be a GunConfig Id. No way to add these just yet.<br/>
        /// GunNameBurst: different (stronger) visual effect when firepower exceed half of base dmg, card is upgraded or player is in Burst<br/>
        /// DebugLevel: is the card being developed? Should always be 0 for card to appear in a run.<br/>
        /// Revealable: can card be revealed in collection? Should most likely be false. This is a bit unintuitive but cards with Revealable false are revealed in the collection without need to find them.<br/>
        /// IsPooled: can card be found naturally as reward, in shops, card gen? Cards like Yin-Yan orbs, Astrology and so on have this property set to false.<br/>
        /// HideMesuem: hide card in the collection?<br/>
        /// IsUpgradable: is card upgradable?<br/>
        /// Rarity: rarity<br/>
        /// Type: card type<br/>
        /// TargetType: what is this card targeting? TargetType.All is bugged, I think.<br/>
        /// Colors: colours of a card, i.e., new List[ManaColor]() { ManaColor.Red, ManaColor.Blue, ManaColor.White } would make the card Red, Blue and White. The colour is important for pooling rules. In the example, the card could only be found if the player has permanent source of Red, Blue and White mana regardless of the card's cost. If the list is left empty (Colors: new List[ManaColor]() {}) the card won't have any colour, for example, Tools don't have any color. This should not be confused with ManaColor.Colorless. Card having ManaColor.Colorless colour means that the card cannot be found unless the player has source of Colorless mana i.e. Magic Mallet. Filthless World would be an example of a Colorless card. Technically, it's ok for a card to be Colorless and have some other colors like List[ManaColor]() {ManaColor.Colorless, ManaColor.Red}. This would require a source of Red and Colorless mana for the card to be pooled. ManaColor options ManaColor.Any and ManaColor.Philosophy should never be used here and will result in error used.<br/>
        /// IsXCost: does the card have X as mana cost option<br/>
        /// Cost: mana cost, i.e., new ManaGroup() { Any=2, Red = 1, Blue = 2 } is 2RUU. Empty list = 0 cost<br/>
        /// UpgradedCost: if upgrade changes the mana cost specify it here. If upgrade doesn't affect cost leave null<br/>
        /// MoneyCost: how much money does this card cost to play?<br/>
        /// Damage: dmg value if the card deals damage. Else leave null.<br/>
        /// UpgradedDamage: upgraded damage value. If upgrade doesn't change damage leave null.<br/>
        /// Block: block value if card grants block. Else leave null.<br/>
        /// UpgradedBlock: upgraded block value. If upgrade doesn't change block leave null.<br/>
        /// Shield: barrier value if card grants block. Else leave null.<br/>
        /// UpgradedShield: upgraded barrier value. If upgrade doesn't change block leave null.<br/>
        /// Value1: some value which card might use for its effect. For example, Impatience uses this value to set the amount of cards it draws.<br/>
        /// UpgradedValue1: upgraded Value1 if upgrade affects it. Else null.<br/>
        /// Value2: additional optional value, same as Value1<br/>
        /// UpgradedValue2: upgraded Value2<br/>
        /// Mana: some mana group a card might use for its effect. It could, for example, be mana granted like Celestial Flight cost change like <br/>
        /// UpgradedMana: upgraded Mana if upgrade affects it.<br/>
        /// Scry: scry amount if the card scrys.<br/>
        /// UpgradedScry: upgraded scry.<br/>
        /// ToolPlayableTimes: number times of a Limited card can be played. Referred to as {DeckCounter} in card description.<br/>
        /// Keywords: keywords which directly affect how the card works like Exile, Replenish etc. Multiple keywords can be specified by using | operator, i.e., Keyword.Replenish | Keyword.Exile | Keyword.Accuracy<br/>
        /// UpgradedKeywords: keywords after upgrading. It's important to note that unlike other upgraded properties base card variant keywords need to respecified if they are desired to be kept in the upgraded version. Some upgrades might remove or change 'bad' keywords like Exile.<br/>
        /// EmptyDescription: does the card have NO description? Some status cards don't have a description.<br/>
        /// RelativeKeyword: keywords which don't have direct effect but are relevant for what the card does like Overdraft (Overdraft is triggered by yielding LockRandomTurnManaAction action in Card Actions). They will appear as a tooltip next to the card. Note that common keywords like block, barrier, scry can be inferred and will be added to the tooltip automatically without being specified. <br/>
        /// UpgradedRelativeKeyword: if keywords requiring explanation change or remain the same after upgrade they will need to be specified here.<br/>
        /// RelativeEffects: list of StatusEffect Ids relevant for the effect of the card like Firepower or TimeAuraSe(Timepulse)<br/>
        /// UpgradedRelativeEffects: list of StatusEffects after upgrading. Base effect might need to be respecified.<br/>
        /// RelativeCards: list of Card Ids which are created or otherwise relevant to effect of the card. Example, Queen of Yin-Yang Orb (Id:YinyangQueen).<br/>
        /// UpgradedRelativeCards: list of cards for upgraded version of the card. Base list might need to be respecified.<br/>
        /// Owner: owner of the card, one of the playable characters. Leave null to make the card Neutral. VanillaCharNames can be used to avoid typos.<br/>
        /// Unfinished: should the card have 'Unfinished' disclaimer on card image.<br/>
        /// Illustrator: name of the artist.<br/>
        /// SubIllustrator: list of subartist names. These name will be used as a key suffix when card images are cached to ResourcesHelper.CardImages dictionary.<br/>
        /// </summary>
        public abstract override CardConfig MakeConfig();
    }
}
