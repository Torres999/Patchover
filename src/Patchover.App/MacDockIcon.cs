using System.Runtime.InteropServices;

namespace Patchover.App;

internal static class MacDockIcon
{
    public static void Apply(string pngPath)
    {
        if (!OperatingSystem.IsMacOS())
        {
            return;
        }

        NativeLibrary.Load("/System/Library/Frameworks/AppKit.framework/AppKit");
        SetProcessName("Patchover");
        if (!File.Exists(pngPath))
        {
            return;
        }

        var utf8 = Marshal.StringToCoTaskMemUTF8(pngPath);
        var path = objc_msgSend_ptr(
            objc_getClass("NSString"),
            sel_registerName("stringWithUTF8String:"),
            utf8);
        Marshal.FreeCoTaskMem(utf8);
        var image = objc_msgSend(
            objc_getClass("NSImage"),
            sel_registerName("alloc"));
        image = objc_msgSend_ptr(image, sel_registerName("initWithContentsOfFile:"), path);
        if (image == 0)
        {
            return;
        }

        var app = objc_msgSend(objc_getClass("NSApplication"), sel_registerName("sharedApplication"));
        objc_msgSend_void(app, sel_registerName("setApplicationIconImage:"), image);
    }

    private static void SetProcessName(string name)
    {
        var utf8 = Marshal.StringToCoTaskMemUTF8(name);
        var nsName = objc_msgSend_ptr(
            objc_getClass("NSString"),
            sel_registerName("stringWithUTF8String:"),
            utf8);
        Marshal.FreeCoTaskMem(utf8);
        var process = objc_msgSend(objc_getClass("NSProcessInfo"), sel_registerName("processInfo"));
        objc_msgSend_void(process, sel_registerName("setProcessName:"), nsName);
    }

    [DllImport("/usr/lib/libobjc.A.dylib")]
    private static extern nint objc_getClass(string name);

    [DllImport("/usr/lib/libobjc.A.dylib")]
    private static extern nint sel_registerName(string name);

    [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
    private static extern nint objc_msgSend(nint receiver, nint selector);

    [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
    private static extern nint objc_msgSend_ptr(nint receiver, nint selector, nint arg);

    [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
    private static extern void objc_msgSend_void(nint receiver, nint selector, nint arg);
}
