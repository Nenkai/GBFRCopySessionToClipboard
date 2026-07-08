using System.Runtime.InteropServices;
using System.Text;

using Reloaded.Mod.Interfaces;
using Reloaded.Memory.Interfaces;
using Reloaded.Hooks.Definitions;
using Reloaded.Hooks.Definitions.Enums;

using NenTools.Reloaded.ScanManager.Interfaces;

using TextCopy;

using gbfrelink.utility.manager.Interfaces;

using GBFRCopySessionToClipboard.Template;
using GBFRCopySessionToClipboard.Toasts;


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

    private delegate void SetSessionIdTextComponent(nint @this, GameString* str, uint unkHash, int a4);
    private static IAsmHook ASMHOOK_SetSessionIdToTextComponent;
    private static IReverseWrapper<SetSessionIdTextComponent> RW_SetSessionIdTextComponent;

    private readonly ToastMessageType _toastCopiedToClipboard;

    private ToastSystem _toastSystem;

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

        if (_hooks is null)
        {
            _logger.WriteLine($"[{_modConfig.ModId}] ERROR: IReloadedHooks is null?", Color.Red);
            return;
        }

        WeakReference<IScanManager> scanManagerRef = _modLoader.GetController<IScanManager>();
        if (!scanManagerRef.TryGetTarget(out IScanManager? scanManager))
        {
            _logger.WriteLine($"[{_modConfig.ModId}] ERROR: Unable to get IScanManager?", Color.Red);
            return;
        }

        WeakReference<IUserDefinedParams> userDefinedParamsRef = _modLoader.GetController<IUserDefinedParams>();
        if (!userDefinedParamsRef.TryGetTarget(out IUserDefinedParams? userDefinedParams))
        {
            _logger.WriteLine($"[{_modConfig.ModId}] ERROR: Unable to get IUserDefinedParams?", Color.Red);
            return;
        }

        string? signatureGroup = "";
        if (!userDefinedParams.IsEndlessRagnarok())
        {
            signatureGroup = "granblue_fantasy_relink_v1.3";
        }
        else
        {
            var version = userDefinedParams.GetGameVersion();
            if (version == GameVersion.RelinkEndlessRagnarok_Demo)
                signatureGroup = "granblue_fantasy_relink_er_demo";
        }

        string signaturesFolder = Path.Combine(_modLoader.GetDirectoryForModId(_modConfig.ModId), "Signatures");
        scanManager.InitializeScans(signaturesFolder, _modConfig.ModId);

        _toastSystem = new ToastSystem(scanManager, _hooks, userDefinedParams);
        _toastSystem.SetupHooks(signatureGroup);
        _toastCopiedToClipboard = _toastSystem.Register("Session ID copied to clipboard.");

        // Install a asmhook to the call that sets the text for the session id's text component
        scanManager.AddScan("SessionId_SetText_Call", signatureGroup, (addr) => 
        {
            string[] initialFunction =
            {
                $"use64",
                $"{HookUtils.PushCallerRegistersX64}",
                "sub rsp, 0x20",
                $"{_hooks!.Utilities.GetAbsoluteCallMnemonics(SetSessionIdTextComponent_Override, out RW_SetSessionIdTextComponent)}",
                "add rsp, 0x20",
                $"{HookUtils.PopCallerRegistersX64}",
            };
            ASMHOOK_SetSessionIdToTextComponent = _hooks!.CreateAsmHook(initialFunction, addr, new AsmHookOptions()
            {
                Behaviour = AsmHookBehaviour.ExecuteFirst,
                PreferRelativeJump = true, // <- This is the only way I could make it work in Endless Ragnarok
                MaxOpcodeSize = 5,         // <- combined with this
            }).Activate();

            // ^ Mainly what would happen is that the game tries to execute an instruction at addr+6 rather than +7, which could just be a random instruction
            // since it reads an instruction out of part of an address that changes
            // For some even more strange reason, no breakpoints before addr in IDA would hit
        });
    }

    private void SetSessionIdTextComponent_Override(nint @this, GameString* stringWrapper, uint unkHash, int a4)
    {
        string str = Marshal.PtrToStringAnsi(stringWrapper->StringPtr, (int)stringWrapper->Length);
        if (str != "**** **** **** ****")
        {
            _logger.WriteLine($"[{_modConfig.ModId}] Session Id copied to clipboard: {str}", Color.LightGreen);
            ClipboardService.SetText(str);

            _toastSystem.Push((int)_toastCopiedToClipboard);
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
