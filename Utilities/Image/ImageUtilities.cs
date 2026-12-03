using LBoL.Base.Extensions;
using LBoL.ConfigData;
using LBoLEntitySideloader;
using LBoLEntitySideloader.Entities;
using LBoLEntitySideloader.Resource;
using UnityEngine;

namespace EmotionalSurge.Utilities.Image
{
    public sealed class ImageLoaderUtilities
    {
        public const string file_extension = ".png";

        public static Sprite GetSprite(string spritePath)
        {
            return ResourceLoader.LoadSprite(spritePath, embeddedSource);
        }

        public static CardImages GetCardImages(IdContainer ClassId, IdContainer UniqueId, bool hasSubIllustrator)
        {
            return GetCardImages(ClassId, UniqueId, file_extension, hasSubIllustrator);
        }

        public static CardImages GetCardImages(IdContainer ClassId, IdContainer UniqueId, string imageExtension = file_extension, bool hasSubIllustrator = false)
        {
            var imgs = new CardImages(embeddedSource);

            var config = CardConfig.FromId(UniqueId);
            imgs.AutoLoad(ClassId, imageExtension, $"Cards/{ClassId}/", hasSubIllustrator ? [.. config.SubIllustrator] : null);
            return imgs;
        }

        public static PlayerImages LoadPlayerImages(string name)
        {
            PlayerImages sprites = new();
            sprites.AutoLoad(
                name,
                (s) => ResourceLoader.LoadSprite(s, embeddedSource, ppu: 100, 1, FilterMode.Bilinear, generateMipMaps: true),
                (s) => ResourceLoader.LoadSpriteAsync(s, playerDirectory)
            );
            return sprites;
        }

        public static CardImages LoadCardImages(CardTemplate cardTemplate)
        {
            var imgs = new CardImages(embeddedSource);
            // Load image and change the image on Upgrade if UpgradeImageId is not null.
            imgs.AutoLoad(cardTemplate, extension: file_extension, hasUpgradeImage: !cardTemplate.MakeConfig().UpgradeImageId.IsNullOrEmpty());
            return imgs;
        }

        public static ExhibitSprites LoadExhibitSprite(ExhibitTemplate exhibit)
        {
            var exhibitSprites = new ExhibitSprites
            {
                main = ResourceLoader.LoadSprite(exhibit.GetId() + file_extension, embeddedSource)
            };
            return exhibitSprites;
        }

        public static Sprite LoadUltLoader(UltimateSkillTemplate ult)
        {
            return LoadSprite(ult.GetId());
        }

        public static Sprite LoadStatusEffectLoader(StatusEffectTemplate status)
        {
            return LoadSprite(status.GetId());
        }

        public static Sprite LoadSprite(IdContainer ID)
        {
            return ResourceLoader.LoadSprite(ID + file_extension, BepinexPlugin.embeddedSource);
        }
    }

}
