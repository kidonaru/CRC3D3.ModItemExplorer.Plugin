using UnityEngine;
using Xunit;

namespace CRC3D3.ModItemExplorer.Plugin.Tests
{
    public class FreeCameraMotionTests
    {
        private const int SettleFrames = 200;

        private static readonly Vector3 CameraPosition = new Vector3(1f, 2f, 3f);
        private const float FocusDistance = 2f;

        /// <summary>CameraPosition から yaw・pitch の向きで入ったカメラ</summary>
        private static FreeCameraOrbit Entered(float yaw, float pitch)
        {
            return FreeCameraMotion.Enter(CameraPosition, FreeCameraMotion.Forward(yaw, pitch), FocusDistance);
        }

        private static FreeCameraOrbit Run(FreeCameraOrbit orbit, FreeCameraInput input, int frames = 1)
        {
            for (var i = 0; i < frames; i++)
            {
                orbit = FreeCameraMotion.Step(orbit, input);
            }
            return orbit;
        }

        private static FreeCameraOrbit Settle(FreeCameraOrbit orbit)
        {
            return Run(orbit, new FreeCameraInput(), SettleFrames);
        }

        private static void AssertNear(Vector3 expected, Vector3 actual, float tolerance = 1e-4f)
        {
            Assert.True((expected - actual).magnitude < tolerance, $"expected {expected:F5} but was {actual:F5}");
        }

        [Theory]
        [InlineData(0f, 0f, 1f)]
        [InlineData(1f, 0f, 0f)]
        [InlineData(-0.3f, -0.5f, -0.8f)]
        [InlineData(0.6f, 0.7f, 0.2f)]
        public void EnteringKeepsTheCameraWhereItWasAndLooksTheSameWay(float x, float y, float z)
        {
            var forward = new Vector3(x, y, z);

            var orbit = FreeCameraMotion.Enter(CameraPosition, forward, FocusDistance);

            AssertNear(CameraPosition, FreeCameraMotion.Position(orbit));
            AssertNear(forward.normalized, FreeCameraMotion.Forward(orbit.yaw, orbit.pitch));
            Assert.Equal(FocusDistance, orbit.distance);
        }

        [Theory]
        [InlineData(-5f, 0.1f)]
        [InlineData(0.05f, 0.1f)]
        [InlineData(7f, 7f)]
        [InlineData(500f, 100f)]
        public void EnteringOrbitsTheGivenFocusWithinTheDistanceRange(float distance, float expected)
        {
            var orbit = FreeCameraMotion.Enter(CameraPosition, Vector3.forward, distance);

            Assert.Equal(expected, orbit.distance);
            AssertNear(CameraPosition + Vector3.forward * expected, orbit.target);
            AssertNear(CameraPosition, FreeCameraMotion.Position(orbit));
        }

        [Fact]
        public void EnteringStraightDownClampsPitchAndKeepsTheCameraWhereItWas()
        {
            var orbit = FreeCameraMotion.Enter(CameraPosition, Vector3.down, FocusDistance);

            Assert.Equal(FreeCameraMotion.MaxPitch, orbit.pitch);
            AssertNear(CameraPosition, FreeCameraMotion.Position(orbit));
        }

        [Fact]
        public void ZeroInputKeepsTheCameraStill()
        {
            var orbit = Entered(30f, -20f);

            var next = Run(orbit, new FreeCameraInput(), 10);

            AssertNear(FreeCameraMotion.Position(orbit), FreeCameraMotion.Position(next));
            Assert.Equal(orbit.yaw, next.yaw);
            Assert.Equal(orbit.pitch, next.pitch);
        }

        [Fact]
        public void MouseRightTurnsRightAndMouseUpLooksUp()
        {
            var orbit = Entered(0f, 0f);

            var next = Run(orbit, new FreeCameraInput { rotate = new Vector2(1f, 1f) });

            Assert.True(next.yaw > orbit.yaw);
            Assert.True(next.pitch < orbit.pitch);
        }

        [Fact]
        public void RotationKeepsGoingAfterTheMouseStopsAndSlowsDown()
        {
            var orbit = Run(Entered(0f, 0f), new FreeCameraInput { rotate = new Vector2(1f, 0f) });

            var a = Run(orbit, new FreeCameraInput());
            var b = Run(a, new FreeCameraInput());
            var settled = Settle(b);

            Assert.True(a.yaw - orbit.yaw > 0f);
            Assert.True(b.yaw - a.yaw > 0f);
            Assert.True(b.yaw - a.yaw < a.yaw - orbit.yaw);
            Assert.Equal(settled.yaw, Settle(settled).yaw, 4);
        }

