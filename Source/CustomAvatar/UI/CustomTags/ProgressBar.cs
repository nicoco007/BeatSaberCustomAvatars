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

using TMPro;
using UnityEngine;

namespace CustomAvatar.UI.CustomTags
{
    internal class ProgressBar : MonoBehaviour
    {
        [SerializeField]
        private RectTransform _bar;

        [SerializeField]
        private TextMeshProUGUI _title;

        [SerializeField]
        private TextMeshProUGUI _description;

        public string text
        {
            get => _title.text;
            set => _title.text = value;
        }

        public float progress
        {
            get => _bar.anchorMax.x;
            set
            {
                _bar.anchorMax = new Vector2(value, 1);
                _description.text = $"{value * 100:0}%";
            }
        }

        public void Init(RectTransform bar, TextMeshProUGUI title, TextMeshProUGUI description)
        {
            _bar = bar;
            _title = title;
            _description = description;
        }
    }
}
