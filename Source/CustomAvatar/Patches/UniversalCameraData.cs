using CustomAvatar.Avatar;
using HarmonyLib;
using UnityEngine.Rendering.Universal;

namespace CustomAvatar.Patches
{
    [HarmonyPatch(typeof(UniversalRendererData), "Create")]
    internal class UniversalCameraData_Create
    {
        public static void Prefix(UniversalRendererData __instance)
        {
            __instance.m_OpaqueLayerMask |= AvatarLayers.kAllLayersMask;
            __instance.m_TransparentLayerMask |= AvatarLayers.kAllLayersMask;
        }
    }
}