        [Fact]
        public void RotationOrbitsAroundTheTarget()
        {
            var orbit = Entered(0f, 0f);

            var next = Settle(Run(orbit, new FreeCameraInput { rotate = new Vector2(5f, 3f) }, 5));

            AssertNear(orbit.target, next.target);
            Assert.Equal(orbit.distance, (FreeCameraMotion.Position(next) - next.target).magnitude, 4);
        }

        [Theory]
        [InlineData(-1000f, FreeCameraMotion.MaxPitch)]
        [InlineData(1000f, -FreeCameraMotion.MaxPitch)]
        public void PitchIsClamped(float mouseY, float expectedPitch)
        {
            var next = Settle(Run(Entered(0f, 0f), new FreeCameraInput { rotate = new Vector2(0f, mouseY) }));

            Assert.Equal(expectedPitch, next.pitch);
        }

        [Fact]
        public void ZoomEasesTowardTheNewDistance()
        {
            var orbit = Entered(0f, 0f);

            var first = Run(orbit, new FreeCameraInput { zoom = 1f });
            var settled = Settle(first);

            Assert.True(first.distance < orbit.distance);
            Assert.True(first.distance > orbit.distance - 1f);
            Assert.Equal(orbit.distance - 1f, settled.distance, 4);
            AssertNear(orbit.target, settled.target);
        }

        [Theory]
        [InlineData(1000f, FreeCameraMotion.MinDistance)]
        [InlineData(-1000f, FreeCameraMotion.MaxDistance)]
        public void ZoomIsClamped(float scroll, float expectedDistance)
        {
            var next = Settle(Run(Entered(0f, 0f), new FreeCameraInput { zoom = scroll }));

            Assert.Equal(expectedDistance, next.distance, 3);
        }

        [Fact]
        public void PanMovesTheTargetAlongScreenRightAndUp()
        {
            // yaw 90 は +X を向くので画面の右は -Z。pitch 45 で下を向くと画面の上は前へ傾く
            var orbit = Entered(90f, 45f);

            var left = Settle(Run(orbit, new FreeCameraInput { pan = new Vector2(1f, 0f) }));
            var down = Settle(Run(orbit, new FreeCameraInput { pan = new Vector2(0f, 1f) }));

            AssertNear(orbit.target + new Vector3(0f, 0f, 1f) * FreeCameraMotion.MoveSpeed, left.target);
            var up = new Vector3(Mathf.Sqrt(0.5f), Mathf.Sqrt(0.5f), 0f);
            AssertNear(orbit.target - up * FreeCameraMotion.MoveSpeed, down.target);
        }

        [Fact]
        public void MoveForwardAndRightFollowTheCamera()
        {
            var orbit = Entered(90f, 0f);

            var forward = Settle(Run(orbit, new FreeCameraInput { move = new Vector3(0f, 0f, 1f) }, 10));
            var right = Settle(Run(orbit, new FreeCameraInput { move = new Vector3(1f, 0f, 0f) }, 10));

            AssertNear(orbit.target + new Vector3(10f * FreeCameraMotion.MoveSpeed, 0f, 0f), forward.target);
            AssertNear(orbit.target + new Vector3(0f, 0f, -10f * FreeCameraMotion.MoveSpeed), right.target);
        }

        [Fact]
        public void MoveUpGoesStraightUpEvenWhenLookingDown()
        {
            var orbit = Entered(30f, 60f);

            var up = Settle(Run(orbit, new FreeCameraInput { move = new Vector3(0f, 1f, 0f) }, 10));

            AssertNear(orbit.target + Vector3.up * (10f * FreeCameraMotion.MoveSpeed), up.target);
        }

        [Fact]
        public void FastMovesFartherInTheSameDirection()
        {
            var orbit = Entered(0f, 0f);
            var input = new FreeCameraInput { move = new Vector3(0f, 0f, 1f) };

            var normal = Settle(Run(orbit, input, 10));
            input.fast = true;
            var fast = Settle(Run(orbit, input, 10));

            AssertNear(orbit.target + (normal.target - orbit.target) * FreeCameraMotion.FastMultiplier, fast.target);
        }

        [Fact]
        public void CameraStaysAtDistanceLookingAtTheTarget()
        {
            var orbit = Entered(20f, 10f);
            var input = new FreeCameraInput
            {
                rotate = new Vector2(2f, -1f),
                pan = new Vector2(0.5f, 0.3f),
                zoom = 0.4f,
                move = new Vector3(1f, 0f, 1f),
            };

            for (var i = 0; i < 20; i++)
            {
                orbit = FreeCameraMotion.Step(orbit, input);
                var toTarget = orbit.target - FreeCameraMotion.Position(orbit);
                Assert.Equal(orbit.distance, toTarget.magnitude, 4);
                AssertNear(FreeCameraMotion.Forward(orbit.yaw, orbit.pitch), toTarget.normalized);
            }
        }
    }
}
