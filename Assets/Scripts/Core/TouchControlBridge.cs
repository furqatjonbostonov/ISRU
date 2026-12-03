using UnityEngine;

namespace MarsOutpost.Core
{
    /// <summary>
    /// Lightweight static input bridge allowing virtual touch controls (mobile/tablet browsers)
    /// to drive the Astronaut and Rover alongside desktop keyboard input with zero allocations.
    /// </summary>
    public static class TouchControlBridge
    {
        public static Vector2 MoveAxis { get; set; }

        private static bool _jumpPending;
        private static bool _actionPending;

        public static void RequestJump() => _jumpPending = true;
        public static void RequestAction() => _actionPending = true;

        public static bool ConsumeJump()
        {
            if (!_jumpPending) return false;
            _jumpPending = false;
            return true;
        }

        public static bool ConsumeAction()
        {
            if (!_actionPending) return false;
            _actionPending = false;
            return true;
        }

        public static void Reset()
        {
            MoveAxis = Vector2.zero;
            _jumpPending = false;
            _actionPending = false;
        }
    }
}
