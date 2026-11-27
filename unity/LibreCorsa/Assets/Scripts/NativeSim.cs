using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace LibreCorsa
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct WheelFrame
    {
        public float SteerRad;
        public float SpinRad;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct DrivingFrame
    {
        private Vector3 position;
        private Quaternion rotation;
        public float SpeedKmh;
        public float Throttle;
        public float Brake;
        public int Gear;
        public int GroundedMask;
        private WheelFrame leftFront, rightFront, leftRear, rightRear;
        public float Rpm;
        public float RedlineRpm;
        public float TireScrub;
        public float KerbIntensity;

        // glTFast reflects X on import. Apply the same basis change to the native world.
        public Vector3 Position => new(-position.x, position.y, position.z);
        public Quaternion Rotation => new(rotation.x, -rotation.y, -rotation.z, rotation.w);

        public WheelFrame GetWheel(int index) => index switch
        {
            0 => leftFront,
            1 => rightFront,
            2 => leftRear,
            3 => rightRear,
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };
    }

    internal sealed class NativeSim : IDisposable
    {
        private const string Library = "LibreCorsaSim";
        private IntPtr world;

        public NativeSim(byte[] layout, byte[] road, byte[] walls)
        {
            world = lc_unity_create(layout, layout.Length, road, road.Length, walls, walls.Length);
            if (world == IntPtr.Zero)
                throw new InvalidOperationException("The native simulator could not load the RISE Short track data.");
        }

        public DrivingFrame Read()
        {
            lc_unity_read(world, out var frame);
            return frame;
        }

        public void Reset() => lc_unity_reset(world);

        public DrivingFrame Step(float seconds, float throttle, float brake, float steer, bool direct, bool reverse)
        {
            lc_unity_step(world, seconds, throttle, brake, steer, direct ? 1 : 0, reverse ? 1 : 0);
            return Read();
        }

        public void Dispose()
        {
            if (world == IntPtr.Zero)
                return;
            lc_unity_destroy(world);
            world = IntPtr.Zero;
        }

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr lc_unity_create(
            [In] byte[] layout, int layoutLength, [In] byte[] road, int roadLength, [In] byte[] walls, int wallsLength);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern void lc_unity_destroy(IntPtr world);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern void lc_unity_reset(IntPtr world);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern void lc_unity_step(IntPtr world, float seconds, float throttle, float brake, float steer, int direct, int reverse);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern void lc_unity_read(IntPtr world, out DrivingFrame frame);
    }
}
