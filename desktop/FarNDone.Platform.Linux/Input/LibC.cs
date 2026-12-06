using System.Runtime.InteropServices;

namespace FarNDone.Platform.Linux.Input;

/// <summary>
/// The 4 functions of the C library (libc) we need to talk to the Linux kernel.
/// [DllImport] = "this C# method is really a C function, found in libc".
/// </summary>
internal static class LibC
{
    public const int OpenWriteOnly = 0x1;   // O_WRONLY
    public const int OpenNonBlocking = 0x800; // O_NONBLOCK

    // Error numbers (errno) we explain to the user
    public const int NoSuchFile = 2;          // ENOENT
    public const int PermissionDenied = 13;   // EACCES

    // SetLastError = true: keep the error number, read with Marshal.GetLastPInvokeError()
    [DllImport("libc", SetLastError = true)]
    public static extern int open(string path, int flags);

    // ioctl = "special command to a device". Two versions: with a number, or with a block of bytes.
    [DllImport("libc", SetLastError = true)]
    public static extern int ioctl(int fileDescriptor, nuint request, int value);

    [DllImport("libc", SetLastError = true)]
    public static extern int ioctl(int fileDescriptor, nuint request, byte[] data);

    [DllImport("libc", SetLastError = true)]
    public static extern nint write(int fileDescriptor, byte[] buffer, nint count);

    [DllImport("libc", SetLastError = true)]
    public static extern int close(int fileDescriptor);
}
