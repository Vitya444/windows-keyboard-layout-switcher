# LayoutSwitch — fix text typed in the wrong keyboard layout on Windows

**[Download LayoutSwitch.exe](https://github.com/Vitya444/windows-keyboard-layout-switcher/releases/latest/download/LayoutSwitch.exe)** · [Releases](https://github.com/Vitya444/windows-keyboard-layout-switcher/releases) · [Русский](README.md)

LayoutSwitch converts selected text between English QWERTY and Russian ЙЦУКЕН in place. If you type `ghbdtn rfr ltkf` instead of `привет как дела`, select it and press a global hotkey. The same hotkey works in both directions.

1. Run `LayoutSwitch.exe` on Windows 10 or 11. No installation is required.
2. Select the text you want to fix. Press **Ctrl + A** to select all text in the current field.
3. Press **Ctrl + Alt + J**.

Change the hotkey in the settings window and click **Сохранить** (Save). Closing the window keeps the app in the system tray. Double-click the icon to open settings or choose **Выход** (Exit) to quit. The app interface is in Russian.

Enable **Запускать вместе с Windows** (Start with Windows) in settings to launch directly into the system tray when you sign in. Look for the **A ↔ Я** icon under the hidden icons arrow if Windows hides it. If you move the executable, open it from its new folder and enable startup again.

LayoutSwitch works in editable fields that support standard **Ctrl + C** and **Ctrl + V**. It inserts plain text, so rich formatting may be lost. Windows Terminal and the classic console are skipped. Elevated windows may block keyboard input sent by the app.

Text is processed locally. The app uses the clipboard to replace the selection, then restores its previous contents. A newer copy action takes precedence.

To build from source, run `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1` from the repository folder. The script uses the Windows .NET Framework compiler.

Licensed under the [MIT License](LICENSE).
