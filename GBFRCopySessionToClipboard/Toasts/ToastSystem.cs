using gbfrelink.utility.manager.Interfaces;

using NenTools.Reloaded.ScanManager.Interfaces;

using Reloaded.Hooks.Definitions;
using Reloaded.Hooks.Definitions.Enums;
using Reloaded.Memory.Interfaces;
using Reloaded.Memory.Pointers;
using Reloaded.Memory.SigScan.ReloadedII.Interfaces;
using Reloaded.Mod.Interfaces;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace GBFRCopySessionToClipboard.Toasts;

public unsafe class ToastSystem
{
    private readonly IScanManager _scanManager;
    private readonly IReloadedHooks _hooks;
    private readonly IUserDefinedParams _userParams;

    public delegate int /*ui::component::*/ControllerInformationToast__SetBackground(ControllerInformationToast* @this, nint a2, nint a3, nint a4);
    private ControllerInformationToast__SetBackground WRAPPER_ControllerInformationToast__SetBackground;

    public delegate int /*ui::component::*/ControllerInformationToast__ProcessMessage(ControllerInformationToast* @this, ToastMessage* message);
    private IHook<ControllerInformationToast__ProcessMessage> HOOK_ControllerInformationToast_ProcessMessage;

    public delegate void UIToasts_AddEvent5(nint @this, ToastMessageType message, byte unkFlag);
    private static UIToasts_AddEvent5 WRAPPER_UIToasts_AddEvent5;

    public delegate void UIObject__SetUpdateState(nint @this, byte state);
    public static UIObject__SetUpdateState WRAPPER_UIObject__SetUpdateState;

    public unsafe delegate void /*ui::component::*/Text__SetText(nint a1, GameString* str, uint unkHash, int unk);
    public static Text__SetText WRAPPER_Text__SetText;

    public delegate void /*ui::component::*/Text__SetTextArgument(nint @this, uint argumentIndex, nint textPtr);
    public static Text__SetTextArgument WRAPPER_Text__SetTextArgument;

    public delegate void UnkComponentSetImage(nint @this, uint unk, uint index, byte a4);
    public static UnkComponentSetImage WRAPPER_UnkComponentSetImage;

    private nint ToastSystemMaybePtrAddr;
    private static nint UpdateCounterPointer;
    private static nint UnkUiPointerAccess;

    public Dictionary<ToastMessageType, string> _messages = [];

    public ToastSystem(IScanManager scanManager, IReloadedHooks hooks, IUserDefinedParams userParams)
    {
        _scanManager = scanManager;
        _hooks = hooks;
        _userParams = userParams;
    }

    public void SetupHooks(string? signatureGroup)
    {
        // Find toast system
        _scanManager.AddScan("ToastSystemMaybePtrAddrAccess", signatureGroup, (addr) =>
            ToastSystemMaybePtrAddr = HookUtils.GetAbsoluteAddressFromRelative(addr + 3)); // mov rax, cs:g_ToastSystemMaybe

        // Find function that adds a toast
        _scanManager.AddScan(nameof(UIToasts_AddEvent5), signatureGroup, (addr) =>
            WRAPPER_UIToasts_AddEvent5 = _hooks!.CreateWrapper<UIToasts_AddEvent5>(addr, out _));

        _scanManager.AddScan(nameof(ControllerInformationToast__SetBackground), signatureGroup, (addr) =>
            WRAPPER_ControllerInformationToast__SetBackground = _hooks!.CreateWrapper<ControllerInformationToast__SetBackground>(addr, out _));

        _scanManager.AddScan(nameof(ControllerInformationToast__ProcessMessage), signatureGroup, (addr) =>
            HOOK_ControllerInformationToast_ProcessMessage = _hooks!.CreateHook<ControllerInformationToast__ProcessMessage>(ProcessMessageImpl, addr).Activate());

        // Find function that sets the text for a ui component
        _scanManager.AddScan(nameof(Text__SetText), signatureGroup, (addr) =>
            WRAPPER_Text__SetText = _hooks!.CreateWrapper<Text__SetText>(addr, out _));
        _scanManager.AddScan(nameof(Text__SetTextArgument), signatureGroup, (addr) =>
            WRAPPER_Text__SetTextArgument = _hooks!.CreateWrapper<Text__SetTextArgument>(addr, out _));

        _scanManager.AddScan(nameof(UnkComponentSetImage), signatureGroup, (addr) =>
            WRAPPER_UnkComponentSetImage = _hooks!.CreateWrapper<UnkComponentSetImage>(addr, out _));

        if (_userParams.IsEndlessRagnarok())
        {
            _scanManager.AddScan(nameof(UIObject__SetUpdateState), signatureGroup, (addr) =>
                WRAPPER_UIObject__SetUpdateState = _hooks!.CreateWrapper<UIObject__SetUpdateState>(addr, out _));
        }
        else
        {
            _scanManager.AddScan("UpdateCounterPointerWrite", signatureGroup, (addr) =>
                UpdateCounterPointer = HookUtils.GetAbsoluteAddressFromRelative(addr + 4)); // lock inc cs:g_UpdateNumber

            _scanManager.AddScan("UnkUiPointerAccess", signatureGroup, (addr) =>
                UnkUiPointerAccess = HookUtils.GetAbsoluteAddressFromRelative(addr + 3));   // mov cs:g_qword_7FF720A907E8, rax
        }
    }


