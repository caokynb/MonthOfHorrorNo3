using NUnit.Framework;
using UnityEngine;
using EchoesOfTheDeep.Audio;
using EchoesOfTheDeep.Core;
using EchoesOfTheDeep.Controllers;
using EchoesOfTheDeep.Environment;
using EchoesOfTheDeep.Managers;
using EchoesOfTheDeep.UI;

namespace EchoesOfTheDeep.Tests
{
    public class HorrorEscalationTests
    {
        [TestCase(-0.1f, "Don't care")]
        [TestCase(0.00f, "Don't care")]
        [TestCase(0.249f, "Don't care")]
        [TestCase(0.25f, "Okay.")]
        [TestCase(0.599f, "Okay.")]
        [TestCase(0.60f, "Please don't.")]
        [TestCase(0.899f, "Please don't.")]
        [TestCase(0.90f, "Stay..")]
        [TestCase(1.00f, "Stay..")]
        [TestCase(1.20f, "Stay..")]
        public void PaperAssembly_GetAccuracyPhraseForThresholds_MatchesUpdatedRanges(float accuracy, string expected)
        {
            string actual = PaperAssemblyController.GetAccuracyPhraseForThresholds(
                accuracy,
                "Don't care",
                "Okay.",
                "Please don't.",
                "Stay..");

            Assert.AreEqual(expected, actual);
        }

        [Test]
        public void GameEvents_TriggerDreadChanged_ClampsAndNotifies()
        {
            float received = -1f;
            void Handler(float dread) => received = dread;
            GameEvents.OnDreadChanged += Handler;
            try
            {
                GameEvents.TriggerDreadChanged(-0.4f);
                Assert.AreEqual(0f, received, 0.0001f);

                GameEvents.TriggerDreadChanged(0.62f);
                Assert.AreEqual(0.62f, received, 0.0001f);

                GameEvents.TriggerDreadChanged(1.8f);
                Assert.AreEqual(1f, received, 0.0001f);
            }
            finally
            {
                GameEvents.OnDreadChanged -= Handler;
            }
        }

        [Test]
        public void ShipController_ComputeDriftTurnDegrees_CenteredSymmetricAndDominatedBySteering()
        {
            Assert.AreEqual(0f, ShipController.ComputeDriftTurnDegrees(0.5f, 1f, 24f, 0.02f), 0.0001f);
            Assert.AreEqual(0f, ShipController.ComputeDriftTurnDegrees(1.0f, 0f, 24f, 0.02f), 0.0001f);

            float cappedTorque = ShipController.ClampDriftTorque(100f, 90f * 0.35f);
            float maxDriftTurn = ShipController.ComputeDriftTurnDegrees(1.0f, 1f, cappedTorque, 0.02f);
            float playerTurnStep = (90f * 0.35f) * 0.02f;

            Assert.Greater(maxDriftTurn, 0f);
            Assert.Less(maxDriftTurn, playerTurnStep);
            Assert.AreEqual(-maxDriftTurn, ShipController.ComputeDriftTurnDegrees(0.0f, 1f, cappedTorque, 0.02f), 0.0001f);
        }

        [Test]
        public void DreadManager_CalculateDreadDelta_MatchesAccuracyTiersAndClamps()
        {
            Assert.AreEqual(0.40f, DreadManager.CalculateDreadDelta(-0.5f, 0.40f, 0.25f, 0.12f, 0f), 0.0001f);
            Assert.AreEqual(0.40f, DreadManager.CalculateDreadDelta(0.249f, 0.40f, 0.25f, 0.12f, 0f), 0.0001f);
            Assert.AreEqual(0.25f, DreadManager.CalculateDreadDelta(0.25f, 0.40f, 0.25f, 0.12f, 0f), 0.0001f);
            Assert.AreEqual(0.25f, DreadManager.CalculateDreadDelta(0.599f, 0.40f, 0.25f, 0.12f, 0f), 0.0001f);
            Assert.AreEqual(0.12f, DreadManager.CalculateDreadDelta(0.60f, 0.40f, 0.25f, 0.12f, 0f), 0.0001f);
            Assert.AreEqual(0.12f, DreadManager.CalculateDreadDelta(0.899f, 0.40f, 0.25f, 0.12f, 0f), 0.0001f);
            Assert.AreEqual(0.00f, DreadManager.CalculateDreadDelta(0.90f, 0.40f, 0.25f, 0.12f, 0f), 0.0001f);
            Assert.AreEqual(0.00f, DreadManager.CalculateDreadDelta(1.50f, 0.40f, 0.25f, 0.12f, 0f), 0.0001f);
        }

