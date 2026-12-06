using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;

namespace FarNDone.Platform.Linux.Input;

/// <summary>One input event: a type (key, movement...), a code (which key, which axis) and a value.</summary>
public readonly record struct InputEvent(ushort Type, ushort Code, int Value);

/// <summary>
/// A virtual mouse + keyboard created through /dev/uinput.
/// For Linux it is a real device, exactly like a USB mouse you plug in, so it works on
/// Wayland and X11 alike, in every program. Closing it removes the device.
/// </summary>
public sealed class UinputDevice : IDisposable
{
    // On 64-bit Linux one event is 24 bytes:
    // time (16 bytes, left at 0: the kernel fills it) + type (2) + code (2) + value (4)
    internal const int EventSize = 24;

    // The "setup" block: bus/vendor/product/version (4 x 2 bytes) + name (80 bytes) + ff_effects_max (4)
    internal const int SetupSize = 92;
    private const int MaxNameBytes = 79; // 80 with the final zero C expects
    private const ushort BusVirtual = 0x06;

    private readonly int _fileDescriptor;
    // Two phones can send at the same time: their events must not be mixed
    private readonly Lock _lock = new();
    private bool _disposed;

    public UinputDevice(string name, IEnumerable<ushort> keys, IEnumerable<ushort> relativeAxes)
    {
        _fileDescriptor = LibC.open("/dev/uinput", LibC.OpenWriteOnly | LibC.OpenNonBlocking);
        if (_fileDescriptor < 0)
        {
            throw OpenError(Marshal.GetLastPInvokeError());
        }

        try
        {
            // 1. Say which kinds of events this device sends, and which keys/axes exactly.
            //    The kernel refuses events that were not declared here.
            Check(LibC.ioctl(_fileDescriptor, Ioctl.SetEventBit, LinuxKeyCodes.EvKey));
            foreach (ushort key in keys)
            {
                Check(LibC.ioctl(_fileDescriptor, Ioctl.SetKeyBit, key));
            }
            Check(LibC.ioctl(_fileDescriptor, Ioctl.SetEventBit, LinuxKeyCodes.EvRel));
            foreach (ushort axis in relativeAxes)
            {
                Check(LibC.ioctl(_fileDescriptor, Ioctl.SetRelativeBit, axis));
            }

            // 2. Give it a name and an identity, then 3. create it
            Check(LibC.ioctl(_fileDescriptor, Ioctl.DeviceSetup, SetupBytes(name)));
            Check(LibC.ioctl(_fileDescriptor, Ioctl.DeviceCreate, 0));
        }
        catch
        {
            LibC.close(_fileDescriptor);
            throw;
        }
        // Note: the desktop needs a fraction of a second to notice a new device,
        // so the very first events after startup can be ignored. Nobody types that fast.
    }

    /// <summary>
    /// Sends a group of events, followed by "end of group" (SYN_REPORT).
    /// Everything is written in ONE call, so the group always arrives together.
    /// </summary>
    public void Send(IReadOnlyList<InputEvent> events)
    {
        byte[] bytes = Encode(events);
        lock (_lock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            nint written = LibC.write(_fileDescriptor, bytes, bytes.Length);
            if (written != bytes.Length)
            {
                throw new IOException($"Could not write to /dev/uinput (error {Marshal.GetLastPInvokeError()})");
            }
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            LibC.ioctl(_fileDescriptor, Ioctl.DeviceDestroy, 0);
            LibC.close(_fileDescriptor);
        }
    }

    /// <summary>The bytes the kernel expects for these events, plus the final SYN_REPORT.</summary>
    internal static byte[] Encode(IReadOnlyList<InputEvent> events)
    {
        byte[] bytes = new byte[(events.Count + 1) * EventSize];
        for (int i = 0; i <= events.Count; i++)
        {
            InputEvent e = i < events.Count ? events[i] : new InputEvent(LinuxKeyCodes.EvSyn, LinuxKeyCodes.SynReport, 0);
            Span<byte> slot = bytes.AsSpan(i * EventSize, EventSize);
            // Bytes 0-15: the time, left at zero. "Little endian" = the byte order of x86 and ARM.
            BinaryPrimitives.WriteUInt16LittleEndian(slot[16..], e.Type);
            BinaryPrimitives.WriteUInt16LittleEndian(slot[18..], e.Code);
            BinaryPrimitives.WriteInt32LittleEndian(slot[20..], e.Value);
        }
        return bytes;
    }

    /// <summary>The "uinput_setup" block: identity and name of the device.</summary>
    internal static byte[] SetupBytes(string name)
    {
        byte[] bytes = new byte[SetupSize];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0), BusVirtual);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(2), 0x1209); // vendor (any value works)
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(4), 0xFA4D); // product
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(6), 1);      // version
        byte[] nameBytes = Encoding.UTF8.GetBytes(name);
        nameBytes.AsSpan(0, Math.Min(nameBytes.Length, MaxNameBytes)).CopyTo(bytes.AsSpan(8));
        return bytes;
    }

    private static void Check(int result)
    {
        if (result < 0)
        {
            throw new IOException($"/dev/uinput refused a setup command (error {Marshal.GetLastPInvokeError()})");
        }
    }

    private static Exception OpenError(int error) => error switch
    {
        LibC.PermissionDenied => new UnauthorizedAccessException(
            "No permission to use /dev/uinput, so the phone cannot move the mouse. See docs/SETUP.md, Linux step 1."),
        LibC.NoSuchFile => new FileNotFoundException(
            "/dev/uinput does not exist: the uinput kernel module is not loaded (sudo modprobe uinput)."),
        _ => new IOException($"Cannot open /dev/uinput (error {error})."),
    };
}

/// <summary>
/// The ioctl command numbers of uinput (from linux/uinput.h).
/// Linux builds each number from 4 parts: direction | size of the data | a letter ('U') | a number.
/// </summary>
internal static class Ioctl
{
    private const uint Write = 1u << 30;

    // _IO('U', n): a command without data
    private static nuint Io(uint number) => ('U' << 8) | number;

    // _IOW('U', n, size): a command that gives "size" bytes to the kernel
    private static nuint IoWrite(uint number, uint size) => Write | (size << 16) | ('U' << 8) | number;

    public static readonly nuint DeviceCreate = Io(1);
    public static readonly nuint DeviceDestroy = Io(2);
    public static readonly nuint DeviceSetup = IoWrite(3, UinputDevice.SetupSize);
    public static readonly nuint SetEventBit = IoWrite(100, sizeof(int));
    public static readonly nuint SetKeyBit = IoWrite(101, sizeof(int));
    public static readonly nuint SetRelativeBit = IoWrite(102, sizeof(int));
}
