//  Beat Saber Custom Avatars - Custom player models for body presence in Beat Saber.
//  Copyright © 2018-2025  Nicolas Gnyra and Beat Saber Custom Avatars Contributors
//
//  This library is free software: you can redistribute it and/or
//  modify it under the terms of the GNU Lesser General Public
//  License as published by the Free Software Foundation, either
//  version 3 of the License, or (at your option) any later version.
//
//  This program is distributed in the hope that it will be useful,
//  but WITHOUT ANY WARRANTY; without even the implied warranty of
//  MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
//  GNU Lesser General Public License for more details.
//
//  You should have received a copy of the GNU Lesser General Public License
//  along with this program.  If not, see <https://www.gnu.org/licenses/>.

using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using CustomAvatar.Avatar;
using CustomAvatar.Configuration;
using HarmonyLib;

namespace CustomAvatar.Patches
{
    [HarmonyPatch]
    internal class ShowAvatarInMirrors : IDisposable
    {
        private static Settings _settings;

        public ShowAvatarInMirrors(Settings settings)
        {
            _settings = settings;
        }

        public void Dispose()
        {
            _settings = null;
        }

        [HarmonyPatch(typeof(MirrorRendererFeature), nameof(MirrorRendererFeature.AddRenderPasses))]
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> MirrorRendererFeature_AddRenderPasses(IEnumerable<CodeInstruction> instructions)
        {
            return new CodeMatcher(instructions)
                .MatchForward(false, new CodeMatch(OpCodes.Stloc_3))
                .InsertAndAdvance(new CodeInstruction(OpCodes.Call, AccessTools.DeclaredMethod(typeof(ShowAvatarInMirrors), nameof(ApplyCullingMask))))
                .Instructions();
        }

        [HarmonyPatch(typeof(PlanarMirrorRenderPass), nameof(PlanarMirrorRenderPass.RecordRenderGraph))]
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> PlanarMirrorRenderPass_RecordRenderGraph(IEnumerable<CodeInstruction> instructions)
        {
            return new CodeMatcher(instructions)
                .MatchForward(false, new CodeMatch(OpCodes.Stloc_2))
                .InsertAndAdvance(new CodeInstruction(OpCodes.Call, AccessTools.DeclaredMethod(typeof(ShowAvatarInMirrors), nameof(ApplyCullingMask))))
                .Instructions();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int ApplyCullingMask(int cullingMask)
        {
            if (_settings.showAvatarInMirrors)
            {
                cullingMask |= AvatarLayers.kAllLayersMask;
            }
            else
            {
                cullingMask &= ~AvatarLayers.kAllLayersMask;
            }

            return cullingMask;
        }
    }
}