    public ToastMessageType Register(string str)
    {
        ToastMessageType type;
        do
            type = (ToastMessageType)Random.Shared.Next(1000, int.MaxValue);
        while (_messages.ContainsKey(type));

        _messages.Add(type, str);
        return type;
    }

    public void Push(int id)
    {
        nint* toastSystemPtr = *(nint**)ToastSystemMaybePtrAddr;
        nint unkObjectOffset = _userParams.IsEndlessRagnarok() ? 0x310 : 0x258;
        WRAPPER_UIToasts_AddEvent5(*(nint*)((nint)toastSystemPtr + unkObjectOffset), (ToastMessageType)id, 0);
    }

    private int /*ui::component::ControllerInformationToast::*/ProcessMessageImpl(ControllerInformationToast* @this, ToastMessage* message)
    {
        if (_messages.TryGetValue(message->SubType, out string? text))
        {
            // This whole chunk is essentially rewritten from the original
            // Mainly because unsupported types are returned from a switch table

            @this->dword178 = 33;

            if (_userParams.IsEndlessRagnarok())
            {
                @this->dword190 = 120000;
                @this->dword198 = 120002;
            }

            nint it = @this->InfoTexts.begin;
            while (it != @this->InfoTexts.end)
            {
                nint component = *(nint*)(it + 0x10);
                if (component != nint.Zero)
                {
                    byte[] bytes = Encoding.UTF8.GetBytes(text);
                    fixed (byte* bytesPtr = bytes)
                    {
                        var str = new GameString((nint)bytesPtr, (uint)bytes.Length);
                        WRAPPER_Text__SetText(component, &str, 0x887AE0B0, -1);
                    }
                }

                it += 0x20;
            }

            // arg 2 = banner color
            // 0 = green
            // 1 = red
            // 2 = black

            // arg 3 = circle color
            // 0 = green
            // 1 = red
            // 2 = white (maybe illegal?)
            WRAPPER_ControllerInformationToast__SetBackground(@this, 0, 0, 0);

            // arg 1 = icon x (?)
            // arg 2 = icon y (?)
            // 0 = info
            // 1 = info (red)
            // 2 = scroll/quest
            // 3 = rolled scroll
            // 4 = speech bubble
            // 5 = time (pie)
            // 6 = time (pie) (red)
            // 7 = photo checked
            // 8 = photo cross
            nint toastIconOffset = _userParams.IsEndlessRagnarok() ? 0x2E0 : 0x2C8;
            WRAPPER_UnkComponentSetImage(*(nint*)((nint)@this + toastIconOffset), 0, 2, 0);

            if (@this->Object0x10 == nint.Zero)
                return 0;

            DoUpdateCounterThing(@this);

            @this->dword1C4 = 1;
            @this->MainMessageType = message->MainType;
            @this->SubMessageType = message->SubType;
            @this->dword1A8 = 1;
            @this->dword1B0 = 2;
            @this->dword1C8 = message->field_4C;
            return 1;
        }

        return HOOK_ControllerInformationToast_ProcessMessage.OriginalFunction(@this, message);
    }

    private void DoUpdateCounterThing(ControllerInformationToast* @this)
    {
        if (_userParams.IsEndlessRagnarok())
        {
            WRAPPER_UIObject__SetUpdateState(@this->Object0x10, 1);
        }
        else
        {
            // This is inlined in older versions, so we gotta replicate it...
            nint obj = @this->Object0x10;
            if (*(byte*)(obj + 0x20C) != 1)
            {
                *(byte*)(obj + 0x20C) = 1;

                if (*(int*)(obj + 0x204) != *(int*)UpdateCounterPointer)
                {
                    byte prev = *(byte*)(obj + 0x20D);
                    *(byte*)(obj + 0x20D) = (byte)(prev ^ 1);
                    if (prev != 0)
                        Interlocked.Decrement(ref ((UnkUiStruct*)*(nint*)UnkUiPointerAccess)->Unk_0x418);
                    else
                        Interlocked.Increment(ref ((UnkUiStruct*)*(nint*)UnkUiPointerAccess)->Unk_0x418);
                }
                else
                {
                    *(int*)(obj + 0x204) = *(int*)UpdateCounterPointer;
                    *(byte*)(obj + 0x20D) = 1;

                    Interlocked.Increment(ref ((UnkUiStruct*)*(nint*)UnkUiPointerAccess)->Unk_0x418);
                }
            }
        }
    }
}

