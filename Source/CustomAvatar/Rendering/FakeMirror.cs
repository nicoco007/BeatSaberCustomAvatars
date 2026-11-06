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
        private readonly List<Renderer> _fromRenderers = new(8);
        private readonly List<Renderer> _toRenderers = new(8);
        private readonly List<Transform> _fromBoundsSpace = new(8);
        private readonly List<Transform> _toBoundsSpace = new(8);

        private Matrix4x4 _reflectionMatrix;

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

            _reflectionMatrix = CalculateReflectionMatrix(plane);

            from.GetComponentsInChildren(true, _fromRenderers);
            to.GetComponentsInChildren(true, _toRenderers);

            _fromBoundsSpace.Capacity = _fromRenderers.Capacity;
            _toBoundsSpace.Capacity = _toBoundsSpace.Capacity;

            _fromBoundsSpace.Clear();
            _toBoundsSpace.Clear();

            for (int i = 0; i < _toRenderers.Count; i++)
            {
                _fromBoundsSpace.Add(BoundsSpace(_fromRenderers[i]));
                _toBoundsSpace.Add(BoundsSpace(_toRenderers[i]));

                _toRenderers[i].shadowCastingMode = ShadowCastingMode.Off;
                _toRenderers[i].SetPropertyBlock(block);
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

                for (int i = 0; i < _fromRenderers.Count; i++)
                {
                    ApplyMirroredBounds(_fromRenderers[i], _fromBoundsSpace[i], _toRenderers[i], _toBoundsSpace[i], _reflectionMatrix);
                }
            }
            finally
            {
                kOnBeforeRenderProfilerMarker.End();
            }
        }

        private static Matrix4x4 CalculateReflectionMatrix(Plane plane)
        {
            Vector3 normal = plane.normal;
            float distance = plane.distance;

            Matrix4x4 identity = Matrix4x4.identity;

            identity.m00 = 1f - 2f * normal.x * normal.x;
            identity.m01 = -2f * normal.x * normal.y;
            identity.m02 = -2f * normal.x * normal.z;
            identity.m03 = -2f * normal.x * distance;

            identity.m10 = -2f * normal.y * normal.x;
            identity.m11 = 1f - 2f * normal.y * normal.y;
            identity.m12 = -2f * normal.y * normal.z;
            identity.m13 = -2f * normal.y * distance;

            identity.m20 = -2f * normal.z * normal.x;
            identity.m21 = -2f * normal.z * normal.y;
            identity.m22 = 1f - 2f * normal.z * normal.z;
            identity.m23 = -2f * normal.z * distance;

            return identity;
        }

        private static Transform BoundsSpace(Renderer r) => r is SkinnedMeshRenderer smr && smr.rootBone != null ? smr.rootBone : r.transform;

        private static Bounds TransformBounds(Bounds b, Matrix4x4 m)
        {
            Vector3 c = m.MultiplyPoint3x4(b.center);
            Vector3 e = b.extents;
            Vector3 ne = new(
                m.m00 * e.x + m.m01 * e.y + m.m02 * e.z,
                m.m10 * e.x + m.m11 * e.y + m.m12 * e.z,
                m.m20 * e.x + m.m21 * e.y + m.m22 * e.z);
            return new Bounds(c, Vector3.zero) { extents = ne };
        }

        private static void ApplyMirroredBounds(Renderer source, Transform sourceTransform, Renderer target, Transform targetTransform, Matrix4x4 refl)
        {
            Matrix4x4 s2w = sourceTransform.localToWorldMatrix;
            Matrix4x4 w2t = targetTransform.worldToLocalMatrix;

            Bounds src = source.localBounds;
            Bounds result = TransformBounds(src, w2t * s2w);               // original
            result.Encapsulate(TransformBounds(src, w2t * refl * s2w));    // mirrored

            target.localBounds = result;
        }
    }
}
