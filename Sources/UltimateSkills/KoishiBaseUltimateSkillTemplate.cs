using LBoLEntitySideloader;
using LBoLEntitySideloader.Entities;
using LBoLEntitySideloader.Resource;
using UnityEngine;

namespace EmotionalSurge.Sources.UltimateSkills
{
    public abstract class KoishiBaseUltimateSkillTemplate : UltimateSkillTemplate
    {
        public abstract string Id { get; }

        public sealed override IdContainer GetId()
        {
            return Id;
        }

        public abstract override Sprite LoadSprite();

        public sealed override LocalizationOption LoadLocalization()
        {
            return ultimateSkillsBatchLoc.AddEntity(this);
        }

    }
}