        [Test]
        public void DreadManager_AccumulateAndHandling_ClampsSafely()
        {
            float dread = 0f;
            dread = DreadManager.AccumulateDreadForAccuracy(dread, 0.10f, 0.40f, 0.25f, 0.12f, 0f);
            Assert.AreEqual(0.40f, dread, 0.0001f);
            dread = DreadManager.AccumulateDreadForAccuracy(dread, 0.10f, 0.40f, 0.25f, 0.12f, 0f);
            Assert.AreEqual(0.80f, dread, 0.0001f);
            dread = DreadManager.AccumulateDreadForAccuracy(dread, 0.10f, 0.40f, 0.25f, 0.12f, 0f);
            Assert.AreEqual(1.00f, dread, 0.0001f);

            Assert.AreEqual(1.00f, DreadManager.ComputeHandlingForDread(0f, 0.35f), 0.0001f);
            Assert.AreEqual(0.35f, DreadManager.ComputeHandlingForDread(1f, 0.35f), 0.0001f);
            Assert.AreEqual(0.20f, DreadManager.ComputeHandlingForDread(1f, 0.05f), 0.0001f);
        }

        [Test]
        public void OceanAudioController_ComputeDipSettings_ScalesAndClampsSafely()
        {
            OceanAudioController.ComputeDipSettings(0f, 28f, 10f, 0.35f, 0.05f, out float iv0, out float vol0);
            OceanAudioController.ComputeDipSettings(1f, 28f, 10f, 0.35f, 0.05f, out float iv1, out float vol1);
            OceanAudioController.ComputeDipSettings(2f, 28f, 10f, 0.35f, 0.05f, out float ivOver, out float volOver);
            OceanAudioController.ComputeDipSettings(-1f, 28f, 0.2f, 0.35f, 0.001f, out float ivLow, out float volLow);
            OceanAudioController.ComputeDipSettings(1f, 28f, 0.2f, 0.35f, 0.001f, out float ivFloor, out float volFloor);

            Assert.AreEqual(28f, iv0, 0.001f);
            Assert.AreEqual(0.35f, vol0, 0.001f);
            Assert.AreEqual(10f, iv1, 0.001f);
            Assert.AreEqual(0.05f, vol1, 0.001f);
            Assert.AreEqual(iv1, ivOver, 0.001f);
            Assert.AreEqual(vol1, volOver, 0.001f);
            Assert.AreEqual(28f, ivLow, 0.001f);
            Assert.AreEqual(0.35f, volLow, 0.001f);
            Assert.GreaterOrEqual(ivFloor, 1f);
            Assert.GreaterOrEqual(volFloor, 0.05f);
        }

        [Test]
        public void OceanAudioController_AdvanceDipCycle_DipsAndRecoversSmoothly()
        {
            float nextDipTimer = 0.5f;
            float dipRemaining = 0f;
            float currentMul = 1f;

            // Advance 0.6s -> enters dip
            currentMul = OceanAudioController.AdvanceDipCycle(
                0.6f, 12f, 2f, 0.1f, 8f,
                ref nextDipTimer, ref dipRemaining, currentMul);
            Assert.Greater(dipRemaining, 0f);
            Assert.Less(currentMul, 1f);

            // Advance through remaining dip duration -> settles near 0.1 then recovers toward 1f
            for (int i = 0; i < 40; i++)
            {
                currentMul = OceanAudioController.AdvanceDipCycle(
                    0.1f, 12f, 2f, 0.1f, 8f,
                    ref nextDipTimer, ref dipRemaining, currentMul);
            }
            Assert.AreEqual(0f, dipRemaining, 0.0001f);
            Assert.Greater(currentMul, 0.9f);
        }

