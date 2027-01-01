//  Beat Saber Custom Avatars - Custom player models for body presence in Beat Saber.
//  Copyright © 2018-2027  Nicolas Gnyra and Beat Saber Custom Avatars Contributors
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
using System.Linq;
using CustomAvatar.Avatar;
using CustomAvatar.Configuration;
using CustomAvatar.Utilities;
using JetBrains.Annotations;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Zenject;

namespace CustomAvatar.Rendering
{
    // this class is based on the code available at http://wiki.unity3d.com/index.php/MirrorReflection4 and adapted for stereo rendering
    [RequireComponent(typeof(Renderer))]
    internal class StereoMirrorRenderer : MonoBehaviour
    {
        private const int kUserInterfaceLayer = 5;
        private const int kNonReflectedParticlesLayer = 19;

        private static readonly Plane[] kFrustumPlanes = new Plane[6];

        private static readonly Type[] kCameraComponentsToKeep = { typeof(Camera), typeof(BloomPrePass) };
        private static readonly int kTexturePropertyId = Shader.PropertyToID("_ReflectionTex");
        private static readonly int[] kValidAntiAliasingValues = { 1, 2, 4, 8 };

        private AssetLoader _assetLoader;
        private ActiveCameraManager _activeCameraManager;
        private Settings _settings;

        private Renderer _renderer;
        private GameObject _gameObject;
        private Camera _mirrorCamera;
        private int _antiAliasing = 2;
        private readonly Dictionary<Camera, RenderTexture> _renderTextures = new();
        private readonly UniversalRenderPipeline.SingleCameraRequest _requestData = new();

        public float renderScale { get; set; } = 1;

        public int antiAliasing
        {
            get => _antiAliasing;
            set
            {
                if (!kValidAntiAliasingValues.Contains(value))
                {
                    throw new ArgumentException("Antialiasing must be one of 1, 2, 4, or 8");
                }

                _antiAliasing = value;
            }
        }

        [Inject]
        [UsedImplicitly]
        private void Construct(AssetLoader assetLoader, ActiveCameraManager activeCameraManager, Settings settings)
        {
            _assetLoader = assetLoader;
            _activeCameraManager = activeCameraManager;
            _settings = settings;
        }

        protected void OnEnable()
        {
            RenderPipelineExtensions.beginCameraRendering += RenderPipelineManager_beginCameraRendering;
            RenderPipelineManager.endCameraRendering += RenderPipelineManager_endCameraRendering;
        }

        protected void Start()
        {
            _renderer = GetComponent<Renderer>();
            _renderer.sharedMaterial = new Material(_assetLoader.stereoMirrorShader);

            _gameObject = gameObject;

            CreateMirrorCamera();
        }

        protected void OnDisable()
        {
            RenderPipelineExtensions.beginCameraRendering -= RenderPipelineManager_beginCameraRendering;
        }

        protected void RenderPipelineManager_beginCameraRendering(ScriptableRenderContext context, Camera camera, XRPass xrPass)
        {
            Vector3 position = transform.position;
            Vector3 up = transform.up;

            if (GetMirrorTexture(camera, position, up, xrPass, out RenderTexture mirrorTexture))
            {
                _renderer.enabled = true;
                _renderer.sharedMaterial.SetTexture(kTexturePropertyId, mirrorTexture);
            }
            else
            {
                _renderer.enabled = false;
            }
        }

        private void RenderPipelineManager_endCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (_renderTextures.TryGetValue(camera, out RenderTexture renderTexture))
            {
                RenderTexture.ReleaseTemporary(renderTexture);
                _renderTextures.Remove(camera);
            }
        }

