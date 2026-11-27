using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace FIASCO.Services;

/// <summary>
/// Works out the first name of whoever is signed in to Windows, for the home page greeting.
/// Tries, in order:
/// 1. The display name (set on work and school PCs).
/// 2. The account's full name (for Microsoft accounts this is the name on the account).
/// 3. The sign-in name, like "matt".
/// Returns "" if none of these work, and the greeting then leaves the name out.
/// </summary>
public static class UserNameProvider
{
    public static string GetFirstName()
    {
        try
        {
            string? name = DisplayName() ?? FullName() ?? Environment.UserName;
            return FirstWord(name);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or InvalidOperationException)
        {
            return FirstWord(Environment.UserName);
        }
    }

    private static string FirstWord(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "";

        name = name.Trim();

        // Work PCs often give "Surname, First": use the part after the comma.
        int comma = name.IndexOf(',');
        if (comma >= 0 && comma < name.Length - 1)
            name = name[(comma + 1)..].Trim();

        string first = name.Split(' ', '.', '_')[0];

        // "matt" becomes "Matt"; names that already have capitals are left as they are.
        return first.All(char.IsLower)
            ? CultureInfo.CurrentCulture.TextInfo.ToTitleCase(first)
            : first;
    }

    // ---- 1. Display name -------------------------------------------------

    private const int NameDisplay = 3;

    [DllImport("secur32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetUserNameEx(int nameFormat, StringBuilder nameBuffer, ref uint size);

    private static string? DisplayName()
    {
        uint size = 256;
        var buffer = new StringBuilder((int)size);
        return GetUserNameEx(NameDisplay, buffer, ref size) && buffer.Length > 0 ? buffer.ToString() : null;
    }

    // ---- 2. Account full name ----------------------------------------------

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct UserInfo10
    {
        public string Name;
        public string Comment;
        public string UserComment;
        public string FullName;
    }

    [DllImport("netapi32.dll", CharSet = CharSet.Unicode)]
    private static extern int NetUserGetInfo(string? serverName, string userName, int level, out IntPtr buffer);

    [DllImport("netapi32.dll")]
    private static extern int NetApiBufferFree(IntPtr buffer);

    private static string? FullName()
    {
        if (NetUserGetInfo(null, Environment.UserName, 10, out IntPtr buffer) != 0)
            return null;

        try
        {
            var info = Marshal.PtrToStructure<UserInfo10>(buffer);
            return string.IsNullOrWhiteSpace(info.FullName) ? null : info.FullName;
        }
        finally
        {
            NetApiBufferFree(buffer);
        }
    }
}