        [Test]
        public void CornerWatcherUI_TopDownCameraProjection_FallsBackToCamUpOnXZ()
        {
            Vector2 screenVel = CornerWatcherUI.ProjectWorldVelocityToScreen(
                new Vector3(-3f, 0f, -5f),
                Vector3.right,
                Vector3.down,
                Vector3.forward);

            Assert.AreEqual(-3f, screenVel.x, 0.001f);
            Assert.AreEqual(-5f, screenVel.y, 0.001f);
        }

        [Test]
        public void CornerWatcherUI_SteerOppositePushesOffscreen_SteerTowardClampsInward()
        {
            Vector2 topRight = new Vector2(1f, 1f).normalized;
            Vector2 offset = -topRight * 110f;

            // Steer opposite (down-left) pushes sprite out past offscreen margin
            for (int i = 0; i < 40; i++)
            {
                offset = CornerWatcherUI.ComputeCornerStep(
                    offset, new Vector2(-5f, -5f), topRight, 55f, 25f, 175f, 0.35f, 0.05f);
            }
            Assert.IsTrue(CornerWatcherUI.IsPushedOffscreen(offset, topRight, 140f));

            // Steer toward (up-right) pulls inward but clamps within maxInwardInset
            Vector2 inward = -topRight * 110f;
            for (int i = 0; i < 60; i++)
            {
                inward = CornerWatcherUI.ComputeCornerStep(
                    inward, new Vector2(6f, 6f), topRight, 55f, 25f, 175f, 0.35f, 0.05f);
            }
            Assert.IsFalse(CornerWatcherUI.IsPushedOffscreen(inward, topRight, 140f));
            Assert.LessOrEqual(inward.magnitude, 175.01f);
        }

        [Test]
        public void CornerWatcherUI_ShouldRemainActive_OnlyWhenSailingWithPuzzleClosed()
        {
            Assert.IsTrue(CornerWatcherUI.ShouldRemainActive(GameMode.Sailing, false));
            Assert.IsFalse(CornerWatcherUI.ShouldRemainActive(GameMode.Sailing, true));
            Assert.IsFalse(CornerWatcherUI.ShouldRemainActive(GameMode.OnFoot, false));
            Assert.IsFalse(CornerWatcherUI.ShouldRemainActive(GameMode.OnFoot, true));
        }

        [Test]
        public void CornerWatcherUI_ComputeSpawnAndTimeout_ScalesWithDread()
        {
            CornerWatcherUI.ComputeSpawnAndTimeout(0f, 0.04f, 0.30f, 7.5f, 4.5f, out float chance0, out float time0);
            CornerWatcherUI.ComputeSpawnAndTimeout(1f, 0.04f, 0.30f, 7.5f, 4.5f, out float chance1, out float time1);

            Assert.AreEqual(0.04f, chance0, 0.0001f);
            Assert.AreEqual(7.5f, time0, 0.0001f);
            Assert.AreEqual(0.30f, chance1, 0.0001f);
            Assert.AreEqual(4.5f, time1, 0.0001f);
        }

