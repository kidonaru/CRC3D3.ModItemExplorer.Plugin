using UnityEngine;
using Xunit;

namespace CRC3D3.ModItemExplorer.Plugin.Tests
{
    public class EulerDisplayTests
    {
        private static readonly Quaternion Turned = new Quaternion(0f, 0.9961947f, 0f, -0.08715574f);

        [Fact]
        public void ShowsTheTypedAnglesWhileTheRotationIsUnchanged()
        {
            var display = new EulerDisplay();
            display.Remember(3, Turned, new Vector3(0f, 190f, 0f));

            Assert.True(display.TryGet(3, Turned, out var euler));
            Assert.Equal(new Vector3(0f, 190f, 0f), euler);
        }

        [Fact]
        public void ForgetsTheAnglesWhenTheRotationChangesElsewhere()
        {
            var display = new EulerDisplay();
            display.Remember(3, Turned, new Vector3(0f, 190f, 0f));
            var nudged = Turned;
            nudged.w = BitIncrement(nudged.w);

            Assert.False(display.TryGet(3, nudged, out _));
            Assert.False(display.TryGet(3, new Quaternion(-Turned.x, -Turned.y, -Turned.z, -Turned.w), out _));
        }

        [Fact]
        public void ForgetsTheAnglesForAnotherPlacement()
        {
            var display = new EulerDisplay();
            display.Remember(3, Turned, new Vector3(0f, 190f, 0f));

            Assert.False(display.TryGet(4, Turned, out _));
            Assert.False(new EulerDisplay().TryGet(0, default, out _));
        }

        private static float BitIncrement(float value)
        {
            return System.BitConverter.Int32BitsToSingle(System.BitConverter.SingleToInt32Bits(value) + 1);
        }
    }

    public class EditSessionTests
    {
        [Fact]
        public void KeystrokesInOneFieldStayOneEditUntilFocusLeaves()
        {
            var session = new EditSession();
            Assert.False(session.Continues(1, EditGesture.Typing, 42));
            Assert.True(session.Open(1, EditGesture.Typing, 42));

            Assert.True(session.Continues(1, EditGesture.Typing, 42));
            Assert.False(session.ShouldCommit(false, false, 42, 1));
            Assert.False(session.Continues(1, EditGesture.Typing, 43));
            Assert.True(session.ShouldCommit(false, false, 43, 1));
            Assert.True(session.ShouldCommit(false, false, 0, 1));
        }

        [Fact]
        public void TypingEndsOnAnyClick()
        {
            var session = new EditSession();
            session.Open(1, EditGesture.Typing, 42);

            Assert.True(session.ShouldCommit(false, true, 42, 1));
        }

        [Fact]
        public void DragEndsWhenTheButtonIsReleased()
        {
            var session = new EditSession();
            session.Open(1, EditGesture.Drag, 0);

            Assert.True(session.Continues(1, EditGesture.Drag, 0));
            Assert.False(session.ShouldCommit(true, false, 0, 1));
            Assert.True(session.ShouldCommit(false, false, 0, 1));
        }

        [Fact]
        public void ChangingTheSelectionEndsTheEdit()
        {
            var session = new EditSession();
            session.Open(1, EditGesture.Drag, 0);

            Assert.True(session.ShouldCommit(true, false, 0, 2));
            Assert.False(session.Continues(2, EditGesture.Drag, 0));
        }

        [Fact]
        public void ClicksNeverOpenAnEditAndBreakTheOpenOne()
        {
            var session = new EditSession();
            Assert.False(session.Open(1, EditGesture.Click, 0));
            Assert.False(session.IsOpen);

            session.Open(1, EditGesture.Typing, 42);
            Assert.False(session.Continues(1, EditGesture.Click, 42));

            session.Close();
            Assert.False(session.IsOpen);
            Assert.False(session.ShouldCommit(false, true, 0, 0));
        }
    }
}
