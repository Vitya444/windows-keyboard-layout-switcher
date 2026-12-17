using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace LayoutSwitch
{
    internal sealed class ClipboardBackup : IDisposable
    {
        private readonly List<ClipboardFormat> formats = new List<ClipboardFormat>();

        internal uint Sequence { get; private set; }
        internal IntPtr Owner { get; private set; }

        internal static ClipboardBackup Capture(IntPtr window)
        {
            if (!OpenClipboard(window))
                return null;

            var backup = new ClipboardBackup();
            bool complete = false;
            try
            {
                uint format = 0;
                while ((format = NextFormat(format)) != 0)
                {
                    if (format == OlePrivateFormat || format == OleDataObjectFormat || format == HistoryExclusion)
                        continue;

                    // Private handles and owner-drawn data cannot be restored by a different owner.
                    if (format == 0x0080 || (format >= 0x0200 && format <= 0x03FF))
                        return null;

                    IntPtr source = GetClipboardData(format);
                    if (source == IntPtr.Zero)
                        return null;

                    uint standard = StandardFormat(format);
                    IntPtr copy = standard == 14
                        ? CopyEnhMetaFile(source, null)
                        : OleDuplicateData(source, (ushort)standard, MoveableMemory);
                    if (copy == IntPtr.Zero)
                        return null;
                    backup.formats.Add(new ClipboardFormat { Id = format, Handle = copy });
                }
                if (Marshal.GetLastWin32Error() != 0)
                    return null;

                backup.Sequence = GetClipboardSequenceNumber();
                backup.Owner = GetClipboardOwner();
                complete = true;
                return backup;
            }
            finally
            {
                CloseClipboard();
                if (!complete)
                    backup.Dispose();
            }
        }

        internal static bool TryReadSelection(IntPtr window, uint previousSequence, IntPtr previousOwner,
            out uint sequence, out string text)
        {
            sequence = previousSequence;
            text = null;
            if (!OpenClipboard(window))
                return false;

            try
            {
                if (GetClipboardSequenceNumber() == previousSequence && GetClipboardOwner() == previousOwner)
                    return false;

                IntPtr value = GetClipboardData(UnicodeText);
                if (value != IntPtr.Zero)
                {
                    IntPtr pointer = GlobalLock(value);
                    if (pointer != IntPtr.Zero)
                    {
                        try
                        {
                            int maxCharacters = (int)Math.Min(int.MaxValue, GlobalSize(value).ToUInt64() / 2);
                            int length = 0;
                            while (length < maxCharacters && Marshal.ReadInt16(pointer, length * 2) != 0)
                                length++;
                            text = Marshal.PtrToStringUni(pointer, length);
                        }
                        finally { GlobalUnlock(value); }
                    }
                }
                sequence = GetClipboardSequenceNumber();
                return true;
            }
            finally { CloseClipboard(); }
        }

        internal static bool PutText(IntPtr window, uint expected, string text, out bool ownsClipboard)
        {
            ownsClipboard = false;
            char[] characters = (text + '\0').ToCharArray();
            IntPtr memory = GlobalAlloc(MoveableMemory, (UIntPtr)(characters.Length * 2));
            if (memory == IntPtr.Zero)
                return false;
            try
            {
                IntPtr pointer = GlobalLock(memory);
                if (pointer == IntPtr.Zero)
                    return false;
                try { Marshal.Copy(characters, 0, pointer, characters.Length); }
                finally { GlobalUnlock(memory); }

                if (!OpenClipboard(window))
                    return false;
                try
                {
                    if (GetClipboardSequenceNumber() != expected || !EmptyClipboard())
                        return false;
                    ownsClipboard = true;
                    AddHistoryExclusion();
                    if (SetClipboardData(UnicodeText, memory) == IntPtr.Zero)
                        return false;
                    memory = IntPtr.Zero;
                    return true;
                }
                finally { CloseClipboard(); }
            }
            finally
            {
                if (memory != IntPtr.Zero)
                    GlobalFree(memory);
            }
        }

        internal bool Restore(IntPtr window, uint expected, bool ownsClipboard = false)
        {
            if (!OpenClipboard(window))
                return false;

            try
            {
                // Windows can synthesize formats after a write. Our temporary text
                // keeps this window as its owner until another app replaces it.
                bool replacedByAnotherCopy = ownsClipboard
                    ? GetClipboardOwner() != window
                    : GetClipboardSequenceNumber() != expected;
                if (replacedByAnotherCopy)
                    return true;
                if (!EmptyClipboard())
                    return false;

                bool restored = true;
                if (formats.Count != 0)
                    AddHistoryExclusion();
                for (int i = 0; i < formats.Count; i++)
                {
                    ClipboardFormat format = formats[i];
                    if (SetClipboardData(format.Id, format.Handle) != IntPtr.Zero)
                        formats[i] = new ClipboardFormat();
                    else
                        restored = false;
                }
                return restored;
            }
            finally { CloseClipboard(); }
        }

        public void Dispose()
        {
            foreach (ClipboardFormat format in formats)
            {
                if (format.Handle == IntPtr.Zero)
                    continue;

                TYMED mediumType;
                switch (StandardFormat(format.Id))
                {
                    case 2:
                    case 9:
                        mediumType = TYMED.TYMED_GDI;
                        break;
                    case 3:
                        mediumType = TYMED.TYMED_MFPICT;
                        break;
                    case 14:
                        mediumType = TYMED.TYMED_ENHMF;
                        break;
                    default:
                        mediumType = TYMED.TYMED_HGLOBAL;
                        break;
                }
                var medium = new STGMEDIUM { tymed = mediumType, unionmember = format.Handle };
                ReleaseStgMedium(ref medium);
            }
            formats.Clear();
        }

        private static uint StandardFormat(uint format)
        {
            switch (format)
            {
                case 0x0082: return 2;
                case 0x0083: return 3;
                case 0x008E: return 14;
                default: return format;
            }
        }

        private static uint NextFormat(uint previous)
        {
            SetLastError(0);
            return EnumClipboardFormats(previous);
        }

        private static void AddHistoryExclusion()
        {
            if (HistoryExclusion == 0)
                return;
            IntPtr marker = GlobalAlloc(MoveableMemory | 0x0040, (UIntPtr)4);
            if (marker != IntPtr.Zero && SetClipboardData(HistoryExclusion, marker) == IntPtr.Zero)
                GlobalFree(marker);
        }

        private struct ClipboardFormat
        {
            internal uint Id;
            internal IntPtr Handle;
        }

        private const uint MoveableMemory = 2;
        private const uint UnicodeText = 13;
        private static readonly uint OlePrivateFormat = RegisterClipboardFormat("Ole Private Data");
        private static readonly uint OleDataObjectFormat = RegisterClipboardFormat("DataObject");
        private static readonly uint HistoryExclusion = RegisterClipboardFormat("ExcludeClipboardContentFromMonitorProcessing");

        [DllImport("user32.dll")]
        internal static extern uint GetClipboardSequenceNumber();
        [DllImport("user32.dll")]
        private static extern IntPtr GetClipboardOwner();
        [DllImport("user32.dll")]
        private static extern bool OpenClipboard(IntPtr owner);
        [DllImport("user32.dll")]
        private static extern bool CloseClipboard();
        [DllImport("user32.dll")]
        private static extern bool EmptyClipboard();
        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint EnumClipboardFormats(uint previous);
        [DllImport("user32.dll")]
        private static extern IntPtr GetClipboardData(uint format);
        [DllImport("user32.dll")]
        private static extern IntPtr SetClipboardData(uint format, IntPtr memory);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern uint RegisterClipboardFormat(string format);
        [DllImport("kernel32.dll")]
        private static extern IntPtr GlobalAlloc(uint flags, UIntPtr size);
        [DllImport("kernel32.dll")]
        private static extern IntPtr GlobalLock(IntPtr memory);
        [DllImport("kernel32.dll")]
        private static extern bool GlobalUnlock(IntPtr memory);
        [DllImport("kernel32.dll")]
        private static extern UIntPtr GlobalSize(IntPtr memory);
        [DllImport("kernel32.dll")]
        private static extern IntPtr GlobalFree(IntPtr memory);
        [DllImport("kernel32.dll")]
        private static extern void SetLastError(uint error);
        [DllImport("ole32.dll")]
        private static extern IntPtr OleDuplicateData(IntPtr source, ushort format, uint flags);
        [DllImport("ole32.dll")]
        private static extern void ReleaseStgMedium(ref STGMEDIUM medium);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CopyEnhMetaFile(IntPtr source, string file);
    }
}