        private bool GetMirrorTexture(Camera camera, Vector3 reflectionPlanePosition, Vector3 reflectionPlaneNormal, XRPass xrPass, out RenderTexture renderTexture)
        {
            renderTexture = null;

            if (camera == _mirrorCamera || renderScale <= 0)
            {
                return false;
            }

            if (!_settings.mirror.renderInExternalCameras && camera != _activeCameraManager.current.camera)
            {
                return false;
            }

            if (!_gameObject.activeInHierarchy || ((1 << _gameObject.layer) & camera.cullingMask) == 0)
            {
                return false;
            }

            GeometryUtility.CalculateFrustumPlanes(camera, kFrustumPlanes);

            if (!GeometryUtility.TestPlanesAABB(kFrustumPlanes, _renderer.bounds))
            {
                return false;
            }

            Transform cameraTransform = camera.transform;
            cameraTransform.GetPositionAndRotation(out Vector3 cameraPosition, out Quaternion cameraRotation);
            Plane plane = new(reflectionPlaneNormal, reflectionPlanePosition);

            // don't render if the camera is too close to the mirror to prevent errors
            if (plane.GetDistanceToPoint(cameraPosition) <= Mathf.Epsilon || (camera.orthographic && Mathf.Abs(Vector3.Dot(camera.transform.forward, reflectionPlaneNormal)) <= Mathf.Epsilon))
            {
                return false;
            }

            int renderWidth = Mathf.RoundToInt(camera.pixelWidth * renderScale);
            int renderHeight = Mathf.RoundToInt(camera.pixelHeight * renderScale);

            RenderTextureDescriptor descriptor = new(Mathf.Min(renderWidth, SystemInfo.maxTextureSize), Mathf.Min(renderHeight, SystemInfo.maxTextureSize), RenderTextureFormat.ARGB32, 24, 0, RenderTextureReadWrite.Default);

            UpdateMirrorCamera(camera);

            bool invertCulling = GL.invertCulling;
            GL.invertCulling = !invertCulling;

            try
            {
                if (xrPass.enabled)
                {
                    if (xrPass.singlePassEnabled)
                    {
                        descriptor.dimension = TextureDimension.Tex2DArray;
                        descriptor.volumeDepth = xrPass.viewCount;
                        renderTexture = RenderTexture.GetTemporary(descriptor);

                        RenderTextureDescriptor msaaDescriptor = descriptor;
                        msaaDescriptor.msaaSamples = _antiAliasing;
                        msaaDescriptor.bindMS = false;

                        RenderTexture msaaRenderTexture = RenderTexture.GetTemporary(msaaDescriptor);

                        try
                        {
                            for (int i = 0; i < xrPass.viewCount; i++)
                            {
                                Matrix4x4 worldToCameraMatrix = xrPass.GetViewMatrix(i);
                                Matrix4x4 stereoProjectionMatrix = xrPass.GetProjMatrix(i);
                                Vector3 targetPosition = worldToCameraMatrix.inverse.GetPosition();

                                RenderMirror(targetPosition, cameraRotation, stereoProjectionMatrix, worldToCameraMatrix, reflectionPlanePosition, reflectionPlaneNormal, msaaRenderTexture);

                                if (msaaRenderTexture)
                                {
                                    Graphics.Blit(msaaRenderTexture, renderTexture, 0, i);
                                }
                            }
                        }
                        finally
                        {
                            RenderTexture.ReleaseTemporary(msaaRenderTexture);
                        }
                    }
                    else
                    {
                        descriptor.msaaSamples = _antiAliasing;
                        renderTexture = RenderTexture.GetTemporary(descriptor);

                        Matrix4x4 worldToCameraMatrix = xrPass.GetViewMatrix();
                        Matrix4x4 stereoProjectionMatrix = xrPass.GetProjMatrix();
                        Vector3 targetPosition = worldToCameraMatrix.inverse.GetPosition();

                        RenderMirror(targetPosition, cameraRotation, stereoProjectionMatrix, worldToCameraMatrix, reflectionPlanePosition, reflectionPlaneNormal, renderTexture);
                    }
                }
                else
                {
                    descriptor.msaaSamples = _antiAliasing;
                    renderTexture = RenderTexture.GetTemporary(descriptor);

                    RenderMirror(cameraPosition, cameraRotation, camera.projectionMatrix, camera.worldToCameraMatrix, reflectionPlanePosition, reflectionPlaneNormal, renderTexture);
                }
            }
            finally
            {
                GL.invertCulling = invertCulling;
                GL.Flush();
            }

            _renderTextures.Add(camera, renderTexture);

            return true;
        }

