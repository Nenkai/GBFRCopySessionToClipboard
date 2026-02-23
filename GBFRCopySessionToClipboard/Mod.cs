using System.Runtime.InteropServices;
using System.Text;

using Reloaded.Mod.Interfaces;
using Reloaded.Memory.Interfaces;
using Reloaded.Hooks.Definitions;
using Reloaded.Hooks.Definitions.Enums;
using Reloaded.Memory.SigScan.ReloadedII.Interfaces;

using RyoTune.Reloaded;

using TextCopy;

using GBFRCopySessionToClipboard.Template;


#if DEBUG
using System.Diagnostics;
#endif

namespace GBFRCopySessionToClipboard;

/// <summary>
/// Your mod logic goes here.
/// </summary>
public unsafe class Mod : ModBase // <= Do not Remove.
{
    /// <summary>
    /// Provides access to the mod loader API.
    /// </summary>
    private readonly IModLoader _modLoader;

    /// <summary>
    /// Provides access to the Reloaded.Hooks API.
    /// </summary>
    /// <remarks>This is null if you remove dependency on Reloaded.SharedLib.Hooks in your mod.</remarks>
    private readonly IReloadedHooks? _hooks;

    /// <summary>
    /// Provides access to the Reloaded logger.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// Entry point into the mod, instance that created this class.
    /// </summary>
    private readonly IMod _owner;

    /// <summary>
    /// Provides access to this mod's configuration.
    /// </summary>
    private Config _configuration;

    /// <summary>
    /// The configuration of the currently executing mod.
    /// </summary>
    private readonly IModConfig _modConfig;

    public unsafe delegate void /*ui::component::*/Text__SetText(nint a1, GameString* str, uint unkHash, int unk);
    public static Text__SetText WRAPPER_Text__SetText;

    public delegate void /*ui::component::*/Text__SetTextArgument(nint @this, uint argumentIndex, nint textPtr);
    public static Text__SetTextArgument WRAPPER_Text__SetTextArgument;

    public delegate void UnkComponentSetImage(nint @this, uint unk, uint index, byte a4);
    public static UnkComponentSetImage WRAPPER_UnkComponentSetImage;

    private delegate void SetSessionIdTextComponent(nint @this, GameString* str, uint unkHash, int a4);
    private IAsmHook ASMHOOK_SetSessionIdToTextComponent;
    private IReverseWrapper<SetSessionIdTextComponent> RW_SetSessionIdTextComponent;

    private readonly ToastMessageType CopiedToClipboard_MessageId;

    private ToastSystem _toastSystem;
    public static nint UpdateCounterPointer;
    public static nint UnkUiPointerAccess;

    public Mod(ModContext context)
    {
        _modLoader = context.ModLoader;
        _hooks = context.Hooks;
        _logger = context.Logger;
        _owner = context.Owner;
        _configuration = context.Configuration;
        _modConfig = context.ModConfig;

#if DEBUG
        // Attaches debugger in debug mode; ignored in release.
        Debugger.Launch();
#endif
        Project.Initialize(_modConfig, _modLoader, _logger);

        _toastSystem = new();
        _toastSystem.SetupHooks();
        CopiedToClipboard_MessageId = _toastSystem.Register("Session ID copied to clipboard.");

        WeakReference<IStartupScanner> startupScanner = _modLoader.GetController<IStartupScanner>();
        if (!startupScanner.TryGetTarget(out IStartupScanner? target))
        {
            _logger.WriteLine($"[{_modConfig.ModId}] Unable to get IStartupScanner?");
            return;
        }

        Project.Scans.AddScan("UnkUiPointerAccess", (addr) =>
            UnkUiPointerAccess = (nint)(addr + (*(int*)(addr + 3)) + 7)); // mov     cs:g_qword_7FF720A907E8, rax
        Project.Scans.AddScan("UpdateCounterPointerWrite", (addr) =>
            UpdateCounterPointer = (nint)(addr + (*(int*)(addr + 4)) + 8)); // lock inc cs:g_UpdateNumber

        // Find function that sets the text for a ui component
        Project.Scans.AddScanHook(nameof(Text__SetText), (addr, hooks) =>
            WRAPPER_Text__SetText = _hooks!.CreateWrapper<Text__SetText>(addr, out _));
        Project.Scans.AddScanHook(nameof(Text__SetTextArgument), (addr, hooks) =>
            WRAPPER_Text__SetTextArgument = _hooks!.CreateWrapper<Text__SetTextArgument>(addr, out _));
        Project.Scans.AddScanHook(nameof(UnkComponentSetImage), (addr, hooks) =>
            WRAPPER_UnkComponentSetImage = _hooks!.CreateWrapper<UnkComponentSetImage>(addr, out _));

        // Install a asmhook to the call that sets the text for the session id's text component
        Project.Scans.AddScanHook("SessionId_SetText_Call", (addr, hooks) => 
        {
            string[] initialFunction =
            {
                $"use64",
                $"{Utilities.PushCallerRegisters}",
                "sub rsp, 0x20",
                $"{_hooks!.Utilities.GetAbsoluteCallMnemonics(SetSessionIdTextComponent_Override, out RW_SetSessionIdTextComponent)}",
                "add rsp, 0x20",
                $"{Utilities.PopCallerRegisters}",
            };
            ASMHOOK_SetSessionIdToTextComponent = _hooks!.CreateAsmHook(initialFunction, addr, AsmHookBehaviour.ExecuteFirst).Activate();
        });
    }

    private void SetSessionIdTextComponent_Override(nint @this, GameString* stringWrapper, uint unkHash, int a4)
    {
        string str = Marshal.PtrToStringAnsi(stringWrapper->StringPtr, (int)stringWrapper->Length);
        if (str != "**** **** **** ****")
        {
            ClipboardService.SetText(str);

            _toastSystem.Push((int)CopiedToClipboard_MessageId);
        }
    }

    #region Standard Overrides
    public override void ConfigurationUpdated(Config configuration)
    {
        // Apply settings from configuration.
        // ... your code here.
        _configuration = configuration;
        _logger.WriteLine($"[{_modConfig.ModId}] Config Updated: Applying");
    }

    #endregion

    #region For Exports, Serialization etc.
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider declaring as nullable.
    public Mod() { }
#pragma warning restore CS8618
    #endregion
}

[StructLayout(LayoutKind.Explicit)]
public struct ToastSystemMaybe
{
    [FieldOffset(0x258)]
    public nint UIToastsUnk;
}

public struct GameString
{
    public nint StringPtr;
    public uint Length;

    public GameString(nint strPtr, uint length)
    {
        StringPtr = strPtr;
        Length = length;
    }
}
