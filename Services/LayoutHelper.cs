using System;
using ActionRing.Models;

namespace ActionRing.Services
{
    public static class LayoutHelper
    {
        public static double GetAngleDegrees(int index, int count, AppConfig config)
        {
            count = Math.Clamp(count, 1, 12);

            if (count == 1)
                return -90.0;

            if (count == 2)
            {
                bool vertical = string.Equals(config?.Layout2Bubbles, "Vertical", StringComparison.OrdinalIgnoreCase);
                if (vertical)
                    return index == 0 ? -90.0 : 90.0;
                return index == 0 ? 180.0 : 0.0;
            }

            if (count == 3)
            {
                bool pointDown = string.Equals(config?.Layout3Bubbles, "Down", StringComparison.OrdinalIgnoreCase);
                if (pointDown)
                {
                    return index switch
                    {
                        0 => -150.0,
                        1 => -30.0,
                        _ => 90.0
                    };
                }
                return index switch
                {
                    0 => -90.0,
                    1 => 30.0,
                    _ => 150.0
                };
            }

            if (count == 4)
            {
                bool square = string.Equals(config?.Layout4Bubbles, "Square", StringComparison.OrdinalIgnoreCase);
                if (square)
                {
                    return index switch
                    {
                        0 => -135.0,
                        1 => -45.0,
                        2 => 45.0,
                        _ => 135.0
                    };
                }
                return index switch
                {
                    0 => -90.0,
                    1 => 0.0,
                    2 => 90.0,
                    _ => 180.0
                };
            }

            return -90.0 + (360.0 / count) * index;
        }

        public static double GetAngleRadians(int index, int count, AppConfig config)
        {
            return GetAngleDegrees(index, count, config) * Math.PI / 180.0;
        }

        public static string GetLayoutSummary(int count, AppConfig config)
        {
            return count switch
            {
                1 => "Bulle unique (au-dessus du centre)",
                2 => string.Equals(config?.Layout2Bubbles, "Vertical", StringComparison.OrdinalIgnoreCase)
                    ? "Vertical"
                    : "Horizontal",
                3 => string.Equals(config?.Layout3Bubbles, "Down", StringComparison.OrdinalIgnoreCase)
                    ? "Triangle (sommet vers le bas)"
                    : "Triangle (sommet vers le haut)",
                4 => string.Equals(config?.Layout4Bubbles, "Square", StringComparison.OrdinalIgnoreCase)
                    ? "Carré"
                    : "Losange",
                _ => $"Anneau circulaire ({count} bulles)"
            };
        }
    }
}