        [Test]
        public void CornerWatcherUI_DreadMax_BoatCanReverseOffscreenWithinMinEscapeTime()
        {
            Vector2 topRight = new Vector2(1f, 1f).normalized;
            Vector2 offset = -topRight * CornerWatcherUI.DefaultPeekInsetPixels;

            // Dread == 1f ShipController parameters: handling=0.35, forward=18, reverse=8, drag=1.8
            const float handling = 0.35f;
            const float drag = 1.8f;
            const float maxForwardAccel = 18f * handling;
            const float reverseAccel = 8f * handling;
            const float dt = 0.02f;

            Vector2 vel = new Vector2(0f, maxForwardAccel / drag); // sailing North at max speed (3.5 m/s)
            float totalTime = CornerWatcherUI.DefaultMinEscapeSeconds;
            int steps = Mathf.FloorToInt(totalTime / dt);
            int reactionSteps = Mathf.RoundToInt(0.5f / dt); // 0.5s human reaction delay

            bool cleared = false;
            for (int i = 0; i < steps; i++)
            {
                float accelZ = i < reactionSteps ? maxForwardAccel : -reverseAccel;
                vel.y += (accelZ - drag * vel.y) * dt;

                offset = CornerWatcherUI.ComputeCornerStep(
                    offset,
                    vel,
                    topRight,
                    CornerWatcherUI.DefaultEscapeSlideSpeed,
                    CornerWatcherUI.DefaultPullBackSpeed,
                    CornerWatcherUI.DefaultMaxInwardInsetPixels,
                    CornerWatcherUI.DefaultMinMoveThreshold,
                    dt);

                if (CornerWatcherUI.IsPushedOffscreen(offset, topRight, CornerWatcherUI.DefaultOffscreenPushMargin))
                {
                    cleared = true;
                    break;
                }
            }

            Assert.IsTrue(cleared, $"Watcher still on screen after {totalTime:F2}s at Dread=1f (offset={offset}, dot={Vector2.Dot(offset, topRight):F1} < {CornerWatcherUI.DefaultOffscreenPushMargin}).");
        }

        [Test]
        public void CornerWatcherUI_ShouldAutoResolveImageOnSelf_RejectsCanvasHost()
        {
            Assert.IsFalse(CornerWatcherUI.ShouldAutoResolveImageOnSelf(hasCanvasComponent: true));
            Assert.IsTrue(CornerWatcherUI.ShouldAutoResolveImageOnSelf(hasCanvasComponent: false));
        }

        [Test]
        public void SequentialIslandSpawner_ComputeDistanceBounds_ScalesWithStepAndDreadAndClampsSafely()
        {
            SequentialIslandSpawner.ComputeDistanceBounds(0, 50f, 75f, 25f, 260f, 0f, 30f, 25f, out float min0, out float max0);
            Assert.AreEqual(50f, min0, 0.0001f);
            Assert.AreEqual(75f, max0, 0.0001f);

            SequentialIslandSpawner.ComputeDistanceBounds(1, 50f, 75f, 25f, 260f, 0f, 30f, 25f, out float min1, out float max1);
            Assert.AreEqual(75f, min1, 0.0001f);
            Assert.AreEqual(100f, max1, 0.0001f);

            SequentialIslandSpawner.ComputeDistanceBounds(2, 50f, 75f, 25f, 260f, 1.5f, 30f, 25f, out float min2, out float max2);
            Assert.AreEqual(130f, min2, 0.0001f);
            Assert.AreEqual(155f, max2, 0.0001f);

            SequentialIslandSpawner.ComputeDistanceBounds(20, 50f, 75f, 25f, 260f, 1f, 30f, 25f, out float minCap, out float maxCap);
            Assert.AreEqual(260f, minCap, 0.0001f);
            Assert.AreEqual(260f, maxCap, 0.0001f);

            // Negative step, inverted min/max, and cap below minSafeClearance clamp safely to minSafeClearance
            SequentialIslandSpawner.ComputeDistanceBounds(-3, 40f, 20f, -10f, 15f, -1f, -5f, 25f, out float minSafe, out float maxSafe);
            Assert.AreEqual(25f, minSafe, 0.0001f);
            Assert.AreEqual(25f, maxSafe, 0.0001f);
        }

