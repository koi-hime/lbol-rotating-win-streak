using Cysharp.Threading.Tasks;
using HarmonyLib;
using LBoL.ConfigData;
using LBoL.Presentation;
using LBoLEntitySideloader;
using LBoLEntitySideloader.Entities;
using LBoLEntitySideloader.Resource;
using UnityEngine;

namespace EmotionalSurge.Sources.Music
{
    public sealed class KoishiMusicDef
    {
        public sealed class InvisibleParanoia : BgmTemplate
        {
            public override IdContainer GetId()
            {
                return "InvisibleParanoia";
            }

            public override UniTask<AudioClip> LoadAudioClipAsync()
            {
                return ResourceLoader.LoadAudioClip("InvisibleParanoia.ogg", AudioType.OGGVORBIS, musicDirectory);
            }

            public override LocalizationOption LoadLocalization()
            {
                return bgmBatchLoc.AddEntity(this);
            }

            public override BgmConfig MakeConfig()
            {
                var bgmConfig = DefaultConfig();
                bgmConfig.Artist = "紺碧Studio";
                bgmConfig.No = new TemplateSequenceTable(0).Next(typeof(BgmConfig));
                bgmConfig.Volume = 1f;
                bgmConfig.LoopStart = 14.65f;// 0:14.650
                bgmConfig.LoopEnd = 156f;// 2:36.000
                bgmConfig.ExtraDelay = 0f;

                return bgmConfig;
            }
        }

        [HarmonyPatch(typeof(AudioManager), "PlayInLayer1")]
        private class Hook_AudioManager_PlayInLayer1
        {
            private static void Prefix(ref string bgmName)
            {
                string text = bgmName;
                if (text == "Koishi" && OverrideKoishiTheme.Value)
                {
                    // Override Koishi's theme for Heartfelt Impulses to Invisible Paranoia.
                    bgmName = "InvisibleParanoia";
                    return;
                }
            }
        }
    }
}
