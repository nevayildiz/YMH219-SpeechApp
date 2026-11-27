using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace SpeechApp.Interop;

/// <summary>macOS AudioToolbox çerçevesindeki AudioQueue C API'si (mikrofon kaydı için).</summary>
[SupportedOSPlatform("macos")]
internal static class AudioToolbox
{
    private const string Lib = "/System/Library/Frameworks/AudioToolbox.framework/AudioToolbox";

    /// <summary>'lpcm' — doğrusal PCM.</summary>
    public const uint FormatLinearPcm = 0x6C70636D;

    /// <summary>kLinearPCMFormatFlagIsSignedInteger | kLinearPCMFormatFlagIsPacked</summary>
    public const uint FlagsSignedPacked = 0x4 | 0x8;

    [StructLayout(LayoutKind.Sequential)]
    public struct AudioStreamBasicDescription
    {
        public double SampleRate;
        public uint FormatId;
        public uint FormatFlags;
        public uint BytesPerPacket;
        public uint FramesPerPacket;
        public uint BytesPerFrame;
        public uint ChannelsPerFrame;
        public uint BitsPerChannel;
        public uint Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct AudioQueueBuffer
    {
        public uint AudioDataBytesCapacity;
        public IntPtr AudioData;
        public uint AudioDataByteSize;
        public IntPtr UserData;
        public uint PacketDescriptionCapacity;
        public IntPtr PacketDescriptions;
        public uint PacketDescriptionCount;
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void InputCallback(IntPtr userData, IntPtr queue, IntPtr buffer,
        IntPtr startTime, uint numberPacketDescriptions, IntPtr packetDescriptions);

    [DllImport(Lib)]
    public static extern int AudioQueueNewInput(ref AudioStreamBasicDescription format, InputCallback callback,
        IntPtr userData, IntPtr callbackRunLoop, IntPtr callbackRunLoopMode, uint flags, out IntPtr queue);

    [DllImport(Lib)]
    public static extern int AudioQueueAllocateBuffer(IntPtr queue, uint byteSize, out IntPtr buffer);

    [DllImport(Lib)]
    public static extern int AudioQueueEnqueueBuffer(IntPtr queue, IntPtr buffer, uint numPacketDescs, IntPtr packetDescs);

    [DllImport(Lib)]
    public static extern int AudioQueueStart(IntPtr queue, IntPtr startTime);

    [DllImport(Lib)]
    public static extern int AudioQueueStop(IntPtr queue, [MarshalAs(UnmanagedType.I1)] bool immediate);

    [DllImport(Lib)]
    public static extern int AudioQueueDispose(IntPtr queue, [MarshalAs(UnmanagedType.I1)] bool immediate);
}
