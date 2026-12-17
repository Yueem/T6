using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace T6Launcher;

internal static class SavedLogins
{
    private static readonly string FilePath = Path.Combine(AppContext.BaseDirectory, "Data", "SavedLogins.dat");
    private static readonly string LockName = @"Local\T6Launcher.SavedLogins."
        + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(FilePath.ToUpperInvariant())));
    private const int MaximumFileBytes = 1024 * 1024;

    internal static Dictionary<string, string> Read()
    {
        byte[] encrypted;
        try
        {
            using var file = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            if (file.Length is < 1 or > MaximumFileBytes)
                throw new InvalidDataException(T("登入記錄檔案大小不正確。"));
            encrypted = new byte[(int)file.Length];
            file.ReadExactly(encrypted);
        }
        catch (FileNotFoundException) { return new(StringComparer.Ordinal); }
        catch (DirectoryNotFoundException) { return new(StringComparer.Ordinal); }

        byte[] data = Protect(encrypted, encrypt: false);
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(data)
                ?? throw new InvalidDataException(T("登入記錄格式不正確。"));
        }
        finally { CryptographicOperations.ZeroMemory(data); }
    }

    internal static void Save(string account, string password) =>
        Update(entries => entries[account] = password);

    internal static void Remove(string account) =>
        Update(entries => entries.Remove(account));

    private static void Update(Action<Dictionary<string, string>> change)
    {
        using var gate = new Mutex(false, LockName);
        try
        {
            if (!gate.WaitOne(TimeSpan.FromSeconds(2)))
                throw new IOException(T("登入記錄正在使用中。"));
        }
        catch (AbandonedMutexException) { /* The previous writer stopped. The file is replaced atomically. */ }

        try
        {
            var entries = Read();
            change(entries);
            if (entries.Count == 0)
            {
                if (File.Exists(FilePath))
                    File.Delete(FilePath);
                return;
            }

            byte[] data = JsonSerializer.SerializeToUtf8Bytes(entries);
            byte[] encrypted;
            try { encrypted = Protect(data, encrypt: true); }
            finally { CryptographicOperations.ZeroMemory(data); }
            if (encrypted.Length > MaximumFileBytes)
                throw new IOException(T("登入記錄已達容量上限。"));

            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            string pending = FilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(pending, encrypted);
                File.Move(pending, FilePath, overwrite: true);
            }
            finally
            {
                if (File.Exists(pending))
                    File.Delete(pending);
            }
        }
        finally { gate.ReleaseMutex(); }
    }

    // DPAPI uses the current Windows user when CRYPTPROTECT_LOCAL_MACHINE is absent.
    private static byte[] Protect(byte[] data, bool encrypt)
    {
        const int uiForbidden = 1;
        var input = GCHandle.Alloc(data, GCHandleType.Pinned);
        DataBlob output = default;
        try
        {
            var source = new DataBlob { Length = data.Length, Bytes = input.AddrOfPinnedObject() };
            bool success = encrypt
                ? CryptProtectData(ref source, null, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, uiForbidden, out output)
                : CryptUnprotectData(ref source, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, uiForbidden, out output);
            if (!success)
                throw new Win32Exception(Marshal.GetLastWin32Error());

            byte[] result = new byte[output.Length];
            Marshal.Copy(output.Bytes, result, 0, result.Length);
            return result;
        }
        finally
        {
            if (output.Bytes != IntPtr.Zero)
            {
                if (!encrypt)
                    Marshal.Copy(new byte[output.Length], 0, output.Bytes, output.Length);
                LocalFree(output.Bytes);
            }
            input.Free();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob
    {
        internal int Length;
        internal IntPtr Bytes;
    }

    [DllImport("crypt32.dll", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptProtectData(ref DataBlob input, string? description, IntPtr entropy,
        IntPtr reserved, IntPtr prompt, int flags, out DataBlob output);

    [DllImport("crypt32.dll", SetLastError = true, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptUnprotectData(ref DataBlob input, IntPtr description, IntPtr entropy,
        IntPtr reserved, IntPtr prompt, int flags, out DataBlob output);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern IntPtr LocalFree(IntPtr memory);
}
