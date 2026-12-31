using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace Translato.Core;

public static partial class Secrets
{
    private const string Prefix = Edition.Name + "/";
    private const int CRED_TYPE_GENERIC = 1;
    private const int CRED_PERSIST_LOCAL_MACHINE = 2;

    private static readonly HashSet<string> Known = new();
    private static readonly object Gate = new();

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct CREDENTIAL
    {
        public int Flags;
        public int Type;
        public string TargetName;
        public string? Comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public int CredentialBlobSize;
        public IntPtr CredentialBlob;
        public int Persist;
        public int AttributeCount;
        public IntPtr Attributes;
        public string? TargetAlias;
        public string? UserName;
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredWriteW(ref CREDENTIAL cred, int flags);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredReadW(string target, int type, int flags, out IntPtr cred);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredDeleteW(string target, int type, int flags);

    [DllImport("advapi32.dll")]
    private static extern void CredFree(IntPtr buffer);

    public static void Save(string name, string value)
    {
        value = value.Trim();
        if (value.Length == 0)
        {
            Delete(name);
            return;
        }
        var bytes = Encoding.Unicode.GetBytes(value);
        var blob = Marshal.AllocHGlobal(bytes.Length);
        try
        {
            Marshal.Copy(bytes, 0, blob, bytes.Length);
            var cred = new CREDENTIAL
            {
                Type = CRED_TYPE_GENERIC,
                TargetName = Prefix + name,
                UserName = "Translato",
                Comment = "Translato API key (stored on this PC only)",
                CredentialBlob = blob,
                CredentialBlobSize = bytes.Length,
                Persist = CRED_PERSIST_LOCAL_MACHINE,
            };
            if (!CredWriteW(ref cred, 0))
                throw new InvalidOperationException(Loc.F("err.saveKey", Marshal.GetLastWin32Error()));
            Remember(value);
        }
        finally
        {
            Array.Clear(bytes);
            Marshal.FreeHGlobal(blob);
        }
    }

    public static string? Load(string name)
    {
        if (!CredReadW(Prefix + name, CRED_TYPE_GENERIC, 0, out var ptr)) return null;
        try
        {
            var cred = Marshal.PtrToStructure<CREDENTIAL>(ptr);
            if (cred.CredentialBlobSize == 0) return null;
            var value = Marshal.PtrToStringUni(cred.CredentialBlob, cred.CredentialBlobSize / 2);
            Remember(value);
            return value;
        }
        finally
        {
            CredFree(ptr);
        }
    }

    public static bool Has(string name) => !string.IsNullOrEmpty(Load(name));

    public static void Delete(string name) => CredDeleteW(Prefix + name, CRED_TYPE_GENERIC, 0);

    public static string Mask(string? value) =>
        string.IsNullOrEmpty(value) ? "" : "••••" + (value.Length > 8 ? value[^4..] : "");

    private static void Remember(string value)
    {
        if (value.Length < 6) return;
        lock (Gate) Known.Add(value);
    }

    public static string Redact(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        lock (Gate)
        {
            foreach (var k in Known)
                text = text.Replace(k, Mask(k), StringComparison.Ordinal);
        }
        text = AuthPattern().Replace(text, m => m.Groups[1].Value + "••••");
        return text;
    }

    [GeneratedRegex(@"((?:key|api_key|apikey|token|Authorization|x-api-key|Bearer|DeepL-Auth-Key|Api-Key)[=:\s""]+)(?:(?=[A-Za-z_\-:.+/=]*[0-9])[A-Za-z0-9_\-:.+/=]{8,}|[A-Za-z0-9_\-:.+/=]{20,})", RegexOptions.IgnoreCase)]
    private static partial Regex AuthPattern();
}
