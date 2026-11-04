//  Beat Saber Custom Avatars - Custom player models for body presence in Beat Saber.
//  Copyright © 2018-2026  Nicolas Gnyra and Beat Saber Custom Avatars Contributors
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
using HarmonyLib;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CustomAvatar.Utilities
{
    [HarmonyPatch]
    internal static class RenderPipelineExtensions
    {
        public static event Action<ScriptableRenderContext, Camera, XRPass> beginCameraRendering;

        private static XRPass _xrPass;

        [HarmonyPatch(typeof(UniversalRenderPipeline), nameof(UniversalRenderPipeline.RenderCameraStack))]
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> UniversalRenderPipeline_RenderCameraStack(IEnumerable<CodeInstruction> instructions)
        {
            return new CodeMatcher(instructions)
                .MatchForward(
                    false,
                    new CodeMatch(OpCodes.Ldarg_0),
                    new CodeMatch(OpCodes.Ldarg_1),
                    new CodeMatch(OpCodes.Newobj, AccessTools.DeclaredConstructor(typeof(UniversalRenderPipeline.CameraRenderingScope))))
                .InsertAndAdvance(
                    new CodeInstruction(OpCodes.Ldloc_S, 19),
                    new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(RenderPipelineExtensions), nameof(OnBeginCameraRendering))))
                .Instructions();
        }

        [HarmonyPatch(typeof(RenderPipelineManager), nameof(RenderPipelineManager.BeginCameraRendering))]
        [HarmonyPostfix]
        private static void Prefix(ScriptableRenderContext context, Camera camera)
        {
            beginCameraRendering?.Invoke(context, camera, _xrPass ?? XRSystem.emptyPass);
            _xrPass = null;
        }

        private static void OnBeginCameraRendering(XRPass xrPass)
        {
            _xrPass = xrPass;
        }
    }
}