        [Test]
        public void SequentialIslandSpawner_ComputeSpawnDistance_InterpolatesAndClampsRoll()
        {
            float dMin = SequentialIslandSpawner.ComputeSpawnDistance(1, 50f, 75f, 25f, 260f, 0f, 30f, 25f, -0.5f);
            float dMid = SequentialIslandSpawner.ComputeSpawnDistance(1, 50f, 75f, 25f, 260f, 0f, 30f, 25f, 0.5f);
            float dMax = SequentialIslandSpawner.ComputeSpawnDistance(1, 50f, 75f, 25f, 260f, 0f, 30f, 25f, 1.5f);

            Assert.AreEqual(75f, dMin, 0.0001f);
            Assert.AreEqual(87.5f, dMid, 0.0001f);
            Assert.AreEqual(100f, dMax, 0.0001f);
        }

        [Test]
        public void SequentialIslandSpawner_ComputeSpawnPosition_PlacesOnHorizontalCircleAtSpawnY()
        {
            Vector3 origin = new Vector3(12f, 4f, -8f);
            const float distance = 90f;
            const float spawnY = 0f;

            Vector3 east = SequentialIslandSpawner.ComputeSpawnPosition(origin, spawnY, distance, 0f);
            Assert.AreEqual(102f, east.x, 0.001f);
            Assert.AreEqual(spawnY, east.y, 0.001f);
            Assert.AreEqual(-8f, east.z, 0.001f);

            Vector3 north = SequentialIslandSpawner.ComputeSpawnPosition(origin, spawnY, distance, 0.25f);
            Assert.AreEqual(12f, north.x, 0.001f);
            Assert.AreEqual(spawnY, north.y, 0.001f);
            Assert.AreEqual(82f, north.z, 0.001f);

            Vector3 arbitrary = SequentialIslandSpawner.ComputeSpawnPosition(origin, spawnY, distance, 0.37f);
            float horizontalDist = Vector2.Distance(new Vector2(origin.x, origin.z), new Vector2(arbitrary.x, arbitrary.z));
            Assert.AreEqual(distance, horizontalDist, 0.001f);
            Assert.AreEqual(spawnY, arbitrary.y, 0.001f);
        }

        [Test]
        public void SequentialIslandSpawner_ShouldAdvanceOnSailing_EnforcesLifecycleAndLiveness()
        {
            // Boot Sailing event before ever docking must not advance
            Assert.IsFalse(SequentialIslandSpawner.ShouldAdvanceOnSailing(true, false, false, true, true));
            // Missing current island must not advance
            Assert.IsFalse(SequentialIslandSpawner.ShouldAdvanceOnSailing(false, true, true, true, true));
            // Incomplete required puzzle keeps island alive if player boards early
            Assert.IsFalse(SequentialIslandSpawner.ShouldAdvanceOnSailing(true, true, false, true, true));
            // Completed puzzle advances
            Assert.IsTrue(SequentialIslandSpawner.ShouldAdvanceOnSailing(true, true, true, true, true));
            // Island without puzzle still advances (liveness)
            Assert.IsTrue(SequentialIslandSpawner.ShouldAdvanceOnSailing(true, true, false, true, false));
            // Optional completion flag advances even without finishing puzzle
            Assert.IsTrue(SequentialIslandSpawner.ShouldAdvanceOnSailing(true, true, false, false, true));
        }

        [Test]
        public void IslandAudioBeacon_PlaceholderClip_IsMonoClickFreeAndPitchScales()
        {
            AudioClip clip = IslandAudioBeacon.CreatePlaceholderBeaconClip();
            try
            {
                Assert.IsNotNull(clip);
                Assert.AreEqual(1, clip.channels);
                Assert.Greater(clip.samples, 1024);

                float[] data = new float[clip.samples];
                clip.GetData(data, 0);
                Assert.AreEqual(0f, data[0], 0.001f);
                Assert.AreEqual(0f, data[data.Length - 1], 0.001f);

                float peak = 0f;
                for (int i = 0; i < data.Length; i++)
                {
                    float abs = Mathf.Abs(data[i]);
                    if (abs > peak) peak = abs;
                }
                Assert.Greater(peak, 0.05f);
            }
            finally
            {
                Object.DestroyImmediate(clip);
            }

            Assert.AreEqual(1f, IslandAudioBeacon.ComputeStagePitch(1, 0f, 0.78f), 0.0001f);
            Assert.AreEqual(0.78f, IslandAudioBeacon.ComputeStagePitch(7, 0f, 0.78f), 0.0001f);
            Assert.AreEqual(0.78f, IslandAudioBeacon.ComputeStagePitch(2, 1f, 0.78f), 0.0001f);

            AnimationCurve rolloff = IslandAudioBeacon.BuildSpatialRolloffCurve(0.07f);
            Assert.AreEqual(1f, rolloff.Evaluate(0f), 0.001f);
            Assert.AreEqual(0.07f, rolloff.Evaluate(1f), 0.001f);
        }

