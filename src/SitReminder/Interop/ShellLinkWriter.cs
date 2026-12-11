using System.Runtime.InteropServices;
using System.Text;

namespace SitReminder.Interop;

/// <summary>
/// 通过 COM 创建/更新 .lnk 快捷方式，并写入 System.AppUserModel.ID 属性。
/// 未打包的 Win32 程序要能弹 Toast，必须有这样一个带 AUMID 的开始菜单快捷方式。
/// </summary>
internal static class ShellLinkWriter
{
    private static readonly Guid ShellLinkClsid = new("00021401-0000-0000-C000-000000000046");
    private static readonly PROPERTYKEY PkeyAppUserModelId = new()
    {
        Fmtid = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"),
        Pid = 5,
    };

    public static void Create(
        string linkPath,
        string targetPath,
        string arguments,
        string description,
        string appUserModelId,
        string? iconPath = null,
        int iconIndex = 0)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(linkPath)!);

        object? shellLink = null;
        IntPtr valuePtr = IntPtr.Zero;
        try
        {
            var shellLinkType = Type.GetTypeFromCLSID(ShellLinkClsid)
                                ?? throw new InvalidOperationException("找不到 ShellLink COM 组件。");
            shellLink = Activator.CreateInstance(shellLinkType)!;
            var link = (IShellLinkW)shellLink;

            link.SetPath(targetPath);
            link.SetArguments(arguments);
            link.SetWorkingDirectory(Path.GetDirectoryName(targetPath)!);
            link.SetDescription(description);
            link.SetShowCmd(SwShowNormal);
            if (!string.IsNullOrEmpty(iconPath))
            {
                link.SetIconLocation(iconPath, iconIndex);
            }

            var propertyStore = (IPropertyStore)shellLink;
            valuePtr = Marshal.StringToCoTaskMemUni(appUserModelId);
            var value = new PROPVARIANT
            {
                vt = (ushort)VarType.VT_LPWSTR,
                pointerValue = valuePtr,
            };
            var key = PkeyAppUserModelId;
            propertyStore.SetValue(ref key, ref value);
            propertyStore.Commit();

            var persistFile = (IPersistFile)shellLink;
            try
            {
                persistFile.Save(linkPath, true);
            }
            catch (COMException)
            {
                // 开始菜单索引/通知平台可能正持有旧文件（ERROR_USER_MAPPED_FILE），删掉再来一次。
                if (File.Exists(linkPath))
                {
                    File.SetAttributes(linkPath, FileAttributes.Normal);
                    File.Delete(linkPath);
                }

                persistFile.Save(linkPath, true);
            }
        }
        finally
        {
            if (valuePtr != IntPtr.Zero)
            {
                Marshal.FreeCoTaskMem(valuePtr);
            }

            if (shellLink is not null)
            {
                Marshal.FinalReleaseComObject(shellLink);
            }
        }
    }

    private const int SwShowNormal = 1;

    private enum VarType : ushort
    {
        VT_LPWSTR = 31,
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROPERTYKEY
    {
        public Guid Fmtid;
        public uint Pid;
    }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct PROPVARIANT
    {
        [FieldOffset(0)] public ushort vt;
        [FieldOffset(8)] public IntPtr pointerValue;
    }

    [ComImport]
    [Guid("000214F9-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cch, IntPtr pfd, uint fFlags);
        void GetIDList(out IntPtr ppidl);
        void SetIDList(IntPtr pidl);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cch);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cch);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cch);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
        void GetHotkey(out short pwHotkey);
        void SetHotkey(short wHotkey);
        void GetShowCmd(out int piShowCmd);
        void SetShowCmd(int iShowCmd);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cch, out int piIcon);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, uint dwReserved);
        void Resolve(IntPtr hwnd, uint fFlags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
    }

    [ComImport]
    [Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        void GetCount(out uint cProps);
        void GetAt(uint iProp, out PROPERTYKEY pkey);
        void GetValue(ref PROPERTYKEY key, out PROPVARIANT pv);
        void SetValue(ref PROPERTYKEY key, ref PROPVARIANT pv);
        void Commit();
    }

    [ComImport]
    [Guid("0000010B-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPersistFile
    {
        void GetClassID(out Guid pClassID);
        [PreserveSig] int IsDirty();
        void Load([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, uint dwMode);
        void Save([MarshalAs(UnmanagedType.LPWStr)] string? pszFileName, [MarshalAs(UnmanagedType.Bool)] bool fRemember);
        void SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string? pszFileName);
        void GetCurFile([MarshalAs(UnmanagedType.LPWStr)] out string ppszFileName);
    }
}
