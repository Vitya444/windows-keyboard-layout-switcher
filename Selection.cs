using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace LayoutSwitch
{
    internal sealed class Selection
    {
        private readonly IntPtr clipboardWindow;
        private readonly IntPtr target;
        private readonly IntPtr focus;
        private uint? restoreSequence;
        private bool ownsClipboard;

        private Selection(IntPtr clipboardWindow, IntPtr target)
        {
            this.clipboardWindow = clipboardWindow;
            this.target = target;
            focus = WindowsInput.FocusedControl(target);
        }

        internal static async Task<string> Replace(IntPtr clipboardWindow, Keys shortcutKey, Action<string> report)
        {
            IntPtr target = WindowsInput.GetForegroundWindow();
            if (target == IntPtr.Zero || WindowsInput.IsTerminal(target))
                return "В этом окне замена недоступна.";
            var selection = new Selection(clipboardWindow, target);

            var watch = Stopwatch.StartNew();
            while (WindowsInput.ModifiersDown() || WindowsInput.IsDown(shortcutKey))
            {
                if (watch.ElapsedMilliseconds >= 2000)
                    return "Отпустите клавиши и повторите.";
                await Task.Delay(15);
            }
            if (!selection.HasSameFocus())
                return null;

            ClipboardBackup backup = null;
            for (int attempt = 0; attempt < 5 && backup == null; attempt++)
            {
                backup = ClipboardBackup.Capture(clipboardWindow);
                if (backup == null)
                    await Task.Delay(25);
            }
            if (backup == null)
                return "Буфер обмена занят или содержит данные, которые нельзя сохранить.";

            using (backup)
            {
                string result;
                try
                {
                    result = await selection.CopyAndPaste(backup);
                }
                catch (ExternalException)
                {
                    result = "Windows не смогла завершить замену текста.";
                }

                if (selection.restoreSequence.HasValue)
                {
                    bool restored = false;
                    for (int attempt = 0; attempt < 12 && !restored; attempt++)
                    {
                        restored = backup.Restore(clipboardWindow, selection.restoreSequence.Value, selection.ownsClipboard);
                        if (!restored)
                            await Task.Delay(35);
                    }
                    if (!restored)
                        report("Не удалось восстановить буфер обмена.");
                }
                return result;
            }
        }

        private async Task<string> CopyAndPaste(ClipboardBackup backup)
        {
            if (!HasSameFocus() || WindowsInput.ModifiersDown()
                || ClipboardBackup.GetClipboardSequenceNumber() != backup.Sequence)
                return null;
            if (!WindowsInput.SendControl(Keys.C))
                return "Не удалось скопировать из активного окна.";

            uint selectionSequence = 0;
            string selected = null;
            var watch = Stopwatch.StartNew();
            while (watch.ElapsedMilliseconds < 800)
            {
                await Task.Delay(20);
                if (ClipboardBackup.TryReadSelection(clipboardWindow, backup.Sequence, backup.Owner,
                    out selectionSequence, out selected))
                {
                    restoreSequence = selectionSequence;
                    break;
                }
            }
            if (string.IsNullOrEmpty(selected))
                return "Выделите текст, который можно скопировать.";

            string converted = Layout.Convert(selected);
            if (selected == converted)
                return "В выделении нет текста для смены раскладки.";
            if (!HasSameFocus() || WindowsInput.ModifiersDown())
                return null;

            if (!ClipboardBackup.PutText(clipboardWindow, selectionSequence, converted, out ownsClipboard))
                return "Буфер обмена изменился или занят. Повторите замену.";
            if (!HasSameFocus() || WindowsInput.ModifiersDown())
                return null;
            if (!WindowsInput.SendControl(Keys.V))
                return "Не удалось вставить текст в активное окно.";

            // Some applications read the clipboard after their paste message is dispatched.
            await Task.Delay(650);
            return null;
        }

        private bool HasSameFocus()
        {
            return WindowsInput.GetForegroundWindow() == target
                && WindowsInput.FocusedControl(target) == focus;
        }
    }
}
