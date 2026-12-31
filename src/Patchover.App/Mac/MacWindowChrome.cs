using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Threading;

namespace Patchover.App.Mac;

internal static class MacWindowChrome
{
    private const int MaterialUnderWindowBackground = 21;
    private const int EffectStateActive = 1;
    private const int BlendingBehindWindow = 0;
    private const int TitlebarSeparatorNone = 1;
    private const long WindowBelow = -1;
    private const ulong ViewWidthSizable = 2;
    private const ulong ViewHeightSizable = 16;

    public static void ApplyGlass(Window window)
    {
        if (!OperatingSystem.IsMacOS())
        {
            return;
        }

        window.Opened += (_, _) => ScheduleConfigure(window);
        window.Activated += (_, _) => ConfigureNativeWindow(window);
    }

    private static void ScheduleConfigure(Window window)
    {
        ConfigureNativeWindow(window);
        Dispatcher.UIThread.Post(() => ConfigureNativeWindow(window), DispatcherPriority.Loaded);
        Dispatcher.UIThread.Post(() => ConfigureNativeWindow(window), DispatcherPriority.Background);
    }

    private static void ConfigureNativeWindow(Window window)
    {
        if (window.TryGetPlatformHandle()?.Handle is not nint nsWindow || nsWindow == 0)
        {
            return;
        }

        var nsColorClass = objc_getClass("NSColor");
        if (nsColorClass != 0)
        {
            var clear = objc_msgSend(nsColorClass, sel("clearColor"));
            if (clear != 0)
            {
                objc_msgSend_void_ptr(nsWindow, sel("setBackgroundColor:"), clear);
            }
        }

        objc_msgSend_void_int(nsWindow, sel("setOpaque:"), 0);
        objc_msgSend_void_int(nsWindow, sel("setTitlebarAppearsTransparent:"), 1);
        objc_msgSend_void_long(nsWindow, sel("setTitlebarSeparatorStyle:"), TitlebarSeparatorNone);

        var appearance = CreateAppearance("NSAppearanceNameAqua");
        if (appearance != 0)
        {
            objc_msgSend_void_ptr(nsWindow, sel("setAppearance:"), appearance);
        }

        EnsureVibrancy(nsWindow);
    }

    private static void EnsureVibrancy(nint nsWindow)
    {
        var effectClass = objc_getClass("NSVisualEffectView");
        var contentView = objc_msgSend(nsWindow, sel("contentView"));
        if (effectClass == 0 || contentView == 0)
        {
            return;
        }

        var found = ConfigureExistingVibrancy(contentView, effectClass);
        if (found)
        {
            return;
        }

        var effect = objc_msgSend(objc_msgSend(effectClass, sel("alloc")), sel("init"));
        if (effect == 0)
        {
            return;
        }

        objc_msgSend_void_rect(effect, sel("setFrame:"), GetBounds(contentView));
        objc_msgSend_void_ulong(effect, sel("setAutoresizingMask:"), ViewWidthSizable | ViewHeightSizable);
        ConfigureEffectView(effect);
        objc_msgSend_void_ptr_long_ptr(contentView, sel("addSubview:positioned:relativeTo:"), effect, WindowBelow, 0);
    }

    private static bool ConfigureExistingVibrancy(nint view, nint effectClass)
    {
        var found = false;
        if (objc_msgSend_bool(view, sel("isKindOfClass:"), effectClass))
        {
            ConfigureEffectView(view);
            found = true;
        }

        var subviews = objc_msgSend(view, sel("subviews"));
        var count = (int)objc_msgSend(subviews, sel("count"));
        for (var i = 0; i < count; i++)
        {
            var child = objc_msgSend_int(subviews, sel("objectAtIndex:"), i);
            if (child != 0 && ConfigureExistingVibrancy(child, effectClass))
            {
                found = true;
            }
        }

        return found;
    }

    private static void ConfigureEffectView(nint effectView)
    {
        objc_msgSend_void_int(effectView, sel("setHidden:"), 0);
        objc_msgSend_void_int(effectView, sel("setMaterial:"), MaterialUnderWindowBackground);
        objc_msgSend_void_int(effectView, sel("setBlendingMode:"), BlendingBehindWindow);
        objc_msgSend_void_int(effectView, sel("setState:"), EffectStateActive);
    }

    private static CGRect GetBounds(nint view)
    {
        if (RuntimeInformation.ProcessArchitecture == Architecture.X64)
        {
            objc_msgSend_stret(out var rect, view, sel("bounds"));
            return rect;
        }

        return objc_msgSend_rect(view, sel("bounds"));
    }

    private static nint CreateAppearance(string name)
    {
        var appearanceClass = objc_getClass("NSAppearance");
        var stringClass = objc_getClass("NSString");
        if (appearanceClass == 0 || stringClass == 0)
        {
            return 0;
        }

        var nsName = objc_msgSend_str(stringClass, sel("stringWithUTF8String:"), name);
        if (nsName == 0)
        {
            return 0;
        }

        return objc_msgSend_ptr(appearanceClass, sel("appearanceNamed:"), nsName);
    }

    private static nint sel(string name) => sel_registerName(name);

    [StructLayout(LayoutKind.Sequential)]
    private struct CGRect
    {
        public double X;
        public double Y;
        public double Width;
        public double Height;
    }

    [DllImport("/usr/lib/libobjc.A.dylib")]
    private static extern nint objc_getClass(string name);

    [DllImport("/usr/lib/libobjc.A.dylib")]
    private static extern nint sel_registerName(string name);

    [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
    private static extern nint objc_msgSend(nint receiver, nint selector);

    [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
    private static extern nint objc_msgSend_int(nint receiver, nint selector, int arg);

    [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
    private static extern nint objc_msgSend_ptr(nint receiver, nint selector, nint arg);

    [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
    private static extern nint objc_msgSend_str(nint receiver, nint selector, string arg);

    [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
    private static extern CGRect objc_msgSend_rect(nint receiver, nint selector);

    [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend_stret")]
    private static extern void objc_msgSend_stret(out CGRect stret, nint receiver, nint selector);

    [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
    private static extern bool objc_msgSend_bool(nint receiver, nint selector, nint arg);

    [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
    private static extern void objc_msgSend_void_ptr(nint receiver, nint selector, nint arg);

    [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
    private static extern void objc_msgSend_void_int(nint receiver, nint selector, int arg);

    [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
    private static extern void objc_msgSend_void_long(nint receiver, nint selector, long arg);

    [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
    private static extern void objc_msgSend_void_ulong(nint receiver, nint selector, ulong arg);

    [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
    private static extern void objc_msgSend_void_rect(nint receiver, nint selector, CGRect arg);

    [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
    private static extern void objc_msgSend_void_ptr_long_ptr(nint receiver, nint selector, nint arg1, long arg2, nint arg3);
}
