using System;

namespace RoadTrip.World
{
    /// <summary>
    /// Deterministic, double-precision-safe hashing and 2D gradient noise utilities.
    /// Uses 64-bit integer lattice coordinates so terrain noise never loses precision
    /// across arbitrarily long floating-origin road trips (100+ km).
    /// </summary>
    public static class DeterministicNoise
    {
        public static uint Hash(int seed, int a, int b = 0)
        {
            unchecked
            {
                uint h = (uint)seed * 374761393u;
                h += (uint)a * 668265263u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h += (uint)b * 2246822519u;
                h = (h ^ (h >> 16)) * 3266489917u;
                h ^= h >> 15;
                return h;
            }
        }

        public static uint HashLong(int seed, long a, long b)
        {
            unchecked
            {
                ulong h = (ulong)(uint)seed * 0x9E3779B97F4A7C15UL;
                h ^= (ulong)a * 0xBF58476D1CE4E5B9UL;
                h = (h ^ (h >> 30)) * 0x94D049BB133111EBUL;
                h ^= (ulong)b * 0xD6E8FEB86659FD93UL;
                h = (h ^ (h >> 27)) * 0x94D049BB133111EBUL;
                h ^= h >> 31;
                return (uint)(h & 0xFFFFFFFFUL);
            }
        }

        public static float Hash01(int seed, int a, int b = 0)
        {
            return (Hash(seed, a, b) & 0x00FFFFFFu) / 16777216f;
        }

        public static float SignedHash(int seed, int a, int b = 0)
        {
            return Hash01(seed, a, b) * 2f - 1f;
        }

        public static float Perlin2D(double x, double z, int seed)
        {
            long x0 = FloorToLong(x);
            long z0 = FloorToLong(z);
            long x1 = x0 + 1L;
            long z1 = z0 + 1L;

            float fx = (float)(x - x0);
            float fz = (float)(z - z0);

            float u = SmoothStep5(fx);
            float v = SmoothStep5(fz);

            float n00 = GradDot(HashLong(seed, x0, z0), fx, fz);
            float n10 = GradDot(HashLong(seed, x1, z0), fx - 1f, fz);
            float n01 = GradDot(HashLong(seed, x0, z1), fx, fz - 1f);
            float n11 = GradDot(HashLong(seed, x1, z1), fx - 1f, fz - 1f);

            float nx0 = n00 + (n10 - n00) * u;
            float nx1 = n01 + (n11 - n01) * u;
            // Remap roughly from [-0.707, +0.707] into [0, 1] matching Unity PerlinNoise semantics.
            float val = (nx0 + (nx1 - nx0) * v) * 0.72f + 0.5f;
            if (val < 0f) return 0f;
            if (val > 1f) return 1f;
            return val;
        }

        public static float Fbm2D(double x, double z, int seed, int octaves, float lacunarity = 2f, float gain = 0.5f)
        {
            float sum = 0f;
            float amp = 1f;
            float norm = 0f;
            double freq = 1.0;

            for (int i = 0; i < octaves; i++)
            {
                sum += Perlin2D(x * freq, z * freq, seed + i * 1013) * amp;
                norm += amp;
                amp *= gain;
                freq *= lacunarity;
            }

            return norm > 0f ? sum / norm : 0.5f;
        }

        public static float SmoothStep01(float edge0, float edge1, float x)
        {
            float denom = edge1 - edge0;
            if (Math.Abs(denom) < 1e-6f) return x >= edge1 ? 1f : 0f;
            float t = (x - edge0) / denom;
            if (t < 0f) t = 0f;
            else if (t > 1f) t = 1f;
            return t * t * (3f - 2f * t);
        }

        public static float SmoothStep5(float t)
        {
            if (t < 0f) t = 0f;
            else if (t > 1f) t = 1f;
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }

        private static long FloorToLong(double v)
        {
            long i = (long)v;
            return v < i ? i - 1L : i;
        }

        private static float GradDot(uint hash, float x, float z)
        {
            switch (hash & 7u)
            {
                case 0: return x + z;
                case 1: return -x + z;
                case 2: return x - z;
                case 3: return -x - z;
                case 4: return x;
                case 5: return -x;
                case 6: return z;
                default: return -z;
            }
        }
    }
}
