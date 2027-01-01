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
using ProtoBuf;
using ProtoBuf.Serializers;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace CustomAvatar.Utilities.Protobuf
{
    internal class Texture2DSerializer : ISerializer<Texture2D>
    {
        public SerializerFeatures Features => SerializerFeatures.CategoryMessage | SerializerFeatures.WireTypeString;

        public Texture2D Read(ref ProtoReader.State state, Texture2D value)
        {
            int width = default;
            int height = default;
            GraphicsFormat graphicsFormat = default;
            int mipmapCount = default;
            byte[] textureBytes = Array.Empty<byte>();
            TextureWrapMode wrapModeU = default;
            TextureWrapMode wrapModeV = default;

            int field;

            while ((field = state.ReadFieldHeader()) > 0)
            {
                switch (field)
                {
                    case 1:
                        width = state.ReadInt32();
                        break;

                    case 2:
                        height = state.ReadInt32();
                        break;

                    case 3:
                        graphicsFormat = (GraphicsFormat)state.ReadInt32();
                        break;

                    case 4:
                        mipmapCount = state.ReadInt32();
                        break;

                    case 5:
                        textureBytes = state.AppendBytes(null);
                        break;

                    case 6:
                        wrapModeU = (TextureWrapMode)state.ReadInt32();
                        break;

                    case 7:
                        wrapModeV = (TextureWrapMode)state.ReadInt32();
                        break;
                }
            }

            value = new Texture2D(width, height, graphicsFormat, mipmapCount, TextureCreationFlags.DontInitializePixels | TextureCreationFlags.DontUploadUponCreate)
            {
                wrapModeU = wrapModeU,
                wrapModeV = wrapModeV,
            };

            value.LoadRawTextureData(textureBytes);
            value.Apply(false, false);

            return value;
        }

        public void Write(ref ProtoWriter.State state, Texture2D value)
        {
            if (!value.isReadable)
            {
                throw new ArgumentException("Texture must be readable", nameof(value));
            }

            state.WriteFieldHeader(1, WireType.Varint);
            state.WriteInt32(value.width);

            state.WriteFieldHeader(2, WireType.Varint);
            state.WriteInt32(value.height);

            state.WriteFieldHeader(3, WireType.Varint);
            state.WriteInt32((int)value.graphicsFormat);

            state.WriteFieldHeader(4, WireType.Varint);
            state.WriteInt32(value.mipmapCount);

            state.WriteFieldHeader(5, WireType.String);
            state.WriteBytes(value.GetRawTextureData());

            state.WriteFieldHeader(6, WireType.Varint);
            state.WriteInt32((int)value.wrapModeU);

            state.WriteFieldHeader(7, WireType.Varint);
            state.WriteInt32((int)value.wrapModeV);
        }
    }
}
