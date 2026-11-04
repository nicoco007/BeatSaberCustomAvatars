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

using System.Linq;
using CustomAvatar.Avatar;
using CustomAvatar.Configuration;
using CustomAvatar.Utilities;
using JetBrains.Annotations;
using UnityEngine;
using Zenject;

namespace CustomAvatar.Player
{
    [DisallowMultipleComponent]
    internal class EnvironmentObject : MonoBehaviour
    {
        private SaberBurnMarkSparkles[] _saberBurnMarkSparkles;

        private float _originalY;

        public bool disableMirrors { get; set; }

        protected PlayerAvatarManager playerAvatarManager { get; private set; }

        protected Settings settings { get; private set; }

        protected BeatSaberUtilities beatSaberUtilities { get; private set; }

        protected void Awake()
        {
            _originalY = transform.position.y;

            foreach (Renderer renderer in GetComponentsInChildren<Renderer>().Where(mr => mr.isPartOfStaticBatch))
            {
                renderer.staticBatchRootTransform = transform;
            }

            _saberBurnMarkSparkles = GetComponentsInChildren<SaberBurnMarkSparkles>();
        }

        [Inject]
        [UsedImplicitly]
        private void Construct(PlayerAvatarManager playerAvatarManager, Settings settings, BeatSaberUtilities beatSaberUtilities)
        {
            this.playerAvatarManager = playerAvatarManager;
            this.settings = settings;
            this.beatSaberUtilities = beatSaberUtilities;
        }

        protected virtual void Start()
        {
            playerAvatarManager.avatarChanged += OnAvatarChanged;
            playerAvatarManager.avatarScaleChanged += OnAvatarScaleChanged;
            settings.floorHeightAdjust.changed += OnFloorHeightAdjustChanged;

            UpdateOffset();
            DisableMirrors();
        }

        protected virtual void OnDestroy()
        {
            playerAvatarManager.avatarChanged -= OnAvatarChanged;
            playerAvatarManager.avatarScaleChanged -= OnAvatarScaleChanged;
            settings.floorHeightAdjust.changed -= OnFloorHeightAdjustChanged;
        }

        protected virtual void UpdateOffset()
        {
            float floorOffset = playerAvatarManager.GetFloorOffset();

            transform.position = new Vector3(transform.position.x, _originalY + floorOffset, transform.position.z);

            foreach (SaberBurnMarkSparkles saberBurnMarkSparkles in _saberBurnMarkSparkles)
            {
                saberBurnMarkSparkles._plane = new Plane(saberBurnMarkSparkles.transform.up, saberBurnMarkSparkles.transform.position);
            }
        }

        // TODO: this should be re-run when offset is changed; there are
        // no mirrors in the menu so this isn't currently a real problem
        private void DisableMirrors()
        {
            if (!disableMirrors || playerAvatarManager.GetFloorOffset() == 0)
            {
                return;
            }

            foreach (Mirror mirror in GetComponentsInChildren<Mirror>())
            {
                mirror.enabled = false;
            }
        }

        private void OnAvatarChanged(SpawnedAvatar avatar)
        {
            UpdateOffset();
        }

        private void OnAvatarScaleChanged(float scale)
        {
            UpdateOffset();
        }

        private void OnFloorHeightAdjustChanged(FloorHeightAdjustMode value)
        {
            UpdateOffset();
        }
    }
}
