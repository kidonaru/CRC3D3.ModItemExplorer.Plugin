using UnityEngine;
using Xunit;

namespace CRC3D3.ModItemExplorer.Plugin.Tests
{
    public class FreeCameraMotionTests
    {
        private const float MoveSpeed = 2f;
        private const float LookSpeed = 3f;

        private static FreeCameraPose Pose(float yaw, float pitch)
        {
            return new FreeCameraPose { position = new Vector3(1f, 2f, 3f), yaw = yaw, pitch = pitch };
        }

        private static FreeCameraPose Step(FreeCameraPose pose, FreeCameraInput input, float deltaTime = 1f)
        {
            return FreeCameraMotion.Step(pose, input, deltaTime, MoveSpeed, LookSpeed);
        }

        private static void AssertNear(Vector3 expected, Vector3 actual)
        {
            Assert.True((expected - actual).sqrMagnitude < 1e-8f, $"expected {expected:F5} but was {actual:F5}");
        }

        [Fact]
        public void ZeroInputKeepsPose()
        {
            var pose = Pose(30f, -20f);

            var next = Step(pose, new FreeCameraInput());

            Assert.Equal(pose.position, next.position);
            Assert.Equal(pose.yaw, next.yaw);
            Assert.Equal(pose.pitch, next.pitch);
        }

        [Fact]
        public void ForwardMovesWhereTheCameraLooks()
        {
            var pose = Pose(90f, 0f);

            var next = Step(pose, new FreeCameraInput { move = new Vector3(0f, 0f, 1f) }, deltaTime: 0.5f);

            AssertNear(pose.position + new Vector3(1f, 0f, 0f), next.position);
        }

        [Fact]
        public void ForwardWhileLookingDownDescends()
        {
            var pose = Pose(0f, 90f - 1f);

            var next = Step(pose, new FreeCameraInput { move = new Vector3(0f, 0f, 1f) });

            Assert.True(next.position.y < pose.position.y - MoveSpeed * 0.99f);
        }

        [Fact]
        public void RightIsPerpendicularToFacingAndHorizontal()
        {
            var pose = Pose(0f, 45f);

            var next = Step(pose, new FreeCameraInput { move = new Vector3(1f, 0f, 0f) });

            AssertNear(pose.position + new Vector3(MoveSpeed, 0f, 0f), next.position);
        }

        [Fact]
        public void UpIsWorldUpRegardlessOfFacing()
        {
            var pose = Pose(130f, 60f);

            var next = Step(pose, new FreeCameraInput { move = new Vector3(0f, 1f, 0f) });

            AssertNear(pose.position + new Vector3(0f, MoveSpeed, 0f), next.position);
        }

        [Fact]
        public void DiagonalIsNotFasterThanStraight()
        {
            var pose = Pose(0f, 0f);

            var next = Step(pose, new FreeCameraInput { move = new Vector3(1f, 0f, 1f) });

            Assert.Equal(MoveSpeed, (next.position - pose.position).magnitude, 4);
        }

        [Fact]
        public void FastMovesFartherByTheMultiplier()
        {
            var pose = Pose(0f, 0f);
            var move = new Vector3(0f, 0f, 1f);

            var normal = Step(pose, new FreeCameraInput { move = move });
            var fast = Step(pose, new FreeCameraInput { move = move, fast = true });

            Assert.Equal(
                (normal.position - pose.position).magnitude * FreeCameraMotion.FastMultiplier,
                (fast.position - pose.position).magnitude,
                4);
        }

        [Fact]
        public void WheelMovesAlongFacingWithoutDeltaTime()
        {
            var pose = Pose(-90f, 0f);

            var next = Step(pose, new FreeCameraInput { wheel = 1f }, deltaTime: 0f);

            AssertNear(pose.position + new Vector3(-MoveSpeed * FreeCameraMotion.WheelSeconds, 0f, 0f), next.position);
        }

        [Fact]
        public void MouseRightTurnsRightAndMouseUpLooksUp()
        {
            var next = Step(Pose(0f, 0f), new FreeCameraInput { look = new Vector2(1f, 1f) });

            Assert.Equal(LookSpeed, next.yaw, 4);
            Assert.Equal(-LookSpeed, next.pitch, 4);
        }

        [Theory]
        [InlineData(-1000f, FreeCameraMotion.MaxPitch)]
        [InlineData(1000f, -FreeCameraMotion.MaxPitch)]
        public void PitchIsClamped(float mouseY, float expectedPitch)
        {
            var next = Step(Pose(0f, 0f), new FreeCameraInput { look = new Vector2(0f, mouseY) });

            Assert.Equal(expectedPitch, next.pitch);
        }

        [Theory]
        [InlineData(0f, 0f, 1f)]
        [InlineData(1f, 0f, 0f)]
        [InlineData(-0.3f, -0.5f, -0.8f)]
        [InlineData(0.6f, 0.7f, 0.2f)]
        public void PoseFromForwardRoundTrips(float x, float y, float z)
        {
            var forward = new Vector3(x, y, z);
            var position = new Vector3(4f, 5f, 6f);

            var pose = FreeCameraMotion.PoseFrom(position, forward);

            Assert.Equal(position, pose.position);
            AssertNear(forward.normalized, FreeCameraMotion.Forward(pose.yaw, pose.pitch));
        }

        [Fact]
        public void PoseFromStraightDownClampsPitch()
        {
            var pose = FreeCameraMotion.PoseFrom(Vector3.zero, Vector3.down);

            Assert.Equal(FreeCameraMotion.MaxPitch, pose.pitch);
        }
    }
}
