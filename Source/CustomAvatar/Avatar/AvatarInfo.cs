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
using System.Threading.Tasks;
using CustomAvatar.Utilities;
using ProtoBuf;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CustomAvatar.Avatar
{
    /// <summary>
    /// Cached information about an avatar file. Owns <see cref="icon"/> and its texture, which are destroyed on <see cref="Dispose"/>.
    /// </summary>
    [ProtoContract]
    internal sealed class AvatarInfo : IDisposable
    {
        private const int kMaxIconSize = 256;
        private const string kUnknown = "Unknown";

        private static Material _blitMaterial;

        /// <summary>
        /// Name of the avatar.
        /// </summary>
        [ProtoMember(1)]
        public string name { get; private init; }

        /// <summary>
        /// Avatar author's name.
        /// </summary>
        [ProtoMember(2)]
        public string author { get; private init; }

        /// <summary>
        /// Avatar icon.
        /// </summary>
        [ProtoMember(3)]
        public Sprite icon { get; private init; }

        /// <summary>
        /// File name of the avatar.
        /// </summary>
        [ProtoMember(4)]
        public string fileName { get; private init; }

        /// <summary>
        /// File size of the avatar.
        /// </summary>
        [ProtoMember(5)]
        public long fileSize { get; private init; }

        /// <summary>
        /// Date/time at which the avatar file was created.
        /// </summary>
        [ProtoMember(6)]
        public DateTime created { get; private init; }

        /// <summary>
        /// Date/time at which the avatar file was last modified.
        /// </summary>
        [ProtoMember(7)]
        public DateTime lastModified { get; private init; }

        /// <summary>
        /// Date/time at which this information was read from disk.
        /// </summary>
        [ProtoMember(8)]
        public DateTime timestamp { get; private init; }

        public static async ValueTask<AvatarInfo> CreateAsync(AvatarPrefab avatar, string fullPath)
        {
            AvatarDescriptor descriptor = avatar.descriptor;
            string name = descriptor.name ?? kUnknown;
            FileInfo fileInfo = new(fullPath);

            return new AvatarInfo
            {
                name = name,
                author = descriptor.author ?? kUnknown,
                fileName = fileInfo.Name,
                fileSize = fileInfo.Length,
                created = fileInfo.CreationTimeUtc,
                lastModified = fileInfo.LastWriteTimeUtc,
                timestamp = DateTime.UtcNow,

                // Must stay last: everything above is read before yielding, and nothing can throw after the icon has been created.
                icon = await CreateIconAsync(descriptor.cover, name),
            };
        }

        public bool IsForFile(string filePath)
        {
            FileInfo fileInfo = new(filePath);

            return fileInfo.Exists
                && fileName == fileInfo.Name
                && fileSize == fileInfo.Length
                && created == fileInfo.CreationTimeUtc
                && lastModified == fileInfo.LastWriteTimeUtc;
        }

        public void Dispose()
        {
            if (icon == null)
            {
                return;
            }

            Object.Destroy(icon.texture);
            Object.Destroy(icon);
        }

        private static async Task<Sprite> CreateIconAsync(Sprite source, string avatarName)
        {
            if (source == null || source.texture == null)
            {
                return null;
            }

            return CanCopyTexture(source) ? CopyIcon(source, avatarName) : await RenderIconAsync(source, avatarName);
        }

        private static bool CanCopyTexture(Sprite sprite)
        {
            Texture2D texture = sprite.texture;

            return !sprite.packed
                && texture.isReadable
                && texture.width <= kMaxIconSize
                && texture.height <= kMaxIconSize
                && sprite.rect == new Rect(0, 0, texture.width, texture.height);
        }

        private static Sprite CopyIcon(Sprite source, string name)
        {
            Texture2D texture = Object.Instantiate(source.texture);
            texture.name = name;

            return CreateSprite(source, texture, name);
        }

        private static async Task<Sprite> RenderIconAsync(Sprite source, string name)
        {
            RenderTexture renderTexture = RenderTexture.GetTemporary(GetIconDescriptor(source.rect));

            try
            {
                Render(source, renderTexture);

                Texture2D texture = new(renderTexture.width, renderTexture.height, GraphicsFormat.R8G8B8A8_SRGB, renderTexture.mipmapCount, TextureCreationFlags.DontInitializePixels | TextureCreationFlags.DontUploadUponCreate)
                {
                    filterMode = source.texture.filterMode,
                    name = name,
                    wrapMode = TextureWrapMode.Clamp,
                };

                try
                {
                    Task[] readbacks = new Task[renderTexture.mipmapCount];

                    for (int mipLevel = 0; mipLevel < readbacks.Length; mipLevel++)
                    {
                        readbacks[mipLevel] = ReadMipLevelAsync(renderTexture, texture, mipLevel);
                    }

                    await Task.WhenAll(readbacks);

                    // ideally we'd compress the texture at this point but Texture2D.Compress looks absolutely horrendous, even with highQuality set to true
                    texture.Apply(false, false);

                    return CreateSprite(source, texture, name);
                }
                catch
                {
                    Object.Destroy(texture);
                    throw;
                }
            }
            finally
            {
                RenderTexture.ReleaseTemporary(renderTexture);
            }
        }

        private static RenderTextureDescriptor GetIconDescriptor(Rect rect)
        {
            float scale = Mathf.Min(1, kMaxIconSize / rect.width, kMaxIconSize / rect.height);
            int width = Mathf.Max(1, Mathf.RoundToInt(rect.width * scale));
            int height = Mathf.Max(1, Mathf.RoundToInt(rect.height * scale));

            return new RenderTextureDescriptor(width, height, RenderTextureFormat.ARGB32, 0)
            {
                sRGB = true,
                useMipMap = true,
                autoGenerateMips = false,
            };
        }

        private static void Render(Sprite sprite, RenderTexture target)
        {
            if (_blitMaterial == null)
            {
                _blitMaterial = new Material(Shader.Find("Hidden/BlitCopy"));
            }

            Vector2[] vertices = sprite.vertices;
            Vector2[] uvs = sprite.uv;
            ushort[] triangles = sprite.triangles;
            float pixelsPerUnit = sprite.pixelsPerUnit;
            Vector2 pivot = sprite.pivot;
            Vector2 size = sprite.rect.size;

            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            GL.PushMatrix();

            try
            {
                GL.LoadOrtho();
                GL.Clear(true, true, Color.clear);

                _blitMaterial.mainTexture = sprite.texture;
                _blitMaterial.SetPass(0);

                GL.Begin(GL.TRIANGLES);

                foreach (ushort index in triangles)
                {
                    // vertices are in world units relative to the pivot; GL expects normalized coordinates
                    Vector2 position = (vertices[index] * pixelsPerUnit + pivot) / size;
                    GL.TexCoord2(uvs[index].x, uvs[index].y);
                    GL.Vertex3(position.x, position.y, 0);
                }

                GL.End();
            }
            finally
            {
                GL.PopMatrix();
                RenderTexture.active = previous;
            }

            target.GenerateMips();
        }

        private static Task ReadMipLevelAsync(RenderTexture source, Texture2D destination, int mipLevel)
        {
            TaskCompletionSource<VoidResult> completionSource = new();

            AsyncGPUReadback.Request(source, mipLevel, TextureFormat.RGBA32, request =>
            {
                try
                {
                    if (request.hasError)
                    {
                        throw new InvalidOperationException($"GPU readback of mip level {mipLevel} failed");
                    }

                    destination.SetPixelData(request.GetData<byte>(), mipLevel);
                    completionSource.SetResult(default);
                }
                catch (Exception ex)
                {
                    completionSource.SetException(ex);
                }
            });

            return completionSource.Task;
        }

        private static Sprite CreateSprite(Sprite source, Texture2D texture, string name)
        {
            float scaleX = texture.width / source.rect.width;
            float scaleY = texture.height / source.rect.height;
            Vector4 border = source.border;

            Sprite sprite = Sprite.Create(
                texture,
                new Rect(0, 0, texture.width, texture.height),
                source.pivot / source.rect.size,
                source.pixelsPerUnit * scaleX,
                0,
                SpriteMeshType.FullRect,
                new Vector4(border.x * scaleX, border.y * scaleY, border.z * scaleX, border.w * scaleY));

            sprite.name = name;

            return sprite;
        }
    }
}
