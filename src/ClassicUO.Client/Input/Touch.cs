// SPDX-License-Identifier: BSD-2-Clause
#if IOS || ANDROID
using Microsoft.Xna.Framework;
using System.Collections.Generic;

namespace ClassicUO.Input
{
    /// <summary>
    /// Tracks active touch points. The "primary" finger (first one down) is
    /// automatically mapped to synthetic mouse events by GameController.
    /// Additional fingers are available for the virtual joystick overlay.
    /// </summary>
    internal static class Touch
    {
        private static readonly Dictionary<ulong, Point> _touchPoints = new Dictionary<ulong, Point>();

        /// <summary>Finger ID of the touch that is mapped to the mouse, or null if no touch is active.</summary>
        public static ulong? PrimaryFingerId { get; private set; }

        /// <summary>All currently active touch points keyed by SDL fingerID, in logical screen pixels.</summary>
        public static IReadOnlyDictionary<ulong, Point> TouchPoints => _touchPoints;

        /// <summary>
        /// Screen rectangle of the virtual joystick. Set by MobileOverlayGump.
        /// Touches that land inside this area are suppressed from mouse-event generation.
        /// </summary>
        public static Rectangle JoystickArea { get; set; }

        /// <summary>
        /// Finger currently claimed by the virtual joystick. Set by MobileOverlayGump.
        /// Motion and up events for this finger are suppressed from mouse-event generation.
        /// </summary>
        public static ulong? JoystickFingerId { get; set; }

        public static void Down(ulong fingerId, int x, int y)
        {
            _touchPoints[fingerId] = new Point(x, y);
            if (PrimaryFingerId == null)
            {
                PrimaryFingerId = fingerId;
            }
        }

        public static void Move(ulong fingerId, int x, int y)
        {
            if (_touchPoints.ContainsKey(fingerId))
            {
                _touchPoints[fingerId] = new Point(x, y);
            }
        }

        public static void Up(ulong fingerId)
        {
            _touchPoints.Remove(fingerId);

            if (PrimaryFingerId == fingerId)
            {
                PrimaryFingerId = null;

                // Promote another active finger to primary, if any.
                foreach (ulong id in _touchPoints.Keys)
                {
                    PrimaryFingerId = id;
                    break;
                }
            }
        }

        /// <summary>Returns the last known position of the given finger, or Point.Zero if not active.</summary>
        public static Point GetPosition(ulong fingerId)
        {
            return _touchPoints.TryGetValue(fingerId, out Point pt) ? pt : Point.Zero;
        }
    }
}
#endif // IOS || ANDROID
