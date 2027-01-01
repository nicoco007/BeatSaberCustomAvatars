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

using System.Collections.Generic;
using CustomAvatar.Avatar;
using CustomAvatar.Utilities;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

namespace CustomAvatar.Rendering
{
    internal class FakeMirror : MonoBehaviour
    {
        private static readonly ProfilerMarker kOnBeforeRenderProfilerMarker = new($"{nameof(FakeMirror)}.{nameof(OnBeforeRender)}");

        private readonly List<Transform> _from = new(64);
        private readonly List<Transform> _to = new(64);

        public void Set(Transform from)
        {
            gameObject.SetActive(false);

            GameObject to = Instantiate(from.gameObject, Vector3.zero, Quaternion.identity, new InstantiateParameters() { worldSpace = false, parent = transform });

            List<MonoBehaviour> monoBehaviours = [];
            to.GetComponentsInChildren(true, monoBehaviours);
            monoBehaviours.Reverse(); // so Unity doesn't complain about required components being destroyed first

            foreach (MonoBehaviour monoBehaviour in monoBehaviours)
            {
                DestroyImmediate(monoBehaviour);
            }

            from.GetComponentsInChildren(true, _from);
            to.GetComponentsInChildren(true, _to);

            for (int i = 0; i < _to.Count; i++)
            {
                _to[i].gameObject.layer = AvatarLayers.kMirror;
            }

            Plane plane = new(transform.forward, transform.position);

            MaterialPropertyBlock block = new();
            block.SetVector("_ReflectionPlane", new Vector4(plane.normal.x, plane.normal.y, plane.normal.z, plane.distance));

            foreach (Renderer renderer in to.GetComponentsInChildren<Renderer>())
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.SetPropertyBlock(block);
            }

            gameObject.SetActive(true);
        }

        public void Clear()
        {
            if (_to.Count > 0)
            {
                Destroy(_to[0].gameObject);
            }

            _from.Clear();
            _to.Clear();

            gameObject.SetActive(false);
        }

        protected void OnEnable()
        {
            Application.onBeforeRender += OnBeforeRender;
        }

        protected void OnDisable()
        {
            Application.onBeforeRender -= OnBeforeRender;
        }

        // TODO: blend shapes and possibly other things
        private void OnBeforeRender()
        {
            kOnBeforeRenderProfilerMarker.Begin(this);

            try
            {
                _to[0].CopyMirroredPoseFrom(_from[0], transform);

                for (int i = 1; i < _from.Count; i++)
                {
                    _to[i].CopyLocalTransformFrom(_from[i]);
                }
            }
            finally
            {
                kOnBeforeRenderProfilerMarker.End();
            }
        }
    }
}
