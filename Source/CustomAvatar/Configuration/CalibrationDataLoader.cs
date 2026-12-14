extern alias BeatSaberFinalIK;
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
using System.IO;
using System.Threading.Tasks;
using CustomAvatar.Logging;
using IPA.Utilities;
using JetBrains.Annotations;
using ProtoBuf.Meta;
using UnityEngine;

namespace CustomAvatar.Configuration
{
    internal class CalibrationDataLoader : IDisposable
    {
        public static readonly string kCalibrationDataFilePath = Path.Join(UnityGame.UserDataPath, "CustomAvatars.CalibrationData.dat");

        private readonly ILogger<CalibrationDataLoader> _logger;
        private readonly RuntimeTypeModel _runtimeTypeModel;

        [UsedImplicitly]
        private CalibrationDataLoader(ILogger<CalibrationDataLoader> logger)
        {
            _logger = logger;
            _runtimeTypeModel = RuntimeTypeModel.Create(nameof(CalibrationData));
            _runtimeTypeModel.Add<Pose>().Add(nameof(Pose.position), nameof(Pose.rotation));
            _runtimeTypeModel.Add<Vector3>().Add(nameof(Vector3.x), nameof(Vector3.y), nameof(Vector3.z));
            _runtimeTypeModel.Add<Quaternion>().Add(nameof(Quaternion.x), nameof(Quaternion.y), nameof(Quaternion.z), nameof(Quaternion.w));
        }

        public CalibrationData calibrationData { get; private set; }

        public async Task LoadAsync()
        {
            try
            {
                await Task.Run(() =>
                {
                    if (!File.Exists(kCalibrationDataFilePath))
                    {
                        calibrationData = new CalibrationData();
                        return;
                    }

                    _logger.LogInformation($"Reading calibration data from '{kCalibrationDataFilePath}'");

                    using (FileStream fileStream = File.OpenRead(kCalibrationDataFilePath))
                    {
                        calibrationData = _runtimeTypeModel.Deserialize<CalibrationData>(fileStream);
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError($"Failed to load calibration data\n{ex}");
                calibrationData = new CalibrationData();
            }
        }

        public void Dispose()
        {
            _logger.LogInformation($"Saving calibration data to '{kCalibrationDataFilePath}'");

            using (FileStream fileStream = File.OpenWrite(kCalibrationDataFilePath))
            {
                _runtimeTypeModel.Serialize(fileStream, calibrationData);
                fileStream.SetLength(fileStream.Position);
            }

            File.SetAttributes(kCalibrationDataFilePath, FileAttributes.Hidden);
        }
    }
}