        [Test]
        public void WatcherNoise_IntensityAndAudioScaleMonotonicallyWithPresence()
        {
            float startIntensity = CornerWatcherUI.ComputePresenceNoiseIntensity(0f, 8f, 0f, 1.5f);
            float midIntensity = CornerWatcherUI.ComputePresenceNoiseIntensity(4f, 8f, 0f, 1.5f);
            float endIntensity = CornerWatcherUI.ComputePresenceNoiseIntensity(8f, 8f, 0f, 1.5f);
            float overIntensity = CornerWatcherUI.ComputePresenceNoiseIntensity(20f, 8f, 0f, 1.5f);

            Assert.AreEqual(0f, startIntensity, 0.0001f);
            Assert.Greater(midIntensity, startIntensity);
            Assert.Less(midIntensity, endIntensity);
            Assert.AreEqual(1f, endIntensity, 0.0001f);
            Assert.AreEqual(1f, overIntensity, 0.0001f);

            OceanAudioController.ComputeWatcherNoiseParameters(0f, 0.65f, 0.85f, 1.25f, out float volOff, out _);
            OceanAudioController.ComputeWatcherNoiseParameters(midIntensity, 0.65f, 0.85f, 1.25f, out float volMid, out float pitchMid);
            OceanAudioController.ComputeWatcherNoiseParameters(1f, 0.65f, 0.85f, 1.25f, out float volMax, out float pitchMax);

            Assert.AreEqual(0f, volOff, 0.0001f);
            Assert.Greater(volMid, 0f);
            Assert.Greater(volMax, volMid);
            Assert.AreEqual(0.65f, volMax, 0.0001f);
            Assert.Greater(pitchMax, pitchMid);

            AudioClip noiseClip = OceanAudioController.CreatePlaceholderWatcherNoiseClip();
            try
            {
                Assert.IsNotNull(noiseClip);
                Assert.AreEqual(1, noiseClip.channels);
                float[] data = new float[noiseClip.samples];
                noiseClip.GetData(data, 0);
                Assert.AreEqual(0f, data[0], 0.001f);
                Assert.AreEqual(0f, data[data.Length - 1], 0.001f);
            }
            finally
            {
                Object.DestroyImmediate(noiseClip);
            }
        }

        [Test]
        public void EndlessOceanGrid_WrapPositionIntoGrid_KeepsInRangeAndLoopsAtThreeTiles()
        {
            const float tileSize = 300f;
            Vector3 shipPos = new Vector3(100f, 0.25f, 40f); // center tile is (0, 0)

            Vector3 nearPos = new Vector3(280f, 0f, -200f);
            Assert.AreEqual(nearPos, EndlessOceanGrid.WrapPositionIntoGrid(nearPos, shipPos, tileSize));

            Vector3 farEastPos = new Vector3(600f, 0f, 50f);
            Vector3 wrappedEast = EndlessOceanGrid.WrapPositionIntoGrid(farEastPos, shipPos, tileSize);
            Assert.AreEqual(-300f, wrappedEast.x, 0.001f);
            Assert.AreEqual(0f, wrappedEast.y, 0.001f);
            Assert.AreEqual(50f, wrappedEast.z, 0.001f);
        }
    }
}
