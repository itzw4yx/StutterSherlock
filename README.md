[README.md](https://github.com/user-attachments/files/36941714/README.md)
# Stutter Sherlock

Finds the cause of stutter, short freezes and audio crackling on Windows.

## Release 1.1.0
- New **Latency** window (needs administrator): timer wake-up delay, DPC and ISR times by driver, hard pagefaults.
- **Stop and find problems**: after your confirmation it can apply reversible settings (separate power plan, Xbox game capture off), with an optional restore point.
- Driver problems are only reported. Drivers are never changed.
- FPS mode now explains what it does before restarting.

Undo changes: run `%APPDATA%\StutterSherlock\undo.cmd`.

## Install
Run `StutterSherlockSetup.exe`. It builds the app on your PC (needs internet; installs the .NET 8 SDK with winget if missing).

## Build the installer
`makensis installer.nsi`

---
## Türkçe: 1.1.0 sürüm notları
- Yeni **Latency** penceresi (yönetici gerekir): gecikmeler ve sürücü bazında DPC/ISR süreleri.
- Sorun bulunursa onayınla geri alınabilir ayar değişiklikleri yapar; önce geri yükleme noktası sorar.
- Sürücü sorunları yalnızca bildirilir, hiçbir şey değiştirilmez.
- **FPS modu**: programı yönetici olarak açar, oyunun FPS'ini ve geciken kareleri ölçer.