        private void RenderMirror(Vector3 cameraPosition, Quaternion cameraRotation, Matrix4x4 projectionMatrix, Matrix4x4 worldToCameraMatrix, Vector3 reflectionPlanePosition, Vector3 reflectionPlaneNormal, RenderTexture renderTexture)
        {
            _mirrorCamera.projectionMatrix = projectionMatrix;

            _mirrorCamera.transform.SetPositionAndRotation(ReflectPointAcrossPlane(cameraPosition, reflectionPlanePosition, reflectionPlaneNormal), Quaternion.LookRotation(ReflectVectorAcrossPlane(cameraRotation * Vector3.forward, reflectionPlaneNormal), ReflectVectorAcrossPlane(cameraRotation * Vector3.up, reflectionPlaneNormal)));

            Matrix4x4 reflectionMatrix = CalculateReflectionMatrix(Plane(reflectionPlanePosition, reflectionPlaneNormal));
            _mirrorCamera.worldToCameraMatrix = worldToCameraMatrix * reflectionMatrix;

            Vector4 clipPlane = CameraSpacePlane(_mirrorCamera.worldToCameraMatrix, reflectionPlanePosition, reflectionPlaneNormal);
            _mirrorCamera.projectionMatrix = _mirrorCamera.CalculateObliqueMatrix(clipPlane);

            _requestData.destination = renderTexture;
            RenderPipeline.SubmitRenderRequest(_mirrorCamera, _requestData);
        }

        private void CreateMirrorCamera()
        {
            GameObject cameraGameObject = Instantiate(Camera.main.gameObject, transform);
            cameraGameObject.name = "MirrorCamera";

            foreach (Transform transform in cameraGameObject.transform)
            {
                Destroy(transform.gameObject);
            }

            foreach (Behaviour behaviour in cameraGameObject.GetComponents<Behaviour>())
            {
                if (!kCameraComponentsToKeep.Contains(behaviour.GetType()))
                {
                    Destroy(behaviour);
                }
            }

            _mirrorCamera = cameraGameObject.GetComponent<Camera>();
            _mirrorCamera.hideFlags = HideFlags.HideAndDontSave;
            _mirrorCamera.enabled = false;
        }

        private void UpdateMirrorCamera(Camera currentCamera)
        {
            _mirrorCamera.CopyFrom(currentCamera);
            _mirrorCamera.allowMSAA = true;
            _mirrorCamera.depthTextureMode = DepthTextureMode.None;
            _mirrorCamera.clearFlags = CameraClearFlags.Color;
            _mirrorCamera.cullingMask = (_mirrorCamera.cullingMask | AvatarLayers.kAllLayersMask) & ~(1 << kUserInterfaceLayer) & ~(1 << kNonReflectedParticlesLayer);
        }

        private Vector4 Plane(Vector3 pos, Vector3 normal)
        {
            return new Vector4(normal.x, normal.y, normal.z, -Vector3.Dot(pos, normal));
        }

        private static Vector3 ReflectPointAcrossPlane(Vector3 point, Vector3 planePoint, Vector3 planeNormal)
        {
            Vector3 v = point - planePoint;
            float dist = Vector3.Dot(v, planeNormal);
            return point - 2f * dist * planeNormal;
        }

        private static Vector3 ReflectVectorAcrossPlane(Vector3 dir, Vector3 planeNormal)
        {
            return Vector3.Reflect(dir, planeNormal);
        }

        private Vector4 CameraSpacePlane(Matrix4x4 worldToCameraMatrix, Vector3 pos, Vector3 normal)
        {
            Vector3 pos2 = worldToCameraMatrix.MultiplyPoint(pos);
            Vector3 normalized = worldToCameraMatrix.MultiplyVector(normal).normalized;

            return Plane(pos2, normalized);
        }

        private Matrix4x4 CalculateReflectionMatrix(Vector4 plane)
        {
            Matrix4x4 identity = Matrix4x4.identity;

            identity.m00 = 1f - 2f * plane.x * plane.x;
            identity.m01 = -2f * plane.x * plane.y;
            identity.m02 = -2f * plane.x * plane.z;
            identity.m03 = -2f * plane.x * plane.w;

            identity.m10 = -2f * plane.y * plane.x;
            identity.m11 = 1f - 2f * plane.y * plane.y;
            identity.m12 = -2f * plane.y * plane.z;
            identity.m13 = -2f * plane.y * plane.w;

            identity.m20 = -2f * plane.z * plane.x;
            identity.m21 = -2f * plane.z * plane.y;
            identity.m22 = 1f - 2f * plane.z * plane.z;
            identity.m23 = -2f * plane.z * plane.w;

            identity.m30 = 0f;
            identity.m31 = 0f;
            identity.m32 = 0f;
            identity.m33 = 1f;

            return identity;
        }
    }
}
