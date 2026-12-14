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

using UnityEngine;
using UnityEngine.Serialization;

#pragma warning disable IDE0032

namespace CustomAvatar
{
    public partial class EventManager
    {
        [SerializeField]
        [FormerlySerializedAs("OnComboChanged")]
        private IntUnityEvent _comboIncreased;

        [SerializeField]
        [FormerlySerializedAs("MultiplierUp")]
        private IntUnityEvent _multiplierIncreased;

        [SerializeField]
        private IntUnityEvent _multiplierDecreased;

        public IntUnityEvent comboIncreased => _comboIncreased;

        public IntUnityEvent multiplierIncreased => _multiplierIncreased;

        public IntUnityEvent multiplierDecreased => _multiplierDecreased;
    }
}

#pragma warning restore IDE0032
