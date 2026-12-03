using Godot;
using GoFootPatrocinios.Config;
using HarmonyLib;

namespace GoFootPatrocinios.Features.CustomLogos;

[HarmonyPatch(typeof(TeamShirtService), nameof(TeamShirtService.LoadSponsorIcon), new[] { typeof(string) })]
internal static class TeamShirtLogoPatches
{
    [HarmonyPrefix]
    private static bool LoadSponsorIcon_Prefix(string sponsorId, ref Texture2D? __result)
    {
        if (!CustomLogosFeature.IsActive || string.IsNullOrWhiteSpace(sponsorId))
        {
            return true;
        }

        if (CustomLogosFeature.Cache.TryLoadFromDisk(sponsorId, CustomLogosFeature.Resolver, out Texture2D? diskTexture))
        {
            __result = diskTexture;
            return false;
        }

        return true;
    }

    [HarmonyPostfix]
    private static void LoadSponsorIcon_Postfix(string sponsorId, ref Texture2D? __result)
    {
        if (!CustomLogosFeature.IsActive || __result != null || string.IsNullOrWhiteSpace(sponsorId))
        {
            return;
        }

        if (!PatrociniosConfig.Current.CustomLogos.GenerateProceduralFallback)
        {
            return;
        }

        __result = CustomLogosFeature.Cache.GetOrCreateProceduralFallback(sponsorId);
    }
}