[StructLayout(LayoutKind.Explicit)]
public struct UnkUiStruct
{
    [FieldOffset(0x418)]
    public ulong Unk_0x418;
}

public enum ToastMessageType : int
{
    JOINED_PARTY = 0,                    // 0xBA446FF1
    MEMBER_LEFT_PARTY = 1,               // 0x18879886
    QUEST_PICKED = 2,                    // 0x1448EEB8
    QUEST_REQUEST = 3,                   // 0x5A17171C
    PLAYERS_READY = 4,                   // 0xE61BF282
    EMPTY_5 = 5,                         // 0xB92A7F7A
    LEADER_CHANGED = 6,                  // 0x29E0679B
    TIME_LEFT_GREEN = 7,                 // 0x8568785B
    TIME_LEFT_RED = 8,                   // 0x8568785B - Red background
    QUEST_RESTRICTIONS_LIFTED = 9,       // 0xBDC3150D
    QUEST_CANCELED = 10,                 // 0xE8B35581
    QUEST_REQUEST_CANCELED = 11,         // 0x8CE1104F
    CANT_INVITE_FROM_SCREEN = 12,        // 0x63DF3DB2
    UNABLE_JOIN_INVITE = 13,             // 0xF6E7DB0D
    UNABLE_JOIN_INVITE_TRY_AGAIN = 14,   // 0xD7EB8333
    EMPTY_15 = 15,
    MESSAGE_DELIVERED = 16,              // 0xBDB2C023
    EMPTY_17 = 17, 
    PHOTO_TAKEN_SAVED = 18,              // 0x6086243B - Black background, photo icon success
    PHOTO_FAILED = 19,                   // Photo failed, hash custom? Black background, photo icon crossed

    // Only main type 2?
    UNK_24 = 24,                         // 0x63DF3DB2
    UNK_25 = 25,                         // 0xF6E7DB0D
    UNK_27 = 27,                         // 0x558575E2
    UNK_35 = 35,                         // 0xA9ACDE80
    UNK_37 = 37,                         // 0x6086243B
    UNK_38 = 38,                         // Custom?
}

// 1.3.1
public struct ToastMessage
{
    public int MainType;
    public ToastMessageType SubType;
    public int ArgHash;
    public int field_C;
    public nint field_10;
    public int field_18;
    public int field_1C;
    public nint field_20;
    public nint field_28;
    public nint field_30;
    public nint field_38;
    public nint field_40;
    public int field_48;
    public int field_4C;
    public char field_50;
    public char field_51;
    public nint field_58;
    public nint field_60;
    public nint field_68;
    public nint field_70;
    public nint field_78;
    public nint field_80;
    public nint field_88;
    public nint field_90;
    public nint field_98;
    public nint field_A0;
    public nint field_A8;
    public int field_B0;
};

// 1.3.1
public unsafe struct ControllerInformationToast
{
    public fixed byte gap0[16];
    public nint Object0x10;
    public fixed byte gap18[352];
    public int dword178;
    public int dword17C;
    public int dword180;
    public int dword184;
    public int dword188;
    public int dword18C;
    public int dword190;
    public int dword194;
    public int dword198;
    public int dword19C;
    public int dword1A0;
    public int dword1A4;
    public byte dword1A8;
    public byte dword1A9; /* pad */
    public byte dword1AA; /* pad */
    public byte dword1AB; /* pad */
    public int dword1BC;  /* pad */
    public int dword1B0;
    public fixed byte gap1B4[16];
    public int dword1C4;
    public int dword1C8;
    public fixed byte gap1CC[44];
    public int MainMessageType;
    public ToastMessageType SubMessageType;
    public fixed byte gap200[8];
    public ObjectList InfoTexts;
    public nint qword220;
    public nint qword228;
    public fixed byte gap230[0x98];
    public nint ToastIcon; // @ 0x2C8
    public fixed byte gap2D0[72];
    public int dword318;
};

public struct ObjectList
{
    public nint begin;
    public nint end;
    public nint capacity;
}
