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
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AssetBundleLoadingTools.Utilities;
using CustomAvatar.Exceptions;
using CustomAvatar.Logging;
using CustomAvatar.Utilities;
using IPA.Utilities;
using IPA.Utilities.Async;
using UnityEngine;
using Zenject;

namespace CustomAvatar.Avatar
{
    /// <summary>
    /// Allows loading <see cref="AvatarPrefab"/> from various sources.
    /// </summary>
    public class AvatarLoader
    {
        private const string kGameObjectName = "_CustomAvatar";

        private readonly ILogger<AvatarLoader> _logger;
        private readonly DiContainer _container;

        private protected AvatarLoader(ILogger<AvatarLoader> logger, DiContainer container)
        {
            _logger = logger;
            _container = container;
        }

        /// <summary>
        /// Load an avatar from a file.
        /// </summary>
        /// <param name="path">Path to the .avatar file.</param>
        /// <returns>A <see cref="Task{T}"/> that completes once the avatar has loaded.</returns>
        public Task<AvatarPrefab> LoadFromFileAsync(string path)
        {
            return LoadFromFileAsync(path, null, CancellationToken.None);
        }

        /// <summary>
        /// Load an avatar from a file.
        /// </summary>
        /// <param name="path">Path to the .avatar file.</param>
        /// <param name="progress">The <see cref="IProgress{T}"/> to use to report loading progress.</param>
        /// <param name="cancellationToken">A <see cref="CancellationToken"/> used to propagate notification that the operation should be canceled.</param>
        /// <returns>A <see cref="Task{T}"/> that completes once the avatar has loaded.</returns>
        public async Task<AvatarPrefab> LoadFromFileAsync(string path, IProgress<float> progress, CancellationToken cancellationToken)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentNullException(nameof(path));
            if (!UnityGame.OnMainThread) throw new InvalidOperationException($"{nameof(LoadAssetBundleAsync)} should only be called on the main thread");

            string fullPath = Path.GetFullPath(path);

            (AssetBundle assetBundle, GameObject prefabObject) = await LoadAssetBundleAsync(fullPath, progress, cancellationToken);

            try
            {
                AvatarPrefab avatarPrefab = _container.InstantiateComponent<AvatarPrefab>(prefabObject);

                prefabObject.hideFlags |= HideFlags.DontUnloadUnusedAsset;

                try
                {
                    prefabObject.name = $"AvatarPrefab({avatarPrefab.descriptor.name})";
                    prefabObject.SetActive(false);

                    await ShaderRepair.FixShadersOnGameObjectAsync(prefabObject);

                    cancellationToken.ThrowIfCancellationRequested();

                    await assetBundle.UnloadAsync(false);

                    return avatarPrefab;
                }
                finally
                {
                    prefabObject.hideFlags &= ~HideFlags.DontUnloadUnusedAsset;
                }
            }
            catch
            {
                await assetBundle.UnloadAsync(true);
                throw;
            }
        }

        /// <summary>
        /// Load an avatar from a file.
        /// </summary>
        /// <param name="path">Path to the .avatar file.</param>
        /// <param name="progress">The <see cref="IProgress{T}"/> to use to report loading progress.</param>
        /// <param name="cancellationToken">A <see cref="CancellationToken"/> used to propagate notification that the operation should be canceled.</param>
        /// <returns>A <see cref="Task{T}"/> that completes once the avatar has loaded.</returns>
        internal async Task<AvatarInfo> LoadInfoFromFileAsync(string path, IProgress<float> progress, CancellationToken cancellationToken)
        {
            string fullPath = Path.GetFullPath(path);

            (AssetBundle assetBundle, GameObject prefabObject) = await LoadAssetBundleAsync(fullPath, progress, cancellationToken);

            try
            {
                if (!prefabObject.TryGetComponent(out AvatarDescriptor descriptor))
                {
                    throw new AvatarLoadException($"Asset bundle '{fullPath}' does not contain an {nameof(AvatarDescriptor)}");
                }

                return await AvatarInfo.CreateAsync(descriptor, fullPath);
            }
            finally
            {
                await assetBundle.UnloadAsync(true);
            }
        }

        private async Task<(AssetBundle assetBundle, GameObject prefabObject)> LoadAssetBundleAsync(string fullPath, IProgress<float> progress, CancellationToken cancellationToken)
        {
            if (!File.Exists(fullPath))
            {
                throw new IOException($"File '{fullPath}' does not exist");
            }

            _logger.LogInformation($"Loading avatar from '{fullPath}'");

            AssetBundleCreateRequest assetBundleCreateRequest = AssetBundle.LoadFromFileAsync(fullPath);

            if (progress != null)
            {
                // this isn't amazing, but since there's no progress event and Unity expects the progress
                // property will be accessed in an Update() loop, this should *hopefully* be fine
                _ = UnityMainThreadTaskScheduler.Factory.StartNew(async () =>
                {
                    while (assetBundleCreateRequest.progress < 1f && !assetBundleCreateRequest.isDone)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        progress.Report(assetBundleCreateRequest.progress);
                        await Task.Yield();
                    }

                    progress.Report(1);
                }, cancellationToken);
            }

            await assetBundleCreateRequest;
            AssetBundle assetBundle = assetBundleCreateRequest.assetBundle;

            if (assetBundle == null)
            {
                throw new AvatarLoadException("Could not load asset bundle");
            }

            try
            {
                cancellationToken.ThrowIfCancellationRequested();

                assetBundle.hideFlags |= HideFlags.DontUnloadUnusedAsset;

                AssetBundleRequest assetBundleRequest = await assetBundle.LoadAssetWithSubAssetsAsync<GameObject>(kGameObjectName);
                GameObject prefabObject = (GameObject)assetBundleRequest.asset;

                if (prefabObject == null)
                {
                    throw new AvatarLoadException("Could not load asset from asset bundle");
                }

                cancellationToken.ThrowIfCancellationRequested();

                return (assetBundle, prefabObject);
            }
            catch
            {
                await assetBundle.UnloadAsync(true);
                throw;
            }
        }
    }
}
