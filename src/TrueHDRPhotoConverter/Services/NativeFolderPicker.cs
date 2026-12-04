using System.Runtime.InteropServices;

namespace TrueHDRPhotoConverter.Services;

/// <summary>
/// Trim-safe native Win32 COM <c>IFileDialog</c> folder picker (<c>FOS_PICKFOLDERS</c>).
/// Uses direct COM vtable calls via <see cref="LibraryImportAttribute"/> (zero built-in COM marshalling)
/// so it works reliably in unpackaged, trimmed WinUI 3 apps and renders the modern Windows 11 Explorer dialog.
/// </summary>
public static unsafe partial class NativeFolderPicker
{
    private const uint ClsCtxInprocServer = 0x1;
    private const uint FosPickFolders = 0x00000020;
    private const uint FosForceFileSystem = 0x00000040;
    private const uint FosPathMustExist = 0x00000800;
    private const uint SigdnFileSysPath = 0x80058000;
    private const int HResultCancelled = unchecked((int)0x800704C7);

    private static readonly Guid ClsidFileOpenDialog = new("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7");
    private static readonly Guid IidIFileDialog = new("42f85136-db7e-439c-85f1-e4075d135fc8");
    private static readonly Guid IidIShellItem = new("43826D1E-E718-42EE-BC55-A1E261C37BFE");

    public static string? PickFolder(nint ownerHwnd, string? title = null, string? initialFolder = null)
    {
        nint dialog = 0;
        nint initialItem = 0;
        nint resultItem = 0;
        nint pathPtr = 0;

        try
        {
            Guid clsid = ClsidFileOpenDialog;
            Guid iidDialog = IidIFileDialog;
            int hr = CoCreateInstance(in clsid, 0, ClsCtxInprocServer, in iidDialog, out dialog);
            if (hr < 0 || dialog == 0)
                Marshal.ThrowExceptionForHR(hr);

            nint* vtbl = *(nint**)dialog;

            // IFileDialog::GetOptions (slot 10) & SetOptions (slot 9)
            uint options = 0;
            hr = ((delegate* unmanaged[Stdcall]<nint, uint*, int>)vtbl[10])(dialog, &options);
            if (hr < 0) Marshal.ThrowExceptionForHR(hr);

            hr = ((delegate* unmanaged[Stdcall]<nint, uint, int>)vtbl[9])(dialog, options | FosPickFolders | FosForceFileSystem | FosPathMustExist);
            if (hr < 0) Marshal.ThrowExceptionForHR(hr);

            // IFileDialog::SetTitle (slot 17)
            if (!string.IsNullOrWhiteSpace(title))
            {
                fixed (char* pTitle = title)
                {
                    hr = ((delegate* unmanaged[Stdcall]<nint, char*, int>)vtbl[17])(dialog, pTitle);
                    if (hr < 0) Marshal.ThrowExceptionForHR(hr);
                }
            }

            // IFileDialog::SetFolder (slot 12)
            if (!string.IsNullOrWhiteSpace(initialFolder) && Directory.Exists(initialFolder))
            {
                Guid iidItem = IidIShellItem;
                if (SHCreateItemFromParsingName(initialFolder, 0, in iidItem, out initialItem) == 0 && initialItem != 0)
                {
                    ((delegate* unmanaged[Stdcall]<nint, nint, int>)vtbl[12])(dialog, initialItem);
                }
            }

            // IModalWindow::Show (slot 3)
            hr = ((delegate* unmanaged[Stdcall]<nint, nint, int>)vtbl[3])(dialog, ownerHwnd);
            if (hr == HResultCancelled)
                return null;
            if (hr < 0)
                Marshal.ThrowExceptionForHR(hr);

            // IFileDialog::GetResult (slot 20)
            hr = ((delegate* unmanaged[Stdcall]<nint, nint*, int>)vtbl[20])(dialog, &resultItem);
            if (hr < 0 || resultItem == 0)
                return null;

            // IShellItem::GetDisplayName (slot 5)
            nint* itemVtbl = *(nint**)resultItem;
            hr = ((delegate* unmanaged[Stdcall]<nint, uint, nint*, int>)itemVtbl[5])(resultItem, SigdnFileSysPath, &pathPtr);
            if (hr < 0) Marshal.ThrowExceptionForHR(hr);

            return pathPtr != 0 ? Marshal.PtrToStringUni(pathPtr) : null;
        }
        finally
        {
            if (pathPtr != 0) Marshal.FreeCoTaskMem(pathPtr);
            ReleaseCom(resultItem);
            ReleaseCom(initialItem);
            ReleaseCom(dialog);
        }
    }

    private static void ReleaseCom(nint comPtr)
    {
        if (comPtr == 0) return;
        nint* vtbl = *(nint**)comPtr;
        ((delegate* unmanaged[Stdcall]<nint, uint>)vtbl[2])(comPtr);
    }

    [LibraryImport("ole32.dll")]
    private static partial int CoCreateInstance(
        in Guid rclsid,
        nint pUnkOuter,
        uint dwClsContext,
        in Guid riid,
        out nint ppv);

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SHCreateItemFromParsingName(
        string pszPath,
        nint pbc,
        in Guid riid,
        out nint ppv);
}
